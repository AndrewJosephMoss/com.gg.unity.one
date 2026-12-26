using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Owns the panel stack and its layers, and opens and closes panels.
    /// Focus is handled by <see cref="PanelFocus"/>, and waiting singletons by <see cref="SingletonQueue"/>.
    /// </summary>
    /// <remarks>
    /// Main thread only. All bookkeeping is final before any callback runs, so controllers and
    /// event handlers may open or close panels (including their own) from inside callbacks.
    /// Exceptions thrown by callbacks are logged and never corrupt the stack.
    /// The element tree is rebuilt if Unity releases it during a UI reload; see <see cref="IPanelReloadHandler"/>.
    /// </remarks>
    public sealed class PanelManagingService : IPanelService, IDisposable
    {
        private const string ContainerName = "panel-container";
        private const string LayerPrefix = "panel-layer--";

        private readonly StyleSheet styleSheet;
        private readonly Dictionary<PanelLayer, VisualElement> layers = new();
        private readonly Dictionary<PanelDefinition, Panel> singletons = new();
        private readonly List<Panel> stack = new(); // bottom → top, by layer then open order
        private readonly HashSet<Panel> closing = new(); // logically closed, transition still playing
        private readonly SingletonQueue queue = new();
        private readonly PanelFocus focus;

        private VisualElement container;
        private VisualElement attachedRoot;
        private bool disposing;
        private bool disposed;

        public event Action<Panel> PanelOpened;
        public event Action<Panel> PanelClosed;

        public IReadOnlyList<Panel> OpenPanels => stack;
        public Panel Top => stack.Count > 0 ? stack[^1] : null;
        public bool IsAttached => attachedRoot != null && container.parent == attachedRoot;

        public PanelManagingService(StyleSheet styleSheet = null)
        {
            this.styleSheet = styleSheet;
            focus = new PanelFocus(stack);
            BuildContainer();
        }

        #region Attachment

        /// <summary>Call whenever the PanelRenderer provides a (new) root.</summary>
        public void Attach(VisualElement root)
        {
            ThrowIfDisposed();
            if (root == null)
            {
                Debug.LogError("PanelManagingService.Attach: root is null.");
                return;
            }
            if (IsAttached && attachedRoot == root)
            {
                return;
            }

            Detach();
            EnsureContainer();
            attachedRoot = root;
            root.Add(container);
            focus.Attach(root);
        }

        public void Detach()
        {
            focus.Detach();
            attachedRoot = null;
            container.RemoveFromHierarchy();

            // The scheduler is paused while detached, so finish close transitions now. Otherwise these
            // panels would reappear for a moment on the next Attach.
            ReleaseClosing();
        }

        private void BuildContainer()
        {
            container = new VisualElement
            {
                name = ContainerName,
                pickingMode = PickingMode.Ignore,
            };
            Panel.Stretch(container);

            if (styleSheet != null)
            {
                container.styleSheets.Add(styleSheet);
            }

            layers.Clear();
            foreach (
                var layer in Enum.GetValues(typeof(PanelLayer))
                    .Cast<PanelLayer>()
                    .OrderBy(l => (int)l)
            )
            {
                string layerName = LayerPrefix + layer.ToString().ToLowerInvariant();
                var element = new VisualElement
                {
                    name = layerName,
                    pickingMode = PickingMode.Ignore,
                };
                element.AddToClassList(layerName);
                Panel.Stretch(element);
                container.Add(element);
                layers[layer] = element;
            }
        }

        /// <summary>
        /// Rebuild the element tree if Unity has released it. On a reload the PanelRenderer releases
        /// everything under its old root before it raises the reload callback, and released elements
        /// throw if they're added to a hierarchy again.
        /// </summary>
        private void EnsureContainer()
        {
            if (!container.resourcesReleased)
            {
                return;
            }

            BuildContainer();
            ReleaseClosing();

            foreach (var panel in stack.ToArray())
            {
                if (panel.IsOpen)
                {
                    RebuildPanel(panel);
                }
            }

            // Callbacks may have opened or reordered panels meanwhile: match draw order to the stack.
            foreach (var panel in stack)
            {
                panel.Root.BringToFront();
            }

            // Focus was lost with the old elements.
            container.schedule.Execute(() =>
            {
                if (focus.Current == null)
                {
                    focus.FocusTopmost();
                }
            });
        }

        private void RebuildPanel(Panel panel)
        {
            var handler = panel.Controller as IPanelReloadHandler;
            if (panel.Controller != null && handler == null)
            {
                Debug.LogWarning(
                    $"Closing '{panel.Definition.name}': the UI reloaded and its controller doesn't implement {nameof(IPanelReloadHandler)}.",
                    panel.Definition
                );
                CloseInternal(panel, null, canceled: true);
                return;
            }

            try
            {
                panel.BuildRoot();
                GetLayerElement(panel.Definition.Layer).Add(panel.Root);
                BindArgs(panel);
                handler?.OnReload(panel);
            }
            catch (Exception e)
            {
                Debug.LogException(e, panel.Definition);
                CloseInternal(panel, null, canceled: true);
                return;
            }

            if (panel.State == PanelState.Open)
            {
                // Already visible before the reload, so don't replay the open transition.
                panel.Root.AddToClassList(Panel.VisibleClass);
            }
            else if (panel.IsOpen)
            {
                ShowAfterFirstLayout(panel);
            }
        }

        #endregion

        #region Open / Close

        public Panel Open(PanelDefinition definition, object args = null)
        {
            ThrowIfDisposed();

            if (disposing)
            {
                return null; // a close callback tried to open another panel during Dispose
            }
            if (definition == null)
            {
                Debug.LogError("Cannot open panel: definition is null.");
                return null;
            }
            if (definition.Tree == null)
            {
                Debug.LogError(
                    $"Cannot open '{definition.name}': no VisualTreeAsset assigned.",
                    definition
                );
                return null;
            }

            EnsureContainer();

            if (definition.Singleton && singletons.TryGetValue(definition, out var existing))
            {
                if (args != null && !ReferenceEquals(args, existing.Args))
                {
                    Debug.LogWarning(
                        $"'{definition.name}' is a singleton that is already open, so the new args are ignored. Use OpenAsync to wait for it to close, or turn off Singleton.",
                        definition
                    );
                }
                BringToFront(existing);
                return existing;
            }

            Panel panel;
            try
            {
                panel = new Panel(definition, this, args);
            }
            catch (Exception e)
            {
                Debug.LogException(e, definition);
                return null;
            }

            panel.PreviousFocus = focus.Current;
            Insert(panel);
            GetLayerElement(definition.Layer).Add(panel.Root);
            if (definition.Singleton)
            {
                singletons[definition] = panel;
            }

            try
            {
                panel.Controller = definition.CreateController();
                BindArgs(panel);
                panel.Controller?.OnOpen(panel);
            }
            catch (Exception e)
            {
                // A half-initialised modal could block the game with no way out, so don't keep it.
                Debug.LogException(e, definition);
                Close(panel);
                return null;
            }

            if (!panel.IsOpen)
            {
                return panel; // closed by its own controller
            }

            panel.Announced = true;
            SafeInvoke(PanelOpened, panel);
            if (!panel.IsOpen)
            {
                return panel;
            }

            focus.BlurBlocked();
            ShowAfterFirstLayout(panel);
            return panel;
        }

        public async Task<T> OpenAsync<T>(
            PanelDefinition definition,
            object args = null,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            // An open singleton belongs to whoever opened it. Wait for our own turn: sharing it would
            // hand this caller the answer to somebody else's question.
            var panel = IsSingletonBusy(definition)
                ? await queue.Wait(definition, args, cancellationToken)
                : Open(definition, args);

            if (panel == null)
            {
                if (disposing)
                {
                    throw new OperationCanceledException("The panel service was disposed.");
                }
                return default;
            }

            object result;
            // useSynchronizationContext: cancellation closes the panel on the Unity main thread.
            using (
                cancellationToken.Register(
                    () =>
                        CloseInternal(
                            panel,
                            null,
                            canceled: true,
                            cancellationToken: cancellationToken
                        ),
                    useSynchronizationContext: true
                )
            )
            {
                // Throws if the panel was cancelled. An answer given before that is still returned.
                result = await panel.Completion;
            }

            if (result is T typed)
            {
                return typed;
            }

            if (result != null)
            {
                Debug.LogError(
                    $"'{definition.name}' closed with a {result.GetType().Name}, but the caller expected {typeof(T).Name}. Returning default.",
                    definition
                );
            }
            return default;
        }

        public void Close(Panel panel, object result = null) =>
            CloseInternal(panel, result, canceled: false);

        private void CloseInternal(
            Panel panel,
            object result,
            bool canceled,
            CancellationToken cancellationToken = default
        )
        {
            if (panel == null || !panel.IsOpen)
            {
                return;
            }

            int index = stack.IndexOf(panel);
            if (index < 0)
            {
                return;
            }

            bool wasTop = index == stack.Count - 1;
            bool hadFocus = focus.IsIn(panel);

            stack.RemoveAt(index);
            var definition = panel.Definition;
            if (singletons.TryGetValue(definition, out var single) && single == panel)
            {
                singletons.Remove(definition);
            }

            panel.BeginClose(result);

            if (!panel.Root.resourcesReleased)
            {
                panel.BlockInput();
                panel.Root.RemoveFromClassList(Panel.VisibleClass);
            }

            focus.Leave(panel, wasTop, hadFocus);

            try
            {
                panel.Controller?.OnClose(panel);
            }
            catch (Exception e)
            {
                Debug.LogException(e, definition);
            }

            panel.NotifyClosed(canceled, cancellationToken);
            if (panel.Announced)
            {
                SafeInvoke(PanelClosed, panel);
            }

            // Remove after the close transition. The scheduler is paused while there is no panel,
            // so release immediately in that case.
            if (definition.CloseDuration <= 0f || panel.Root.panel == null)
            {
                Release(panel);
            }
            else
            {
                closing.Add(panel);
                panel
                    .Root.schedule.Execute(() => Release(panel))
                    .ExecuteLater((long)(definition.CloseDuration * 1000f));
            }

            OpenNextQueued(definition);
        }

        public bool CloseTopPanel()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                var panel = stack[i];
                if (panel.Definition.CloseOnBack)
                {
                    Close(panel);
                    return true;
                }
                if (panel.Definition.Modal)
                {
                    return true; // a modal that ignores Back still consumes it
                }
            }
            return false;
        }

        /// <summary>Closes every open panel, top first. Panels opened by close callbacks stay open.</summary>
        public void CloseAll()
        {
            // First, so closing a singleton doesn't open the next one in line.
            queue.DismissAll();

            var snapshot = stack.ToArray();
            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                Close(snapshot[i]);
            }
        }

        #endregion

        #region Queries

        public bool IsOpen(PanelDefinition definition) => TryGetOpen(definition, out _);

        public bool TryGetOpen(PanelDefinition definition, out Panel panel)
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].Definition == definition)
                {
                    panel = stack[i];
                    return true;
                }
            }
            panel = null;
            return false;
        }

        #endregion

        /// <summary>
        /// Closes everything and cancels pending OpenAsync calls, so code awaiting an answer doesn't
        /// carry on after its scene is gone. Close callbacks still run, but can't open new panels.
        /// </summary>
        public void Dispose()
        {
            if (disposing)
            {
                return;
            }
            disposing = true;

            queue.CancelAll();

            var snapshot = stack.ToArray();
            for (int i = snapshot.Length - 1; i >= 0; i--)
            {
                CloseInternal(snapshot[i], null, canceled: true);
            }

            disposed = true;

            Detach(); // also releases panels that were still animating out
            stack.Clear();
            singletons.Clear();
            PanelOpened = null;
            PanelClosed = null;
        }

        #region Internals

        /// <summary>
        /// Show the panel once it has been laid out. A USS transition only runs if the element already had
        /// resolved styles without the visible class. Scheduled items can't guarantee that, because Unity
        /// runs them before it resolves styles in the same frame.
        /// </summary>
        private void ShowAfterFirstLayout(Panel panel)
        {
            var root = panel.Root;
            root.RegisterCallbackOnce<GeometryChangedEvent>(_ =>
            {
                if (!panel.IsOpen || panel.Root != root)
                {
                    return;
                }

                root.AddToClassList(Panel.VisibleClass);
                panel.State = PanelState.Open;
                focus.Enter(panel);
            });
        }

        private static void BindArgs(Panel panel)
        {
            if (panel.Controller == null && panel.Args != null)
            {
                panel.Root.dataSource = panel.Args;
            }
        }

        private bool IsSingletonBusy(PanelDefinition definition) =>
            definition != null && definition.Singleton && singletons.ContainsKey(definition);

        /// <summary>Open the next waiting request, unless a close callback already reopened the singleton.</summary>
        private void OpenNextQueued(PanelDefinition definition)
        {
            while (
                !disposing
                && !singletons.ContainsKey(definition)
                && queue.TryTake(definition, out var request)
            )
            {
                request.Complete(Open(request.Definition, request.Args));
            }
        }

        private void Insert(Panel panel)
        {
            int layer = (int)panel.Definition.Layer;
            int index = stack.Count;
            while (index > 0 && (int)stack[index - 1].Definition.Layer > layer)
            {
                index--;
            }

            stack.Insert(index, panel);
        }

        private void BringToFront(Panel panel)
        {
            stack.Remove(panel);
            Insert(panel); // keep the logical stack in sync with draw order
            panel.Root.BringToFront(); // within its layer element
            focus.BlurBlocked();

            if (panel.State == PanelState.Open)
            {
                focus.Enter(panel);
            }
        }

        private void Release(Panel panel)
        {
            if (panel.State == PanelState.Closed)
            {
                return;
            }

            closing.Remove(panel);
            panel.Release();
        }

        private void ReleaseClosing()
        {
            foreach (var panel in closing.ToArray())
            {
                Release(panel);
            }
        }

        private VisualElement GetLayerElement(PanelLayer layer)
        {
            if (layers.TryGetValue(layer, out var element))
            {
                return element;
            }

            Debug.LogWarning($"Unknown PanelLayer value {(int)layer}; using {PanelLayer.Window}.");
            return layers[PanelLayer.Window];
        }

        internal static void SafeInvoke(Action<Panel> handler, Panel panel)
        {
            if (handler == null)
            {
                return;
            }

            foreach (var callback in handler.GetInvocationList())
            {
                try
                {
                    ((Action<Panel>)callback)(panel);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        private void ThrowIfDisposed()
        {
            if (disposed)
            {
                throw new ObjectDisposedException(nameof(PanelManagingService));
            }
        }

        #endregion
    }
}
