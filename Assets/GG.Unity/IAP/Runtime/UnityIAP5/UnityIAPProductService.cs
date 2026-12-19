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
        private const string TimeoutErrorFormat = "Product fetch timed out after {0}ms.";
        private const string ProductFetchErrorFormat = "Product fetch failed: {0}";
        private const string ProductsMissingWarningFormat =
            "{0} Configured products not returned by store: {1}";
        private const string UnknownFetchError = "Unknown";

        private readonly IAPCatalogConfig config;
        private readonly ICatalogProvider catalogProvider = new CatalogProvider();

        private IProductService productService;
        private string productFetchError;
        private TaskCompletionSource<bool> productFetchTcs;

        public IReadOnlyList<ProductInfo> Products { get; private set; } =
            Array.Empty<ProductInfo>();

        public UnityIAPProductService(IAPCatalogConfig config)
        {
            this.config = config;
            productService = UnityIAPServices.DefaultProduct();
            productService.OnProductsFetched += HandleProductsFetched;
            productService.OnProductsFetchFailed += HandleProductsFetchFailed;
        }

        public async Task FetchProductsAsync(float timeoutMilliseconds)
        {
            productFetchError = null;
            productFetchTcs = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            catalogProvider.FetchProducts(
                productService.FetchProductsWithNoRetries,
                DefaultStoreHelper.GetDefaultStoreName()
            );

            var finished = await Task.WhenAny(
                productFetchTcs.Task,
                Task.Delay(TimeSpan.FromMilliseconds(timeoutMilliseconds))
            );

            if (finished != productFetchTcs.Task)
            {
                throw new TimeoutException(string.Format(TimeoutErrorFormat, timeoutMilliseconds));
            }

            if (!productFetchTcs.Task.Result)
            {
                throw new InvalidOperationException(
                    string.Format(ProductFetchErrorFormat, productFetchError)
                );
            }
        }

        private void HandleProductsFetchFailed(ProductFetchFailed failed)
        {
            productFetchError = failed?.ToString() ?? UnknownFetchError;
            productFetchTcs.TrySetResult(false);
        }

        private void HandleProductsFetched(List<Product> list)
        {
            Products = GetProductsInfo();

            var present = new HashSet<string>(Products.Select(p => p.Id));
            var missing = config
                .Products.Where(p => p != null)
                .Where(p => !string.IsNullOrWhiteSpace(p.id) && !present.Contains(p.id))
                .Select(p => p.id);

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

            productFetchTcs.TrySetResult(true);
        }

        public bool VerifyProductExists(string productId)
        {
            if (productService == null)
            {
                throw new InvalidOperationException(NoProductServiceError);
            }

            return productService?.GetProducts()?.First(p => p.definition.id == productId) != null;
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
