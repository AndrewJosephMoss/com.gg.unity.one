using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.Purchasing;

namespace GG.Unity.IAP
{
    /// <summary>
    /// Async wrapper around Unity event driven store connection
    /// </summary>
    public class UnityIAPStoreService : IIAPStoreService, IDisposable
    {
        private const string UnknownConnectionFailure = "Unknown";
        private const string NoStoreServiceError = "Unity Store service not created";
        private const string ConnectionAlreadyInProcess = "Store connection attempt already in process";
        private const string StoreConnectionFailedFormat = "Store connection failed: {0}";
        private const string TimeoutErrorFormat = "Store connection timed out after {0}ms.";
        private const string NegativeTimeoutError = "Timeout must be positive.";
        private const string DisposedError = "Store service disposed during connection";

        public event Action Connected;
        public event Action<string> Disconnected;

        private IStoreService store;
        private TaskCompletionSource<StoreConnectResult> connectTcs;
        private bool disposed;

        public UnityIAPStoreService()
        {
            store = UnityIAPServices.DefaultStore();
            store.OnStoreConnected += HandleStoreConnected;
            store.OnStoreDisconnected += HandleStoreDisconnected;
        }

        public async Task<StoreConnectResult> ConnectAsync(TimeSpan timeout)
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(UnityIAPStoreService));
            }

            if (timeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout), NegativeTimeoutError);
            }
            
            if (store == null)
            {
                return new StoreConnectResult(
                    ConnectStatus.Failed,
                    error: NoStoreServiceError);
            }

            if (store.GetConnectionState() == ConnectionState.Connected)
            {
                return new StoreConnectResult(
                    ConnectStatus.Connected
                );
            }

            if (connectTcs != null)
            {
                return new StoreConnectResult(
                    ConnectStatus.Connecting,
                    error: ConnectionAlreadyInProcess);
            }

            var tcs = new TaskCompletionSource<StoreConnectResult>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );
            connectTcs = tcs;

            using (var timeoutCts = new CancellationTokenSource())
            {
                try
                {
                    _ = store.Connect();
                    var timeoutTask = Task.Delay(
                        timeout,
                        timeoutCts.Token);

                    var finished = await Task.WhenAny(
                        tcs.Task, 
                        timeoutTask);

                    if (finished == timeoutTask)
                    {
                        tcs.TrySetResult(
                            new StoreConnectResult(
                                status: ConnectStatus.Failed,
                                error: string.Format(TimeoutErrorFormat, timeout.TotalMilliseconds)
                            )
                        );
                    }
                }
                catch(Exception e)
                {
                    StoreConnectResult result = new StoreConnectResult(
                        ConnectStatus.Failed,
                        error: string.Format(StoreConnectionFailedFormat, e.Message)
                    );
                    tcs.TrySetResult(result);
                }
                finally
                {
                    timeoutCts.Cancel();
                    if (connectTcs == tcs)
                    {
                        connectTcs = null;
                    }
                }

                return await tcs.Task;
            }
        }

        private void HandleStoreConnected()
        {
            StoreConnectResult result = new StoreConnectResult(ConnectStatus.Connected);
            connectTcs?.TrySetResult(result);
            Connected?.Invoke();
        }

        private void HandleStoreDisconnected(StoreConnectionFailureDescription failure)
        {
            string error = failure?.message ?? UnknownConnectionFailure;
            StoreConnectResult result = new StoreConnectResult(
                ConnectStatus.Failed,
                error: error
            );
            connectTcs?.TrySetResult(result);
            Disconnected?.Invoke(error);
        }

        public void Dispose()
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            connectTcs?.TrySetResult(
                new StoreConnectResult(
                    ConnectStatus.Failed,
                    error: DisposedError)
            );

            if (store != null)
            {
                store.OnStoreConnected -= HandleStoreConnected;
                store.OnStoreDisconnected -= HandleStoreDisconnected;
            }
        }
    }
}
