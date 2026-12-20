using System;
using System.Collections.Generic;
using UnityEngine.Purchasing;
using UnityEngine.Purchasing.Extension;

namespace GG.Unity.IAP.UnityPurchasing
{
    public class UnityIAPCatalogProviderBuilder
    {
        public static ICatalogProvider GetCatalogProvider(IAPCatalogConfig config)
        {
            ICatalogProvider catalogProvider = new CatalogProvider();

            var definitions = new List<ProductDefinition>();
            var storeSpecific = new Dictionary<string, StoreSpecificIds>();

            foreach (var entry in config.Products)
            {
                if (string.IsNullOrWhiteSpace(entry.id))
                {
                    continue;
                }

                definitions.Add(new ProductDefinition(entry.id, ToProductType(entry.type)));

                bool hasOverride =
                    !string.IsNullOrWhiteSpace(entry.googlePlayId)
                    || !string.IsNullOrWhiteSpace(entry.appleAppStoreId);

                if (!hasOverride)
                {
                    continue;
                }

                storeSpecific[entry.id] = new StoreSpecificIds
                {
                    { PickId(entry.googlePlayId, entry.id), GooglePlay.Name },
                    { PickId(entry.appleAppStoreId, entry.id), AppleAppStore.Name },
                };
            }

            catalogProvider.AddProducts(definitions, storeSpecific);

            return catalogProvider;
        }

        private static ProductType ToProductType(IAPProductType kind)
        {
            switch (kind)
            {
                case IAPProductType.Consumable:
                    return ProductType.Consumable;
                case IAPProductType.NonConsumable:
                    return ProductType.NonConsumable;
                case IAPProductType.Subscription:
                    return ProductType.Subscription;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
            }
        }

        private static string PickId(string overrideId, string fallback) =>
            string.IsNullOrWhiteSpace(overrideId) ? fallback : overrideId;
    }
}
