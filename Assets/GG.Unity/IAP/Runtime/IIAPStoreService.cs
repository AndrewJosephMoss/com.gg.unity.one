using System;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IIAPStoreService
    {
        event Action<string> Disconnected;
        Task ConnectAsync();
    }
}
