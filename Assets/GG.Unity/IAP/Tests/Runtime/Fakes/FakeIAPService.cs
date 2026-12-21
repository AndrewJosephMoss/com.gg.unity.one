// ***Claude created tests***
using System;
using System.Collections.Generic;

namespace GG.Unity.IAP.Tests
{
    /// <summary>Records the calls IAPServiceHost makes on its service.</summary>
    public sealed class FakeIAPService : IIAPService
    {
        public int InitialiseCount { get; private set; }
        public int RefreshPurchasesCount { get; private set; }
        public int DisposeCount { get; private set; }

        public IAPState State { get; set; } = IAPState.Uninitialised;
        public IReadOnlyList<ProductInfo> Products { get; } = new List<ProductInfo>();

        // The host never subscribes, so empty accessors avoid "event is never used" warnings.
        public event Action<IAPState> StateChanged
        {
            add { }
            remove { }
        }

        public event Action ProductsChanged
        {
            add { }
            remove { }
        }

        public event Action<PurchaseResult> PurchaseUpdated
        {
            add { }
            remove { }
        }

        public void Initialise() => InitialiseCount++;

        public void Purchase(string productId) { }

        public void RefreshPurchases() => RefreshPurchasesCount++;

        public bool IsOwned(string productId) => false;

        public ProductState GetProductState(string productId) => ProductState.Unavailable;

        public void Dispose() => DisposeCount++;
    }
}
