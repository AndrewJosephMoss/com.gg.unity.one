using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Purchasing;

namespace GG.Unity.IAP
{
    public class UnityIAPPurchaseService : IIAPPurchasingService, IDisposable
    {
        private const string NoPurchaseServiceError =
            "Unity Purchase Service not created. Connect first.";
        private const string NegativeTimeoutError = "Timeout must be positive.";
        private const string NoGrantHandlerError = "No Grant Handler in purchase service";
        private const string TimeoutErrorFormat = "Purchases fetch timed out after {0}ms.";
        private const string FetchErrorFormat = "Purchases fetch failed: {0}";
        private const string FetchAlreadyInProcessError = "A purchases fetch is already in process";
        private const string UnknownFetchError = "Unknown fetch error";
        private const string PurchaseAttemptedWhileOneInFlightError =
            "Purchase attempted while a purchase is inflight";
        private const string PurchaseFailedErrorFormat = "Attempted purchase of {0} failed: {1}";
        private const string PurchaseConfirmationFailed = "Purchase confirmation failed";
        private const string PurchaseCancelledError = "Purchase wait cancelled";
        private const string UnknownPurchaseError = "Unknown purchase error";
        private const string PendingPurchaseReceivedWithoutGrantHandlerError =
            "Pending purchase received without GrantHandler";
        private const string UnexpectedGrantStatusReceived = "Unexpected grant status received";
        private const string DisposedError = "Purchase service has been disposed";
        private const string OrderMissingTransactionIdError =
            "Order has null or empty transaction ID";
        private const string GrantErrorFormat = "Error occurred during granting {0}";

        private IPurchaseService purchaseService;
        private IGrantHandler grantHandler;
        private bool disposed;

        // --- Fetching ---
        // List of ids for fetched owned NonConsumable items
        public event Action<FetchPurchasesResult> PurchasesFetched;
        private TaskCompletionSource<FetchPurchasesResult> fetchTcs;

        //  --- Purchasing ---
        public event Action<PurchaseResult> PurchaseUpdated;
        private TaskCompletionSource<PurchaseResult> purchaseTcs;
        private string requestedProductId;
        private string requestedTransactionId; // Arrives in Unity API callbacks in Order

        //TODO: Orders can technically contain multiple products, even if this is not the intended use case
        // we should update to iterate over to handle this.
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

        public async Task<PurchaseResult> PurchaseAsync(
            string productId,
            CancellationToken cancellationToken = default
        )
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UnityIAPPurchaseService));
            }

            if (purchaseService == null)
            {
                return PurchaseResult.FromSingleId(
                    PurchaseStatus.NotReady,
                    productId,
                    error: NoPurchaseServiceError
                );
            }

            if (grantHandler == null)
            {
                return PurchaseResult.FromSingleId(
                    PurchaseStatus.NotReady,
                    productId,
                    error: NoGrantHandlerError
                );
            }

            if (purchaseTcs != null)
            {
                return PurchaseResult.FromSingleId(
                    PurchaseStatus.Busy,
                    productId,
                    error: PurchaseAttemptedWhileOneInFlightError
                );
            }

            var tcs = new TaskCompletionSource<PurchaseResult>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            purchaseTcs = tcs;
            requestedProductId = productId;

            using (
                cancellationToken.Register(() =>
                    tcs.TrySetResult(
                        PurchaseResult.FromSingleId(
                            PurchaseStatus.Cancelled,
                            productId,
                            error: PurchaseCancelledError
                        )
                    )
                )
            )
            {
                try
                {
                    purchaseService.PurchaseProduct(productId);
                    return await tcs.Task;
                }
                catch (Exception e)
                {
                    IAPLog.Error(string.Format(PurchaseFailedErrorFormat, productId, e.Message));
                    return PurchaseResult.FromSingleId(
                        PurchaseStatus.Failed,
                        productId,
                        error: e.Message
                    );
                }
                finally
                {
                    if (purchaseTcs == tcs)
                    {
                        purchaseTcs = null;
                        requestedProductId = null;
                        requestedTransactionId = null;
                    }
                }
            }
        }

        // Can this be returned from the current PurchaseAsync request? Without an OnPurchasePending?
        // If so, how do we know whether to complete the current purchaseTcs when we have no way of
        // identifying a current purchase order via transactionId until a Pending callback is returned?
        private void HandlePurchaseDeferred(DeferredOrder order)
        {
            PurchaseResult result = new PurchaseResult(
                PurchaseStatus.Deferred,
                productIds: ProductIdsOf(order),
                transactionId: TransactionIdOf(order)
            );

            if (IsCurrentRequestedOrder(order))
            {
                purchaseTcs?.TrySetResult(result);
            }
            else
            {
                PurchaseUpdated?.Invoke(result);
            }
        }

        private void HandlePurchaseFailed(FailedOrder order)
        {
            PurchaseResult result = new PurchaseResult(
                PurchaseStatus.Failed,
                productIds: ProductIdsOf(order),
                transactionId: TransactionIdOf(order),
                error: order.FailureReason.ToString() ?? UnknownPurchaseError
            );

            if (IsCurrentRequestedOrder(order))
            {
                purchaseTcs?.TrySetResult(result);
            }
            else
            {
                PurchaseUpdated?.Invoke(result);
            }
        }

        private async void HandlePurchasePending(PendingOrder order)
        {
            if (disposed)
            {
                return;
            }

            string transactionId = TransactionIdOf(order);
            if (string.IsNullOrEmpty(transactionId))
            {
                IAPLog.Error(OrderMissingTransactionIdError);
                PurchaseResult result = new PurchaseResult(
                    PurchaseStatus.Failed,
                    productIds: ProductIdsOf(order),
                    transactionId: transactionId,
                    error: OrderMissingTransactionIdError
                );
                PurchaseUpdated?.Invoke(result);
            }

            // Is there a small chance that a prior order for the same product is received whilst
            // the actual current request is in flight? Since we cannot assign an Id to an order when it is created
            // is this solvable? Should a different approach be considered?
            if (
                purchaseTcs != null
                && requestedTransactionId == null
                && ContainsProduct(order, requestedProductId)
            )
            {
                requestedTransactionId = transactionId;
            }

            if (grantHandler == null)
            {
                purchaseTcs?.TrySetResult(
                    new PurchaseResult(
                        PurchaseStatus.NotReady,
                        productIds: ProductIdsOf(order),
                        transactionId: TransactionIdOf(order),
                        error: PendingPurchaseReceivedWithoutGrantHandlerError
                    )
                );
                return;
            }

            // Receipt validation here?

            try
            {
                GrantRequest grantRequest = new GrantRequest(
                    ProductIdsOf(order),
                    TransactionIdOf(order),
                    order.Info.Receipt
                );

                GrantResult grantResult = await grantHandler.GrantProductsAsync(grantRequest);

                if (grantResult.Status == GrantStatus.Failed)
                {
                    purchaseTcs?.TrySetResult(
                        new PurchaseResult(
                            PurchaseStatus.Failed,
                            productIds: ProductIdsOf(order),
                            transactionId: TransactionIdOf(order),
                            error: grantResult.Error
                        )
                    );
                }
                else if (grantResult.Status == GrantStatus.Success)
                {
                    purchaseService.ConfirmPurchase(order);
                }
                else
                {
                    IAPLog.Error(UnexpectedGrantStatusReceived);
                }
            }
            catch (Exception e)
            {
                string error = string.Format(GrantErrorFormat, e.Message);
                IAPLog.Error(error);
                PurchaseResult result = new PurchaseResult(
                    PurchaseStatus.Failed,
                    productIds: ProductIdsOf(order),
                    transactionId: TransactionIdOf(order),
                    error: error
                );
                if (IsCurrentRequestedOrder(order))
                {
                    purchaseTcs.TrySetResult(result);
                }
                else
                {
                    PurchaseUpdated?.Invoke(result);
                }
            }
        }

        private void HandlePurchaseConfirmed(Order order)
        {
            if (disposed)
            {
                return;
            }

            PurchaseResult result = new PurchaseResult(
                status: order is FailedOrder ? PurchaseStatus.Failed : PurchaseStatus.Success,
                productIds: ProductIdsOf(order),
                transactionId: TransactionIdOf(order),
                error: order is FailedOrder ? PurchaseConfirmationFailed : null
            );

            if (IsCurrentRequestedOrder(order))
            {
                purchaseTcs.TrySetResult(result);
            }
            else
            {
                PurchaseUpdated?.Invoke(result);
            }
        }

        // The Unity API routes deferred or as of yet unconfirmed orders through OnPurchasePending callbacks.
        // This method returns true if the Order being handled in a callback corresponds to the one currently requested
        // by the user.
        private bool IsCurrentRequestedOrder(Order order)
        {
            if (purchaseTcs == null || requestedTransactionId == null)
            {
                return false;
            }

            return requestedTransactionId == TransactionIdOf(order);
        }

        private static string ProductIdOf(Order order)
        {
            return order?.CartOrdered?.Items().FirstOrDefault().Product?.definition?.id;
        }

        private static string TransactionIdOf(Order order)
        {
            return order?.Info?.TransactionID;
        }

        private static IEnumerable<CartItem> ItemsOf(Order order)
        {
            return order?.CartOrdered?.Items() ?? Enumerable.Empty<CartItem>();
        }

        private static bool ContainsProduct(Order order, string productId)
        {
            return ItemsOf(order).Any(i => i.Product.definition.id == productId);
        }

        private IEnumerable<string> ProductIdsOf(Order order)
        {
            return ItemsOf(order).Select(i => i.Product.definition.id);
        }

        private IEnumerable<string> CollectionFrom(params string[] productIds)
        {
            return productIds;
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

            purchaseTcs?.TrySetResult(
                new PurchaseResult(
                    PurchaseStatus.NotReady,
                    productIds: CollectionFrom(requestedProductId),
                    error: DisposedError
                )
            );

            PurchasesFetched = null;
        }
    }
}
