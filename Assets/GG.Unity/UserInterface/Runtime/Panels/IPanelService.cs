using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GG.Unity.UserInterface.Panels
{
    public interface IPanelService
    {
        event Action<Panel> PanelOpened;

        /// <summary>Raised once for every panel that raised <see cref="PanelOpened"/>.</summary>
        event Action<Panel> PanelClosed;

        /// <summary>Open panels, bottom to top (ordered by layer, then by open order).</summary>
        IReadOnlyList<Panel> OpenPanels { get; }

        /// <summary>The topmost open panel, or null.</summary>
        Panel Top { get; }

        bool IsAttached { get; }

        /// <summary>
        /// Open a panel. Safe to call before the renderer has provided a root; the panel appears once attached.
        /// If the definition is a singleton that is already open, it is brought to front and returned. The new args
        /// are ignored with a warning; use <see cref="OpenAsync{T}"/> when each call needs its own answer.
        /// Returns null if the panel can't be opened, including when its controller throws from OnOpen.
        /// </summary>
        Panel Open(PanelDefinition definition, object args = null);

        /// <summary>
        /// Open a panel and wait for it to close. Returns the close result cast to T, or default if it was
        /// dismissed or couldn't be opened. Use a nullable T (e.g. <c>bool?</c>) to tell "dismissed" from "no".
        /// </summary>
        /// <remarks>
        /// If the definition is a singleton that is already open, the call waits until that panel closes and
        /// then opens its own, so callers never share a result. Waiting calls open in order.
        /// </remarks>
        /// <exception cref="OperationCanceledException">
        /// The token was cancelled, the service was disposed (e.g. the scene unloaded), or the panel couldn't
        /// be restored after a UI reload.
        /// </exception>
        Task<T> OpenAsync<T>(
            PanelDefinition definition,
            object args = null,
            CancellationToken cancellationToken = default
        );

        void Close(Panel panel, object result = null);

        /// <summary>
        /// Handle a Back/Cancel request. Closes the topmost panel that allows it.
        /// Returns true if the request was consumed (a panel closed, or a modal blocked it).
        /// </summary>
        bool CloseTopPanel();

        /// <summary>
        /// Close every open panel, and drop OpenAsync calls still waiting for a singleton (they return default).
        /// </summary>
        void CloseAll();

        bool IsOpen(PanelDefinition definition);

        /// <summary>Find the topmost open instance of a definition.</summary>
        bool TryGetOpen(PanelDefinition definition, out Panel panel);
    }
}
