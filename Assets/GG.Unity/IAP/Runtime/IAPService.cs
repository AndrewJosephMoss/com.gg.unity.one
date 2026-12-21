using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GG.Unity.Timers;

namespace GG.Unity.IAP
{
    public sealed class IAPService : IIAPService
    {
        private const string InitialisationErrorFormat = "IAP initialisation failed: {0}";
        private const string StepFailedFormat = "IAP {0} failed: {1}";
        private const string StoreDisconnectedFormat = "IAP store disconnected: {0}";
        private const string RefreshErrorFormat = "IAP purchases refresh failed: {0}";
        private const string SubscriberErrorFormat = "IAPService subscriber threw: {0}";
        private const string ProductIdRequiredError = "Product id must not be null or empty.";
        private const string NotReadyError = "IAP is not ready.";
        private const string UnknownProductErrorFormat =
            "Product '{0}' is unknown or not available to purchase.";
        private const string ConnectStep = "store connection";
        private const string ProductFetchStep = "product fetch";
        private const string PurchasesFetchStep = "purchases fetch";

        private readonly IIAPStoreService storeService;
        private readonly IIAPProductService productService;
        private readonly IIAPPurchasingService purchasingService;
        private readonly IAPSettings settings;
        private readonly IBackOffTimer retryTimer;

        private readonly HashSet<string> ownedProducts = new HashSet<string>();
        private readonly HashSet<string> purchasingProducts = new HashSet<string>();
        private readonly HashSet<string> processingProducts = new HashSet<string>();
        private readonly HashSet<string> deferredProducts = new HashSet<string>();

        private int initGeneration;
        private bool disposed;

        public event Action<IAPState> StateChanged;
        public event Action ProductsChanged;
        public event Action<PurchaseResult> PurchaseUpdated;

        public IAPState State { get; private set; } = IAPState.Uninitialised;
        public IReadOnlyList<ProductInfo> Products => productService.Products;

        /// <param name="retryTimerFactory">
        /// Optional. Defaults to a <see cref="BackOffTimerAsync"/> built from <paramref name="settings"/>.
        /// Must be called on the main thread when using the default.
        /// </param>
        public IAPService(
            IIAPStoreService storeService,
            IIAPProductService productService,
            IIAPPurchasingService purchasingService,
            IAPSettings settings,
            Func<Action, IBackOffTimer> retryTimerFactory = null
        )
        {
            if (storeService == null)
            {
                throw new ArgumentNullException(nameof(storeService));
            }

            if (productService == null)
            {
                throw new ArgumentNullException(nameof(productService));
            }

            if (purchasingService == null)
            {
                throw new ArgumentNullException(nameof(purchasingService));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            this.storeService = storeService;
            this.productService = productService;
            this.purchasingService = purchasingService;
            this.settings = settings;

            retryTimer =
                retryTimerFactory != null
                    ? retryTimerFactory(HandleRetryTimerElapsed)
                    : new BackOffTimerAsync(
                        HandleRetryTimerElapsed,
                        settings.BaseRetryDelaySeconds,
                        settings.MaxRetryDelaySeconds,
                        settings.JitterFraction
                    );

            storeService.Disconnected += HandleStoreDisconnected;
            productService.ProductsFetched += HandleProductsFetched;
            purchasingService.PurchasesFetched += HandlePurchasesFetched;
            purchasingService.PurchaseUpdated += HandlePurchaseUpdated;
        }

        public void Initialise()
        {
            ThrowIfDisposed();

            if (State != IAPState.Uninitialised)
            {
                return;
            }

            _ = RunInitialisationAsync();
        }

        public void Purchase(string productId)
        {
            ThrowIfDisposed();

            if (string.IsNullOrEmpty(productId))
            {
                throw new ArgumentException(ProductIdRequiredError, nameof(productId));
            }

            if (State != IAPState.Ready)
            {
                Raise(
                    PurchaseUpdated,
                    PurchaseResult.FromSingleId(
                        PurchaseStatus.NotReady,
                        productId,
                        error: NotReadyError
                    )
                );
                return;
            }

            ProductInfo product = FindProduct(productId);
            if (product == null || !product.AvailableToPurchase)
            {
                Raise(
                    PurchaseUpdated,
                    PurchaseResult.FromSingleId(
                        PurchaseStatus.UnknownProduct,
                        productId,
                        error: string.Format(UnknownProductErrorFormat, productId)
                    )
                );
                return;
            }

            if (!purchasingProducts.Add(productId))
            {
                return;
            }

            RaiseProductsChanged();
            purchasingService.Purchase(productId);
        }

        public void RefreshPurchases()
        {
            ThrowIfDisposed();

            if (State != IAPState.Ready)
            {
                return;
            }

            _ = RefreshPurchasesAsync();
        }

        public bool IsOwned(string productId)
        {
            return productId != null && ownedProducts.Contains(productId);
        }

        public ProductState GetProductState(string productId)
        {
            if (string.IsNullOrEmpty(productId))
            {
                return ProductState.Unavailable;
            }

            if (ownedProducts.Contains(productId))
            {
                return ProductState.Owned;
            }

            if (processingProducts.Contains(productId))
            {
                return ProductState.Processing;
            }

            if (purchasingProducts.Contains(productId))
            {
                return ProductState.Purchasing;
            }

            if (deferredProducts.Contains(productId))
            {
                return ProductState.Deferred;
            }

            if (State != IAPState.Ready)
            {
                return ProductState.Unavailable;
            }

            ProductInfo product = FindProduct(productId);
            return product != null && product.AvailableToPurchase
                ? ProductState.Available
                : ProductState.Unavailable;
        }

        private async Task RunInitialisationAsync()
        {
            int generation = ++initGeneration;
            SetState(IAPState.Initialising);

            bool succeeded;
            try
            {
                succeeded = await ConnectAndFetchAsync(generation);
            }
            catch (Exception e)
            {
                IAPLog.Error(string.Format(InitialisationErrorFormat, e));
                succeeded = false;
            }

            if (!IsCurrent(generation))
            {
                return;
            }

            if (succeeded)
            {
                retryTimer.Reset();
                SetState(IAPState.Ready);
            }
            else
            {
                SetState(IAPState.WaitingToRetry);
                retryTimer.Schedule();
            }
        }

        private async Task<bool> ConnectAndFetchAsync(int generation)
        {
            StoreConnectResult connectResult = await storeService.ConnectAsync(
                settings.ConnectTimeout
            );
            if (!IsCurrent(generation))
            {
                return false;
            }

            if (connectResult.Status != ConnectStatus.Connected)
            {
                IAPLog.Warn(string.Format(StepFailedFormat, ConnectStep, connectResult.Error));
                return false;
            }

            // Products must be fetched before purchases so orders can be mapped to products.
            FetchProductsResult productsResult = await productService.FetchProductsAsync(
                settings.FetchTimeout
            );
            if (!IsCurrent(generation))
            {
                return false;
            }

            if (productsResult.Status != FetchStatus.Success)
            {
                IAPLog.Warn(string.Format(StepFailedFormat, ProductFetchStep, productsResult.Error));
                return false;
            }

            FetchPurchasesResult purchasesResult = await purchasingService.FetchPurchasesAsync(
                settings.FetchTimeout
            );
            if (!IsCurrent(generation))
            {
                return false;
            }

            if (purchasesResult.Status != FetchStatus.Success)
            {
                IAPLog.Warn(
                    string.Format(StepFailedFormat, PurchasesFetchStep, purchasesResult.Error)
                );
                return false;
            }

            return true;
        }

        private async Task RefreshPurchasesAsync()
        {
            try
            {
                FetchPurchasesResult result = await purchasingService.FetchPurchasesAsync(
                    settings.FetchTimeout
                );

                if (result.Status == FetchStatus.Failed)
                {
                    IAPLog.Warn(string.Format(StepFailedFormat, PurchasesFetchStep, result.Error));
                }
            }
            catch (Exception e)
            {
                IAPLog.Error(string.Format(RefreshErrorFormat, e));
            }
        }

        private void HandleRetryTimerElapsed()
        {
            if (disposed || State != IAPState.WaitingToRetry)
            {
                return;
            }

            _ = RunInitialisationAsync();
        }

        private void HandleStoreDisconnected(string error)
        {
            if (disposed || State != IAPState.Ready)
            {
                return;
            }

            IAPLog.Warn(string.Format(StoreDisconnectedFormat, error));
            initGeneration++;
            SetState(IAPState.WaitingToRetry);
            retryTimer.Schedule();
        }

        private void HandleProductsFetched(FetchProductsResult result)
        {
            if (result.Status == FetchStatus.Success)
            {
                RaiseProductsChanged();
            }
        }

        private void HandlePurchasesFetched(FetchPurchasesResult result)
        {
            if (result.Status != FetchStatus.Success)
            {
                return;
            }

            ownedProducts.Clear();
            if (result.OwnedProducts != null)
            {
                ownedProducts.UnionWith(result.OwnedProducts);
            }

            deferredProducts.Clear();
            if (result.DeferredProducts != null)
            {
                deferredProducts.UnionWith(result.DeferredProducts);
            }

            RaiseProductsChanged();
        }

        private void HandlePurchaseUpdated(PurchaseResult result)
        {
            foreach (string productId in result.ProductIds)
            {
                ApplyPurchaseUpdate(productId, result);
            }

            RaiseProductsChanged();
            Raise(PurchaseUpdated, result);
        }

        private void ApplyPurchaseUpdate(string productId, PurchaseResult result)
        {
            switch (result.Status)
            {
                case PurchaseStatus.Processing:
                    purchasingProducts.Remove(productId);
                    processingProducts.Add(productId);
                    break;

                case PurchaseStatus.Success:
                    purchasingProducts.Remove(productId);
                    processingProducts.Remove(productId);
                    deferredProducts.Remove(productId);
                    if (!IsConsumable(productId))
                    {
                        ownedProducts.Add(productId);
                    }
                    break;

                case PurchaseStatus.Deferred:
                    purchasingProducts.Remove(productId);
                    processingProducts.Remove(productId);
                    deferredProducts.Add(productId);
                    break;

                default:
                    purchasingProducts.Remove(productId);

                    // Grant and confirmation failures leave the order pending in the store;
                    // it is redelivered, so the product stays Processing until then.
                    if (
                        result.FailureKind != PurchaseFailureKind.GrantFailed
                        && result.FailureKind != PurchaseFailureKind.ConfirmationFailed
                    )
                    {
                        processingProducts.Remove(productId);
                        deferredProducts.Remove(productId);
                    }
                    break;
            }
        }

        private ProductInfo FindProduct(string productId)
        {
            IReadOnlyList<ProductInfo> products = productService.Products;
            if (products == null)
            {
                return null;
            }

            foreach (ProductInfo product in products)
            {
                if (product.Id == productId)
                {
                    return product;
                }
            }

            return null;
        }

        private bool IsConsumable(string productId)
        {
            ProductInfo product = FindProduct(productId);
            return product != null && product.Kind == IAPProductType.Consumable;
        }

        private bool IsCurrent(int generation)
        {
            return !disposed && generation == initGeneration;
        }

        private void SetState(IAPState state)
        {
            if (State == state)
            {
                return;
            }

            State = state;
            Raise(StateChanged, state);
            RaiseProductsChanged();
        }

        // Subscriber exceptions must not break initialisation or purchase handling.
        private void RaiseProductsChanged()
        {
            Action handlers = ProductsChanged;
            if (handlers == null)
            {
                return;
            }

            foreach (Action handler in handlers.GetInvocationList())
            {
                try
                {
                    handler();
                }
                catch (Exception e)
                {
                    IAPLog.Error(string.Format(SubscriberErrorFormat, e));
                }
            }
        }

        private static void Raise<T>(Action<T> handlers, T arg)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Action<T> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(arg);
                }
                catch (Exception e)
                {
                    IAPLog.Error(string.Format(SubscriberErrorFormat, e));
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(IAPService));
            }
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            initGeneration++;
            retryTimer.Cancel();

            storeService.Disconnected -= HandleStoreDisconnected;
            productService.ProductsFetched -= HandleProductsFetched;
            purchasingService.PurchasesFetched -= HandlePurchasesFetched;
            purchasingService.PurchaseUpdated -= HandlePurchaseUpdated;

            (purchasingService as IDisposable)?.Dispose();
            (productService as IDisposable)?.Dispose();
            (storeService as IDisposable)?.Dispose();

            StateChanged = null;
            ProductsChanged = null;
            PurchaseUpdated = null;
        }
    }
}
