using System;
using UnityEngine;

namespace GG.Unity.IAP.UnityPurchasing
{
    [CreateAssetMenu(menuName = "GG.Unity/IAP/Unity IAP Service Factory", fileName = "UnityIAPServiceFactory")]
    public sealed class UnityIAPServiceFactory : ScriptableObject, IIAPServiceFactory
    {
        public IIAPService Create(IAPCatalogConfig catalog, IGrantHandler grantHandler, IAPSettings settings)
        {
            if (catalog == null)
            {
                throw new ArgumentNullException(nameof(catalog));
            }

            if (grantHandler == null)
            {
                throw new ArgumentNullException(nameof(grantHandler));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            return new IAPService(
                new UnityIAPStoreService(),
                new UnityIAPProductService(catalog),
                new UnityIAPPurchaseService(grantHandler),
                settings
            );
        }
    }
}
