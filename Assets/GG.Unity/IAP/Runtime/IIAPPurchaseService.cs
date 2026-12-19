using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IIAPPurchasingService
    {
        event Action<IReadOnlyList<string>> PurchasesFetched;
        event Action<PurchaseResult> PurchaseUpdated;
        Task<FetchResult> FetchPurchasesAsync(float timeoutMilliseconds);
        Task<PurchaseResult> PurchaseAsync(
            string productId, 
            CancellationToken cancellationToken);
    }
}
