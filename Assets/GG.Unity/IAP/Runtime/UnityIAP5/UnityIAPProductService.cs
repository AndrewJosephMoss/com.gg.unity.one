using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;

namespace GG.Unity.IAP
{
    public class UnityIAPProductService : IIAPProductService, IDisposable
    {
        private const string NoProductServiceError = "No Unity Product Service. Connect First.";
        private const string TimeoutErrorFormat = "Product fetch timed out after {0}ms.";
        private const string ProductFetchErrorFormat = "Product fetch failed: {0}";
        private const string ProductsMissingWarningFormat =
            "{0} Configured products not returned by store: {1}";
        private const string NegativeTimeoutError = "Timeout must be positive.";
        private const string UnknownFetchError = "Unknown";
        private const string DisposedError = "Product service disposed during fetch";

        public event Action<FetchProductsResult> ProductsFetched;
        private readonly IAPCatalogConfig config;
        private readonly ICatalogProvider catalogProvider;
        private IProductService productService;
        private TaskCompletionSource<FetchProductsResult> productFetchTcs;
        private bool disposed;

        public IReadOnlyList<ProductInfo> Products { get; private set; } =
            Array.Empty<ProductInfo>();

        public UnityIAPProductService(IAPCatalogConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            this.config = config;
            catalogProvider = UnityIAPCatalogProviderBuilder.GetCatalogProvider(config);
            productService = UnityIAPServices.DefaultProduct();
            productService.OnProductsFetched += HandleProductsFetched;
            productService.OnProductsFetchFailed += HandleProductsFetchFailed;
        }

        public async Task<FetchProductsResult> FetchProductsAsync(TimeSpan timeout)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UnityIAPProductService));
            }

            if (timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout), NegativeTimeoutError);
            }

            if (productFetchTcs != null)
            {
                return new FetchProductsResult(FetchStatus.InProgress);
            }

            if (productService == null)
            {
                return new FetchProductsResult(FetchStatus.Failed, error: NoProductServiceError);
            }

            var tcs = new TaskCompletionSource<FetchProductsResult>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            productFetchTcs = tcs;

            using (var timeoutCts = new CancellationTokenSource())
            {
                try
                {
                    catalogProvider.FetchProducts(
                        productService.FetchProductsWithNoRetries,
                        DefaultStoreHelper.GetDefaultStoreName()
                    );

                    var timeoutTask = Task.Delay(timeout, timeoutCts.Token);

                    var finished = await Task.WhenAny(tcs.Task, timeoutTask);

                    if (finished == timeoutTask)
                    {
                        tcs.TrySetResult(
                            new FetchProductsResult(
                                status: FetchStatus.Failed,
                                error: string.Format(TimeoutErrorFormat, timeout.TotalMilliseconds)
                            )
                        );
                    }
                }
                catch (Exception e)
                {
                    tcs.TrySetResult(
                        new FetchProductsResult(
                            status: FetchStatus.Failed,
                            error: string.Format(ProductFetchErrorFormat, e.Message)
                        )
                    );
                }
                finally
                {
                    timeoutCts.Cancel();
                    if (tcs == productFetchTcs)
                    {
                        productFetchTcs = null;
                    }
                }

                return await tcs.Task;
            }
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failed)
        {
            FetchProductsResult result = new FetchProductsResult(
                FetchStatus.Failed,
                error: string.Format(
                    ProductFetchErrorFormat,
                    failed?.FailureReason ?? UnknownFetchError
                )
            );
            productFetchTcs?.TrySetResult(result);
        }

        private void HandleProductsFetched(List<Product> list)
        {
            FetchProductsResult result;
            try
            {
                var products = GetProductsInfo();

                var present = new HashSet<string>(products.Select(p => p.Id));
                var missing = config
                    .Products.Where(p => p != null)
                    .Where(p => !string.IsNullOrWhiteSpace(p.id) && !present.Contains(p.id))
                    .Select(p => p.id)
                    .ToHashSet();

                if (missing.Count > 0)
                {
                    IAPLog.Warn(
                        string.Format(
                            ProductsMissingWarningFormat,
                            missing.Count,
                            string.Join(", ", missing)
                        )
                    );
                }

                Products = products;
                result = new FetchProductsResult(
                    FetchStatus.Success,
                    presentProducts: present,
                    missingProducts: missing
                );
            }
            catch (Exception e)
            {
                IAPLog.Error(string.Format(ProductFetchErrorFormat, e.Message));
                result = new FetchProductsResult(
                    FetchStatus.Failed,
                    error: string.Format(ProductFetchErrorFormat, e.Message)
                );
            }
            productFetchTcs?.TrySetResult(result);
            ProductsFetched?.Invoke(result);
        }

        public bool VerifyProductExists(string productId)
        {
            return Products.Any(p => p.Id == productId);
        }

        private IReadOnlyList<ProductInfo> GetProductsInfo()
        {
            var list = new List<ProductInfo>();

            foreach (var p in productService.GetProducts())
            {
                var m = p.metadata;
                var pInfo = new ProductInfo(
                    p.definition.id,
                    ToIapProductType(p.definition.type),
                    m?.localizedTitle,
                    m?.localizedDescription,
                    m?.localizedPriceString,
                    m?.localizedPrice ?? 0,
                    m?.isoCurrencyCode,
                    p.availableToPurchase
                );
                list.Add(pInfo);
            }

            return list;
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            productFetchTcs?.TrySetResult(
                new FetchProductsResult(FetchStatus.Failed, error: DisposedError)
            );

            if (productService != null)
            {
                productService.OnProductsFetched -= HandleProductsFetched;
                productService.OnProductsFetchFailed -= HandleProductsFetchFailed;
            }
            ProductsFetched = null;
        }

        private static IAPProductType ToIapProductType(ProductType type)
        {
            switch (type)
            {
                case ProductType.NonConsumable:
                    return IAPProductType.NonConsumable;
                case ProductType.Subscription:
                    return IAPProductType.Subscription;
                default:
                    return IAPProductType.Consumable;
            }
        }
    }
}
