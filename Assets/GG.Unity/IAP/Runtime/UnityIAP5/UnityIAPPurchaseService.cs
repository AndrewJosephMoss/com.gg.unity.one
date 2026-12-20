using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

namespace GG.Unity.IAP.UnityPurchasing
{
    public class UnityIAPPurchaseService : IIAPPurchasingService, IDisposable
    {
        private const string NegativeTimeoutError = "Timeout must be positive.";
        private const string TimeoutErrorFormat = "Purchases fetch timed out after {0}ms.";
        private const string FetchErrorFormat = "Purchases fetch failed: {0}";
        private const string UnknownFetchError = "Unknown fetch error";
        private const string ProductIdRequiredError = "Product id must not be null or empty.";
        private const string PurchaseFailedErrorFormat = "Attempted purchase of {0} failed: {1}";
        private const string PurchaseConfirmationFailed = "Purchase confirmation failed";
        private const string ConfirmErrorFormat = "Error occurred during purchase confirmation: {0}";
        private const string GrantErrorFormat = "Error occurred during granting: {0}";
        private const string UnexpectedGrantStatusReceived = "Unexpected grant status received";
        private const string OrderMissingTransactionIdError =
            "Order has null or empty transaction ID";
        private const string SubscriberErrorFormat = "PurchaseUpdated subscriber threw: {0}";
        private const string DisposedError = "Purchase service has been disposed";

        private readonly IPurchaseService purchaseService;
        private readonly IGrantHandler grantHandler;
        private bool disposed;

        // List of ids for fetched owned NonConsumable items
        public event Action<FetchPurchasesResult> PurchasesFetched;
        private TaskCompletionSource<FetchPurchasesResult> fetchTcs;

        public event Action<PurchaseResult> PurchaseUpdated;

        public UnityIAPPurchaseService(IGrantHandler grantHandler)
        {
            if (grantHandler == null)
            {
                throw new ArgumentNullException(nameof(grantHandler));
            }

            this.grantHandler = grantHandler;
            purchaseService = UnityIAPServices.DefaultPurchase();
            purchaseService.ProcessPendingOrdersOnPurchasesFetched(true);
            purchaseService.OnPurchasesFetched += HandlePurchasesFetched;
            purchaseService.OnPurchasesFetchFailed += HandlePurchasesFetchFailed;
            purchaseService.OnPurchasePending += HandlePurchasePending;
            purchaseService.OnPurchaseConfirmed += HandlePurchaseConfirmed;
            purchaseService.OnPurchaseFailed += HandlePurchaseFailed;
            purchaseService.OnPurchaseDeferred += HandlePurchaseDeferred;
        }

        public async Task<FetchPurchasesResult> FetchPurchasesAsync(TimeSpan timeout)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UnityIAPPurchaseService));
            }

            if (timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout), NegativeTimeoutError);
            }

            if (fetchTcs != null)
            {
                return new FetchPurchasesResult(FetchStatus.InProgress);
            }

            var tcs = new TaskCompletionSource<FetchPurchasesResult>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            fetchTcs = tcs;

            using (var timeoutCts = new CancellationTokenSource())
            {
                try
                {
                    purchaseService.FetchPurchases();

                    var timeoutTask = Task.Delay(timeout, timeoutCts.Token);

                    var finished = await Task.WhenAny(tcs.Task, timeoutTask);

                    if (finished == timeoutTask)
                    {
                        tcs.TrySetResult(
                            new FetchPurchasesResult(
                                status: FetchStatus.Failed,
                                error: string.Format(TimeoutErrorFormat, timeout.TotalMilliseconds)
                            )
                        );
                    }
                }
                catch (Exception e)
                {
                    tcs.TrySetResult(
                        new FetchPurchasesResult(
                            status: FetchStatus.Failed,
                            error: string.Format(FetchErrorFormat, e.Message)
                        )
                    );
                }
                finally
                {
                    timeoutCts.Cancel();
                    if (fetchTcs == tcs)
                    {
                        fetchTcs = null;
                    }
                }

                return await tcs.Task;
            }
        }

        private void HandlePurchasesFetchFailed(PurchasesFetchFailureDescription description)
        {
            fetchTcs?.TrySetResult(
                new FetchPurchasesResult(
                    status: FetchStatus.Failed,
                    error: string.Format(
                        FetchErrorFormat,
                        description?.FailureReason.ToString() ?? UnknownFetchError
                    )
                )
            );
        }

        private void HandlePurchasesFetched(Orders orders)
        {
            FetchPurchasesResult result;
            try
            {
                var owned = orders
                    .ConfirmedOrders.SelectMany(o => ItemsOf(o))
                    .Where(i => i.Product.definition.type != ProductType.Consumable)
                    .Select(i => i.Product.definition.id)
                    .Distinct()
                    .ToList();

                var deferred = orders
                    .DeferredOrders.SelectMany(o => ItemsOf(o))
                    .Select(i => i.Product.definition.id)
                    .Distinct()
                    .ToList();

                result = new FetchPurchasesResult(
                    FetchStatus.Success,
                    ownedProducts: owned,
                    deferredProducts: deferred
                );
            }
            catch (Exception e)
            {
                IAPLog.Error(string.Format(FetchErrorFormat, e));
                result = new FetchPurchasesResult(
                    FetchStatus.Failed,
                    error: string.Format(FetchErrorFormat, e.Message)
                );
            }

            // Pending orders should be re-routed to the OnPurchasePending event by the Unity IAP API
            fetchTcs?.TrySetResult(result);
            if (result.Status == FetchStatus.Success)
            {
                PurchasesFetched?.Invoke(result);
            }
        }

        public void Purchase(string productId)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UnityIAPPurchaseService));
            }

            if (string.IsNullOrEmpty(productId))
            {
                throw new ArgumentException(ProductIdRequiredError, nameof(productId));
            }

            try
            {
                purchaseService.PurchaseProduct(productId);
            }
            catch (Exception e)
            {
                IAPLog.Error(string.Format(PurchaseFailedErrorFormat, productId, e));
                RaisePurchaseUpdated(
                    PurchaseResult.FromSingleId(
                        PurchaseStatus.Failed,
                        productId,
                        error: string.Format(PurchaseFailedErrorFormat, productId, e.Message),
                        failureKind: PurchaseFailureKind.StoreError
                    )
                );
            }
        }

        private void HandlePurchaseDeferred(DeferredOrder order)
        {
            RaisePurchaseUpdated(
                new PurchaseResult(
                    PurchaseStatus.Deferred,
                    productIds: ProductIdsOf(order),
                    transactionId: TransactionIdOf(order)
                )
            );
        }

        private void HandlePurchaseFailed(FailedOrder order)
        {
            PurchaseFailureKind failureKind =
                order.FailureReason == PurchaseFailureReason.UserCancelled
                    ? PurchaseFailureKind.UserCancelled
                    : PurchaseFailureKind.StoreError;

            RaisePurchaseUpdated(
                new PurchaseResult(
                    PurchaseStatus.Failed,
                    productIds: ProductIdsOf(order),
                    transactionId: TransactionIdOf(order),
                    error: order.FailureReason.ToString(),
                    failureKind: failureKind
                )
            );
        }

        private async void HandlePurchasePending(PendingOrder order)
        {
            IReadOnlyList<string> productIds = ProductIdsOf(order);
            string transactionId = TransactionIdOf(order);

            if (string.IsNullOrEmpty(transactionId))
            {
                IAPLog.Error(OrderMissingTransactionIdError);
                RaisePurchaseUpdated(
                    new PurchaseResult(
                        PurchaseStatus.Failed,
                        productIds: productIds,
                        error: OrderMissingTransactionIdError,
                        failureKind: PurchaseFailureKind.InvalidOrder
                    )
                );
                return;
            }

            RaisePurchaseUpdated(
                new PurchaseResult(
                    PurchaseStatus.Processing,
                    productIds: productIds,
                    transactionId: transactionId
                )
            );

            bool granted = false;
            string grantError = null;

            try
            {
                // Must be idempotent per transaction ID: Unity redelivers orders until they are confirmed.
                GrantResult grantResult = await grantHandler.GrantProductsAsync(
                    new GrantRequest(productIds, transactionId, order.Info.Receipt)
                );

                if (grantResult.Status == GrantStatus.Success)
                {
                    granted = true;
                }
                else if (grantResult.Status == GrantStatus.Failed)
                {
                    grantError = grantResult.Error;
                    IAPLog.Error(string.Format(GrantErrorFormat, grantError));
                }
                else
                {
                    grantError = UnexpectedGrantStatusReceived;
                    IAPLog.Error(UnexpectedGrantStatusReceived);
                }
            }
            catch (Exception e)
            {
                IAPLog.Error(string.Format(GrantErrorFormat, e));
                grantError = string.Format(GrantErrorFormat, e.Message);
            }

            if (!granted)
            {
                // Left unconfirmed so Unity redelivers the order and the grant is retried.
                RaisePurchaseUpdated(
                    new PurchaseResult(
                        PurchaseStatus.Failed,
                        productIds: productIds,
                        transactionId: transactionId,
                        error: grantError,
                        failureKind: PurchaseFailureKind.GrantFailed
                    )
                );
                return;
            }

            try
            {
                purchaseService.ConfirmPurchase(order);
            }
            catch (Exception e)
            {
                IAPLog.Error(string.Format(ConfirmErrorFormat, e));
                RaisePurchaseUpdated(
                    new PurchaseResult(
                        PurchaseStatus.Failed,
                        productIds: productIds,
                        transactionId: transactionId,
                        error: string.Format(ConfirmErrorFormat, e.Message),
                        failureKind: PurchaseFailureKind.ConfirmationFailed
                    )
                );
            }
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            bool failed = order is FailedOrder;

            RaisePurchaseUpdated(
                new PurchaseResult(
                    failed ? PurchaseStatus.Failed : PurchaseStatus.Success,
                    productIds: ProductIdsOf(order),
                    transactionId: TransactionIdOf(order),
                    error: failed ? PurchaseConfirmationFailed : null,
                    failureKind: failed
                        ? PurchaseFailureKind.ConfirmationFailed
                        : PurchaseFailureKind.None
                )
            );
        }

        private void RaisePurchaseUpdated(PurchaseResult result)
        {
            Action<PurchaseResult> handlers = PurchaseUpdated;
            if (handlers == null)
            {
                return;
            }

            // Subscriber exceptions must not interrupt granting or confirming.
            foreach (Action<PurchaseResult> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(result);
                }
                catch (Exception e)
                {
                    IAPLog.Error(string.Format(SubscriberErrorFormat, e));
                }
            }
        }

        private static string TransactionIdOf(Order order)
        {
            return order?.Info?.TransactionID;
        }

        private static IEnumerable<CartItem> ItemsOf(Order order)
        {
            return order?.CartOrdered?.Items() ?? Enumerable.Empty<CartItem>();
        }

        private static IReadOnlyList<string> ProductIdsOf(Order order)
        {
            return ItemsOf(order)
                .Select(i => i.Product?.definition?.id)
                .Where(id => !string.IsNullOrEmpty(id))
                .ToList();
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;

            if (purchaseService != null)
            {
                purchaseService.OnPurchasesFetched -= HandlePurchasesFetched;
                purchaseService.OnPurchasesFetchFailed -= HandlePurchasesFetchFailed;
                purchaseService.OnPurchasePending -= HandlePurchasePending;
                purchaseService.OnPurchaseConfirmed -= HandlePurchaseConfirmed;
                purchaseService.OnPurchaseFailed -= HandlePurchaseFailed;
                purchaseService.OnPurchaseDeferred -= HandlePurchaseDeferred;
            }

            fetchTcs?.TrySetResult(
                new FetchPurchasesResult(FetchStatus.Failed, error: DisposedError)
            );

            PurchasesFetched = null;
            PurchaseUpdated = null;
        }
    }
}