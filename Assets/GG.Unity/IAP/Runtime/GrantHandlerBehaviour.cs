using System.Threading.Tasks;
using UnityEngine;

namespace GG.Unity.IAP
{
    public abstract class GrantHandlerBehaviour : MonoBehaviour, IGrantHandler
    {
        public abstract Task<GrantResult> GrantProductsAsync(GrantRequest request);
    }
}