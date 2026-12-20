using System;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IIAPPurchasingService
    {
        event Action<FetchPurchasesResult> PurchasesFetched;

        /// <summary>
        /// Raised for every order update, including orders not started by <see cref="Purchase"/>
        /// (pending orders from earlier sessions, approved deferred purchases).
        /// Subscribe before fetching purchases so none are missed.
        /// </summary>
        event Action<PurchaseResult> PurchaseUpdated;

        Task<FetchPurchasesResult> FetchPurchasesAsync(TimeSpan timeout);

        void Purchase(string productId);
    }
}
