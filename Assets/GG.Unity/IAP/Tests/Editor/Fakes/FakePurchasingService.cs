// ***Claude created tests***
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GG.Unity.IAP.Tests
{
    public sealed class FakePurchasingService : IIAPPurchasingService, IDisposable
    {
        public const string CallName = "purchases";

        private readonly List<string> callLog;

        public FakePurchasingService(List<string> callLog = null)
        {
            this.callLog = callLog;
            OnFetch = _ =>
                Task.FromResult(
                    new FetchPurchasesResult(
                        FetchStatus.Success,
                        ownedProducts: new List<string>(Owned),
                        deferredProducts: new List<string>(Deferred)
                    )
                );
        }

        public event Action<FetchPurchasesResult> PurchasesFetched;
        public event Action<PurchaseResult> PurchaseUpdated;

        /// <summary>What the default fetch reports as owned. Change it between fetches to simulate refunds.</summary>
        public List<string> Owned { get; } = new List<string>();

        /// <summary>What the default fetch reports as deferred (for example Ask to Buy).</summary>
        public List<string> Deferred { get; } = new List<string>();

        /// <summary>Decides what a fetch returns. Defaults to a success built from Owned and Deferred.</summary>
        public Func<TimeSpan, Task<FetchPurchasesResult>> OnFetch { get; set; }

        public List<string> PurchaseCalls { get; } = new List<string>();
        public int FetchCalls { get; private set; }
        public TimeSpan? LastFetchTimeout { get; private set; }
        public int DisposeCount { get; private set; }
        public int PurchasesFetchedSubscriberCount => PurchasesFetched?.GetInvocationList().Length ?? 0;
        public int PurchaseUpdatedSubscriberCount => PurchaseUpdated?.GetInvocationList().Length ?? 0;

        // Like a real implementation, raises PurchasesFetched when the fetch finishes and also returns the result.
        public async Task<FetchPurchasesResult> FetchPurchasesAsync(TimeSpan timeout)
        {
            FetchCalls++;
            LastFetchTimeout = timeout;
            callLog?.Add(CallName);

            FetchPurchasesResult result = await OnFetch(timeout);
            PurchasesFetched?.Invoke(result);
            return result;
        }

        public void Purchase(string productId)
        {
            PurchaseCalls.Add(productId);
        }

        /// <summary>Simulates the store reporting an order update.</summary>
        public void RaisePurchaseUpdated(PurchaseResult result) => PurchaseUpdated?.Invoke(result);

        public void Dispose() => DisposeCount++;
    }
}
