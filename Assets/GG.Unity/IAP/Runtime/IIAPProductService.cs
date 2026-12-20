using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IIAPProductService
    {
        event Action<FetchProductsResult> ProductsFetched;
        IReadOnlyList<ProductInfo> Products { get; }
        Task<FetchProductsResult> FetchProductsAsync(TimeSpan timeout);
    }
}
