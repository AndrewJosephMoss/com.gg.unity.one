using System;
using System.Collections.Generic;

namespace GG.Unity.IAP
{
    public interface IIAPService : IDisposable
    {
        IAPState State { get; }
        IReadOnlyList<ProductInfo> Products { get; }

        event Action<IAPState> StateChanged;

        /// <summary>Raised when the product list, ownership or any product's state changes.</summary>
        event Action ProductsChanged;

        /// <summary>
        /// Raised for every purchase update, including orders not started by <see cref="Purchase"/>.
        /// State has already been updated when this is raised.
        /// </summary>
        event Action<PurchaseResult> PurchaseUpdated;

        void Initialise();
        void Purchase(string productId);
        void RefreshPurchases();

        bool IsOwned(string productId);
        ProductState GetProductState(string productId);
    }
}