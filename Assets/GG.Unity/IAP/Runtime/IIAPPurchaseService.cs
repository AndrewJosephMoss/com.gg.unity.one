using System;
using System.Threading;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IIAPPurchasingService
    {
        event Action<FetchPurchasesResult> PurchasesFetched;
        event Action<PurchaseResult> PurchaseUpdated;
        Task<FetchPurchasesResult> FetchPurchasesAsync(TimeSpan timeout);
        Task<PurchaseResult> PurchaseAsync(string productId, CancellationToken cancellationToken);
    }
}
