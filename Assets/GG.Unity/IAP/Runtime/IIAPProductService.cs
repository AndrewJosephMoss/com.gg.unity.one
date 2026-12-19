using System.Collections.Generic;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IIAPProductService
    {
        IReadOnlyList<ProductInfo> Products { get; }

        Task FetchProductsAsync(float timeoutMilliseconds);
    }
}
