using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;

namespace GG.Unity.IAP
{
    public class UnityIAPProductService : IIAPProductService, IDisposable
    {
        private const string NoProductServiceError = "No Unity Product Service. Connect First.";
        private const string FetchAlreadyInProcessError = "A purchases fetch is already in process";
        private const string TimeoutErrorFormat = "Product fetch timed out after {0}ms.";
        private const string ProductFetchErrorFormat = "Product fetch failed: {0}";
        private const string ProductsMissingWarningFormat =
            "{0} Configured products not returned by store: {1}";
        private const string UnknownFetchError = "Unknown";

        private readonly IAPCatalogConfig config;
        private readonly ICatalogProvider catalogProvider;
        private IProductService productService;
        private TaskCompletionSource<FetchProductsResult> productFetchTcs;
        private bool disposed;

        public IReadOnlyList<ProductInfo> Products { get; private set; } =
            Array.Empty<ProductInfo>();

        public UnityIAPProductService(IAPCatalogConfig config)
        {
            this.config = config;
            catalogProvider = UnityIAPCatalogProviderBuilder.GetCatalogProvider(config);
            productService = UnityIAPServices.DefaultProduct();
            productService.OnProductsFetched += HandleProductsFetched;
            productService.OnProductsFetchFailed += HandleProductsFetchFailed;
        }

        public async Task<FetchProductsResult> FetchProductsAsync(float timeoutMilliseconds)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UnityIAPProductService));
            }
            
            if (productFetchTcs != null)
            {
                throw new InvalidOperationException(FetchAlreadyInProcessError);
            }

            if (productService == null)
            {
                return new FetchProductsResult(
                    FetchStatus.Failed,
                    error: NoProductServiceError
                );
            }

            var tcs = new TaskCompletionSource<FetchProductsResult>
            (
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            productFetchTcs = tcs;

            try
            {
                catalogProvider.FetchProducts(
                    productService.FetchProductsWithNoRetries,
                    DefaultStoreHelper.GetDefaultStoreName()
                );

                var timeoutTask = Task.Delay(TimeSpan.FromMilliseconds(timeoutMilliseconds));
                var finished = await Task.WhenAny(
                    tcs.Task,
                    timeoutTask
                );

                if (finished == timeoutTask)
                {
                    tcs.TrySetResult(
                        new FetchProductsResult(
                            status: FetchStatus.Failed,
                            error: string.Format(TimeoutErrorFormat, timeoutMilliseconds)
                        )
                    );
                }

                return await tcs.Task;
            }
            catch(Exception e)
            {
                tcs.TrySetResult(
                    new FetchProductsResult(
                        status: FetchStatus.Failed,
                        error: e.Message
                    )
                );
                return await tcs.Task;
            }
            finally
            {
                if (tcs == productFetchTcs)
                {
                    productFetchTcs = null;
                }
            }
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failed)
        {
            FetchProductsResult result = new FetchProductsResult(
                FetchStatus.Failed,
                error: string.Format(ProductFetchErrorFormat,
                    failed?.ToString() ?? UnknownFetchError)
            );
            productFetchTcs?.TrySetResult(result);
        }

        private void HandleProductsFetched(List<Product> list)
        {
            Products = GetProductsInfo();

            var present = new HashSet<string>(Products.Select(p => p.Id));
            var missing = config
                .Products.Where(p => p != null)
                .Where(p => !string.IsNullOrWhiteSpace(p.id) && !present.Contains(p.id))
                .Select(p => p.id)
                .ToHashSet();

            if (missing.Count() > 0)
            {
                IAPLog.Warn(
                    string.Format(
                        ProductsMissingWarningFormat,
                        missing.Count(),
                        string.Join(", ", missing)
                    )
                );
            }

            FetchProductsResult result = new FetchProductsResult(
                FetchStatus.Success,
                presentProducts: present,
                missingProducts: missing
            );
            productFetchTcs?.TrySetResult(result);
        }

        public bool VerifyProductExists(string productId)
        {
            if (productService == null)
            {
                throw new InvalidOperationException(NoProductServiceError);
            }

            return productService?.GetProducts()?.Any(p => p.definition.id == productId) == true;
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
                return;

            disposed = true;
            productService.OnProductsFetched -= HandleProductsFetched;
            productService.OnProductsFetchFailed -= HandleProductsFetchFailed;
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
