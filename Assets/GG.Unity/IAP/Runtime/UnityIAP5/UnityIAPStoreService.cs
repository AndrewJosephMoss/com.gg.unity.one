using System;
using System.Threading.Tasks;
using UnityEngine.Purchasing;

namespace GG.Unity.IAP
{
    /// <summary>
    /// Async wrapper around Unity event driven store connection
    /// </summary>
    public class UnityIAPStoreService : IIAPStoreService, IDisposable
    {
        private const string UnknownConnectionFailure = "Unkown";

        public event Action<string> Disconnected;

        private IStoreService store;
        private string connectionFailure;

        public UnityIAPStoreService()
        {
            store = UnityIAPServices.DefaultStore();
            store.OnStoreDisconnected += HandleStoreDisconnected;
        }

        public async Task ConnectAsync()
        {
            connectionFailure = null;
            await store.Connect();

            if (connectionFailure != null)
            {
                throw new InvalidOperationException(
                    "Store connection failed: " + connectionFailure
                );
            }
        }

        private void HandleStoreDisconnected(StoreConnectionFailureDescription failure)
        {
            connectionFailure = failure?.ToString() ?? UnknownConnectionFailure;
            Disconnected?.Invoke(connectionFailure);
        }

        public void Dispose()
        {
            store.OnStoreDisconnected -= HandleStoreDisconnected;
        }
    }
}
