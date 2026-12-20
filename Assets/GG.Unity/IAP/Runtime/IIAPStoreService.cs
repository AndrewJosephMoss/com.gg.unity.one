using System;
using System.Threading.Tasks;

namespace GG.Unity.IAP
{
    public interface IIAPStoreService
    {
        event Action Connected;
        event Action<string> Disconnected;
        Task<StoreConnectResult> ConnectAsync(TimeSpan timoeout);
    }
}
