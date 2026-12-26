using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    public enum PanelState
    {
        Opening,
        Open,
        Closing,
        Closed,
    }

    /// <summary>One open instance of a <see cref="PanelDefinition"/>.</summary>
    public sealed class Panel
    {
        public const string HostClass = "panel-host";
        public const string ModalClass = "panel-host--modal";
        public const string VisibleClass = "panel-host--visible";
        public const string CloseButtonClass = "panel-close";
        public const string InitialFocusClass = "panel-initial-focus";

        private readonly PanelManagingService owner;
        private readonly List<Button> closeButtons = new();
        private readonly TaskCompletionSource<object> completion = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );

        public PanelDefinition Definition { get; }

        //The service that owns this panel, so controllers can open child panels (dialogs, toasts)
        public IPanelService Service => owner;

        //The host element. Replaced if the UI reloads while the panel is open, so don't cache it
        public VisualElement Root { get; private set; }

        //Runtime arguments passed to Open. Set as element dataSource if no controller
        public object Args { get; }

        public IPanelController Controller { get; internal set; }
        public PanelState State { get; internal set; } = PanelState.Opening;

        //The value passed to <see cref="Close"/>. Null when closed by Back, a close button or the backdrop
        public object Result { get; private set; }

        public bool IsOpen => State == PanelState.Opening || State == PanelState.Open;

        //Completes with <see cref="Result"/> when the panel closes. Cancelled instead if the service is
        //disposed, the OpenAsync token is cancelled, or the panel can't be restored after a UI reload
        public Task<object> Completion => completion.Task;

        public event Action<Panel> Closed;

        internal Focusable PreviousFocus { get; set; }

        //True once PanelOpened was raised, so PanelClosed is only raised for panels that were announced
        internal bool Announced { get; set; }

        internal Panel(PanelDefinition definition, PanelManagingService owner, object args)
        {
            Definition = definition;
            Args = args;
            this.owner = owner;
            BuildRoot();
        }

        /// <summary>
        /// Create the host element from the definition. Called again after a UI reload, when the
        /// previous elements have been released by Unity and can't be reused.
        /// </summary>
        internal void BuildRoot()
        {
            closeButtons.Clear();

            Root = Definition.Tree.Instantiate();
            Root.name = $"{Definition.name}-host";
            Root.AddToClassList(HostClass);

            // Modality and layering rely on the host filling its layer, so this can't be left to USS.
            Stretch(Root);

            if (Definition.Modal)
            {
                Root.AddToClassList(ModalClass);
                Root.pickingMode = PickingMode.Position; // swallows clicks on empty areas

                if (Definition.CloseOnBackdropClick)
                {
                    Root.RegisterCallback<PointerDownEvent>(OnBackdropPointerDown);
                }
            }
            else
            {
                Root.pickingMode = PickingMode.Ignore; // children still receive input
            }

            Root.Query<Button>(className: CloseButtonClass)
                .ForEach(button =>
                {
                    button.clicked += OnCloseClicked;
                    closeButtons.Add(button);
                });
        }

        public void Close(object result = null) => owner.Close(this, result);

        internal void BeginClose(object result)
        {
            Result = result;
            State = PanelState.Closing;
        }

        internal void NotifyClosed(bool canceled, CancellationToken cancellationToken)
        {
            var handler = Closed;
            Closed = null;
            PanelManagingService.SafeInvoke(handler, this);

            if (canceled)
            {
                completion.TrySetCanceled(cancellationToken);
            }
            else
            {
                completion.TrySetResult(Result);
            }
        }

        /// <summary>
        /// Stop a closing panel reacting to input while it animates out. SetEnabled(false) would do
        /// this too, but it also applies the theme's disabled styling, which shows as a grey flash.
        /// Clicks are swallowed, not ignored, so a double click can't reach the UI underneath.
        /// </summary>
        internal void BlockInput()
        {
            Root.pickingMode = PickingMode.Ignore; // the backdrop itself lets input through
            Root.Query<VisualElement>()
                .ForEach(element =>
                {
                    element.focusable = false;
                });

            Root.RegisterCallback<PointerDownEvent>(Swallow, TrickleDown.TrickleDown);
            Root.RegisterCallback<PointerUpEvent>(Swallow, TrickleDown.TrickleDown);
            Root.RegisterCallback<MouseDownEvent>(Swallow, TrickleDown.TrickleDown);
            Root.RegisterCallback<MouseUpEvent>(Swallow, TrickleDown.TrickleDown);
            Root.RegisterCallback<ClickEvent>(Swallow, TrickleDown.TrickleDown);
        }

        internal void Release()
        {
            // After a UI reload the elements are already gone, along with their callbacks.
            if (!Root.resourcesReleased)
            {
                foreach (var button in closeButtons)
                {
                    button.clicked -= OnCloseClicked;
                }

                Root.UnregisterCallback<PointerDownEvent>(OnBackdropPointerDown);
                Root.RemoveFromHierarchy();
            }

            closeButtons.Clear();
            State = PanelState.Closed;
        }

        private void OnCloseClicked() => Close();

        private void OnBackdropPointerDown(PointerDownEvent evt)
        {
            // Only clicks that land on the host itself, not on the panel's content.
            if (evt.target != Root || !IsOpen)
            {
                return;
            }

            evt.StopPropagation();
            Root.focusController?.IgnoreEvent(evt); // keep the focus that Close() restores
            Close();
        }

        private static void Swallow(EventBase evt)
        {
            // Without this, clicking a closing panel would also clear the current focus.
            (evt.currentTarget as VisualElement)?.focusController?.IgnoreEvent(evt);
            evt.StopImmediatePropagation();
        }

        internal static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = 0;
            element.style.top = 0;
            element.style.right = 0;
            element.style.bottom = 0;
        }
    }
}
