using System;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Base class for a panel's behaviour, with typed args and result. A new instance is created each
    /// time the panel opens, so it can hold state.
    /// </summary>
    /// <remarks>
    /// Order of calls: <see cref="Bind"/>, <see cref="OnOpened"/>, then <see cref="Bind"/> again after
    /// each UI reload, then <see cref="OnClosed"/>.
    /// </remarks>
    /// <typeparam name="TArgs">What the caller passes in.</typeparam>
    /// <typeparam name="TResult">What the panel closes with.</typeparam>
    public abstract class PanelController<TArgs, TResult> : IPanelController, IPanelReloadHandler
    {
        private bool opened;

        protected Panel Panel { get; private set; }

        /// <summary>The args passed to Open, or default if there were none.</summary>
        protected TArgs Args { get; private set; }

        /// <summary>The panel's host element. Replaced by a UI reload, so don't store it or its children outside Bind.</summary>
        protected VisualElement Root => Panel.Root;

        /// <summary>Use this to open other panels.</summary>
        protected IPanelService Service => Panel.Service;

        /// <summary>
        /// Fill in the UI and register UI callbacks. Runs when the panel opens and again if the UI
        /// reloads, always on fresh elements. Subscribe to anything outside the UI in <see cref="OnOpened"/>.
        /// </summary>
        protected abstract void Bind();

        /// <summary>Runs once, after the first <see cref="Bind"/>. The place to subscribe to game events.</summary>
        protected virtual void OnOpened() { }

        /// <summary>Runs once when the panel closes, if <see cref="OnOpened"/> ran. Undo its subscriptions here.</summary>
        protected virtual void OnClosed() { }

        /// <summary>Close the panel with an answer.</summary>
        protected void Close(TResult result) => Panel.Close(result);

        /// <summary>Close the panel without an answer, like Back does.</summary>
        protected void Dismiss() => Panel.Close();

        void IPanelController.OnOpen(Panel panel)
        {
            Panel = panel;
            Args = ReadArgs(panel);
            Bind();

            if (panel.IsOpen) // Bind may have closed it
            {
                opened = true;
                OnOpened();
            }
        }

        void IPanelReloadHandler.OnReload(Panel panel) => Bind();

        void IPanelController.OnClose(Panel panel)
        {
            if (opened)
            {
                OnClosed();
            }
        }

        private static TArgs ReadArgs(Panel panel) =>
            panel.Args switch
            {
                null => default,
                TArgs args => args,
                _ => throw new InvalidOperationException(
                    $"'{panel.Definition.name}' takes {typeof(TArgs).Name}, but was opened with {panel.Args.GetType().Name}."
                ),
            };
    }

    /// <summary>A controller for a panel that takes args but doesn't return anything.</summary>
    public abstract class PanelController<TArgs> : PanelController<TArgs, object> { }

    /// <summary>A controller for a panel that takes no args and doesn't return anything.</summary>
    public abstract class PanelController : PanelController<object, object> { }
}
