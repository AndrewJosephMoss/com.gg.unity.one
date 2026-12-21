// ***Claude created tests***
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GG.Unity.IAP.Tests
{
    public sealed class FakeProductService : IIAPProductService, IDisposable
    {
        public const string CallName = "products";

        private readonly List<string> callLog;

        public FakeProductService(List<string> callLog = null)
        {
            this.callLog = callLog;
        }

        public event Action<FetchProductsResult> ProductsFetched;

        public List<ProductInfo> ProductList { get; } = new List<ProductInfo>();
        public IReadOnlyList<ProductInfo> Products => ProductList;

        /// <summary>Decides what a fetch returns. Defaults to an immediate success.</summary>
        public Func<TimeSpan, Task<FetchProductsResult>> OnFetch { get; set; } =
            _ => Task.FromResult(new FetchProductsResult(FetchStatus.Success));

        public int FetchCalls { get; private set; }
        public TimeSpan? LastFetchTimeout { get; private set; }
        public int DisposeCount { get; private set; }
        public int ProductsFetchedSubscriberCount => ProductsFetched?.GetInvocationList().Length ?? 0;

        // Like a real implementation, raises ProductsFetched when the fetch finishes and also returns the result.
        public async Task<FetchProductsResult> FetchProductsAsync(TimeSpan timeout)
        {
            FetchCalls++;
            LastFetchTimeout = timeout;
            callLog?.Add(CallName);

            FetchProductsResult result = await OnFetch(timeout);
            ProductsFetched?.Invoke(result);
            return result;
        }

        public void Dispose() => DisposeCount++;
    }
}
