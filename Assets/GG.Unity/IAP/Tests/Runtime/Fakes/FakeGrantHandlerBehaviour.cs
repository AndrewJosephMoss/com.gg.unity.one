// ***Claude created tests***
using System.Threading.Tasks;

namespace GG.Unity.IAP.Tests
{
    public sealed class FakeGrantHandlerBehaviour : GrantHandlerBehaviour
    {
        public override Task<GrantResult> GrantProductsAsync(GrantRequest request)
        {
            return Task.FromResult(GrantResult.From(null, GrantStatus.Success));
        }
    }
}
