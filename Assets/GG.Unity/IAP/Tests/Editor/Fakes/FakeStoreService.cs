// ***Claude created tests***
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GG.Unity.IAP.Tests
{
    public sealed class FakeStoreService : IIAPStoreService, IDisposable
    {
        public const string CallName = "connect";

        private readonly List<string> callLog;

        public FakeStoreService(List<string> callLog = null)
        {
            this.callLog = callLog;
        }

        public event Action Connected;
        public event Action<string> Disconnected;

        /// <summary>Decides what ConnectAsync returns. Defaults to an immediate successful connection.</summary>
        public Func<TimeSpan, Task<StoreConnectResult>> OnConnect { get; set; } =
            _ => Task.FromResult(new StoreConnectResult(ConnectStatus.Connected));

        public int ConnectCalls { get; private set; }
        public TimeSpan? LastConnectTimeout { get; private set; }
        public int DisposeCount { get; private set; }
        public int DisconnectedSubscriberCount => Disconnected?.GetInvocationList().Length ?? 0;

        public Task<StoreConnectResult> ConnectAsync(TimeSpan timeout)
        {
            ConnectCalls++;
            LastConnectTimeout = timeout;
            callLog?.Add(CallName);
            return OnConnect(timeout);
        }

        public void RaiseConnected() => Connected?.Invoke();

        public void RaiseDisconnected(string error) => Disconnected?.Invoke(error);

        public void Dispose() => DisposeCount++;
    }
}
