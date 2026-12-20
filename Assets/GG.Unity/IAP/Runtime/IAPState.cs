using System.Collections.Generic;

namespace GG.Unity.IAP
{
    public enum IAPState
    {
        Uninitialised,
        Initialising,
        WaitingToRetry,
        Ready,
    }

    public enum IAPProductType
    {
        Consumable,
        NonConsumable,
        Subscription,
    }

    public enum PurchaseStatus
    {
        Success,
        Cancelled,
        Failed,
        Deferred,
        NotReady,
        UnknownProduct,
        Busy,
    }

    public enum FetchStatus
    {
        Success,
        Failed,
    }

    public enum ConnectStatus
    {
        Connecting,
        Connected,
        Failed,
    }

    /// <summary>Immutable snapshot of a store product. Safe to cache and bind to UI.</summary>
    public sealed class ProductInfo
    {
        public string Id { get; }
        public IAPProductType Kind { get; }
        public string Title { get; }
        public string Description { get; }
        public string LocalisedPrice { get; }
        public decimal Price { get; }
        public string CurrencyCode { get; }
        public bool AvailableToPurchase { get; }

        public ProductInfo(
            string id,
            IAPProductType kind,
            string title,
            string description,
            string localisedPrice,
            decimal price,
            string currencyCode,
            bool availableToPurchase
        )
        {
            Id = id;
            Kind = kind;
            Title = title;
            Description = description;
            LocalisedPrice = localisedPrice;
            Price = price;
            CurrencyCode = currencyCode;
            AvailableToPurchase = availableToPurchase;
        }
    }

    public readonly struct PurchaseResult
    {
        public PurchaseStatus Status { get; }
        public IEnumerable<string> ProductIds { get; }
        public string TransactionId { get; }
        public string Error { get; }

        public bool IsSuccess => Status == PurchaseStatus.Success;

        public PurchaseResult(
            PurchaseStatus status,
            IEnumerable<string> productIds,
            string transactionId = null,
            string error = null
        )
        {
            Status = status;
            ProductIds = productIds;
            TransactionId = transactionId;
            Error = error;
        }

        public static PurchaseResult FromSingleId(
            PurchaseStatus status,
            string productId,
            string transactionId = null,
            string error = null
        )
        {
            return new PurchaseResult(
                status,
                new List<string>() { productId },
                transactionId,
                error
            );
        }

        public override string ToString() =>
            $"{Status} (products: {string.Join(",", ProductIds)}, txn: {TransactionId ?? "-"}{(Error != null ? ", error: " + Error : string.Empty)})";
    }

    public readonly struct FetchPurchasesResult
    {
        public FetchStatus Status { get; }
        public string Error { get; }
        public IReadOnlyList<string> OwnedProducts { get; }
        public IReadOnlyList<string> DeferredProducts { get; }

        public FetchPurchasesResult(
            FetchStatus status,
            string error = null,
            IReadOnlyList<string> ownedProducts = null,
            IReadOnlyList<string> deferredProducts = null
        )
        {
            Status = status;
            Error = error;
            OwnedProducts = ownedProducts;
            DeferredProducts = deferredProducts;
        }
    }

    public readonly struct FetchProductsResult
    {
        public FetchStatus Status { get; }
        public string Error { get; }
        public HashSet<string> PresentProducts { get; }
        public HashSet<string> MissingProducts { get; }

        public FetchProductsResult(
            FetchStatus status,
            string error = null,
            HashSet<string> presentProducts = null,
            HashSet<string> missingProducts = null
        )
        {
            Status = status;
            Error = error;
            PresentProducts = presentProducts;
            MissingProducts = missingProducts;
        }
    }

    public readonly struct StoreConnectResult
    {
        public ConnectStatus Status { get; }
        public string Error { get; }

        public StoreConnectResult(
            ConnectStatus status,
            string error = null
        )
        {
            Status = status;
            Error = error;
        }
    }
}
