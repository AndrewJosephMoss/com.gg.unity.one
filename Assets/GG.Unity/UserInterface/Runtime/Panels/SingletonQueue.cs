using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>OpenAsync calls waiting for an open singleton to close, oldest first.</summary>
    internal sealed class SingletonQueue
    {
        public sealed class Request
        {
            private readonly TaskCompletionSource<Panel> opened = new(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            public PanelDefinition Definition { get; }
            public object Args { get; }
            public Task<Panel> Opened => opened.Task;

            public Request(PanelDefinition definition, object args)
            {
                Definition = definition;
                Args = args;
            }

            /// <summary>Hand over the caller's panel, or null if it won't get one.</summary>
            public void Complete(Panel panel) => opened.TrySetResult(panel);

            public void Cancel(CancellationToken cancellationToken = default) =>
                opened.TrySetCanceled(cancellationToken);
        }

        private readonly List<Request> requests = new();

        /// <summary>Wait in line. Cancelling the token gives up the place without affecting anyone else.</summary>
        public async Task<Panel> Wait(
            PanelDefinition definition,
            object args,
            CancellationToken cancellationToken
        )
        {
            var request = new Request(definition, args);
            requests.Add(request);

            using (
                cancellationToken.Register(
                    () =>
                    {
                        if (requests.Remove(request))
                        {
                            request.Cancel(cancellationToken);
                        }
                    },
                    useSynchronizationContext: true
                )
            )
            {
                return await request.Opened;
            }
        }

        public bool TryTake(PanelDefinition definition, out Request request)
        {
            int index = requests.FindIndex(r => r.Definition == definition);
            if (index < 0)
            {
                request = null;
                return false;
            }

            request = requests[index];
            requests.RemoveAt(index);
            return true;
        }

        /// <summary>Send everyone away without a panel, as if theirs had been dismissed.</summary>
        public void DismissAll()
        {
            foreach (var request in TakeAll())
            {
                request.Complete(null);
            }
        }

        public void CancelAll()
        {
            foreach (var request in TakeAll())
            {
                request.Cancel();
            }
        }

        private Request[] TakeAll()
        {
            var all = requests.ToArray();
            requests.Clear();
            return all;
        }
    }
}
