using System;
using System.Collections.Generic;

namespace GG.Unity.UserInterface.Panels
{
    public static class LoadingExtensions
    {
        /// <summary>
        /// Show the loading panel until the returned handle is disposed. If several pieces of work overlap, they
        /// share one panel, and it stays until the last one is done.
        /// </summary>
        /// <example>
        /// <code>
        /// using (var loading = panels.ShowLoading(loadingDefinition, "Saving…"))
        /// {
        ///     await Save(progress => loading.Report(progress));
        /// }
        /// </code>
        /// </example>
        public static LoadingHandle ShowLoading(
            this IPanelService service,
            LoadingPanelDefinition definition,
            string message = null
        )
        {
            var open = service.TryGetOpen(definition, out var panel)
                ? panel.Args as LoadingState
                : null;
            if (open != null)
            {
                return open.Add(message);
            }

            var state = new LoadingState();
            var handle = state.Add(message);
            service.Open(definition, state);
            return handle;
        }
    }

    /// <summary>One piece of work that keeps the loading panel open. Dispose it when the work is done.</summary>
    public sealed class LoadingHandle : IDisposable, IProgress<float>
    {
        private readonly LoadingState state;

        public string Message { get; private set; }

        /// <summary>From 0 to 1, or null if it was never reported.</summary>
        public float? Progress { get; private set; }

        internal LoadingHandle(LoadingState state, string message)
        {
            this.state = state;
            Message = message;
        }

        /// <param name="progress">From 0 to 1.</param>
        public void Report(float progress) => Report(progress, Message);

        /// <param name="progress">From 0 to 1.</param>
        /// <param name="message">Replaces the current message.</param>
        public void Report(float progress, string message)
        {
            Progress = Math.Clamp(progress, 0f, 1f);
            Message = message;
            state.NotifyChanged();
        }

        public void Dispose() => state.Remove(this);
    }

    /// <summary>The work an open loading panel is waiting for.</summary>
    public sealed class LoadingState
    {
        private readonly List<LoadingHandle> work = new(); // oldest first

        internal event Action Changed;

        /// <summary>The panel shows the work that started last.</summary>
        public LoadingHandle Current => work.Count > 0 ? work[^1] : null;

        internal LoadingState() { }

        internal LoadingHandle Add(string message)
        {
            var handle = new LoadingHandle(this, message);
            work.Add(handle);
            NotifyChanged();
            return handle;
        }

        internal void Remove(LoadingHandle handle)
        {
            if (work.Remove(handle))
            {
                NotifyChanged();
            }
        }

        internal void NotifyChanged() => Changed?.Invoke();
    }
}
