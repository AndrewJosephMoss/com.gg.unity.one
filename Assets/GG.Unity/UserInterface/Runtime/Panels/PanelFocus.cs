using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Keyboard and gamepad focus: moves it into panels as they open, back when they close, and keeps it
    /// from reaching anything beneath the top modal.
    /// </summary>
    internal sealed class PanelFocus
    {
        private readonly IReadOnlyList<Panel> stack; // the service's live stack, bottom → top
        private VisualElement root;

        public PanelFocus(IReadOnlyList<Panel> stack) => this.stack = stack;

        public VisualElement Current =>
            root?.panel?.focusController?.focusedElement as VisualElement;

        public void Attach(VisualElement newRoot)
        {
            Detach();
            root = newRoot;
            root.RegisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
        }

        public void Detach()
        {
            root?.UnregisterCallback<FocusInEvent>(OnFocusIn, TrickleDown.TrickleDown);
            root = null;
        }

        public bool IsIn(Panel panel) => IsInside(panel.Root, Current);

        /// <summary>Move focus into a panel, if it wants focus and no modal is above it.</summary>
        public void Enter(Panel panel)
        {
            if (panel.Definition.FocusOnOpen && IsAllowed(panel.Root))
            {
                FocusFirst(panel.Root);
            }
        }

        /// <summary>
        /// Take focus away from UI beneath the top modal. The modal may have nothing to focus instead,
        /// and a button that keeps focus can still be pressed with Enter or a gamepad.
        /// </summary>
        public void BlurBlocked()
        {
            var focused = Current;
            if (focused != null && !IsAllowed(focused))
            {
                focused.Blur();
            }
        }

        /// <summary>Give focus back after a panel left the stack.</summary>
        /// <param name="hadFocus">Whether focus was inside the panel just before it closed.</param>
        public void Leave(Panel closed, bool wasTop, bool hadFocus)
        {
            // Also restore focus that this panel took away without holding it itself, e.g. a modal
            // loading screen. A toast never touched focus, so closing one must not move it.
            var definition = closed.Definition;
            bool tookFocus =
                (definition.Modal || definition.FocusOnOpen) && closed.PreviousFocus != null;
            if (!hadFocus && !(tookFocus && Current == null))
            {
                return;
            }

            if (wasTop && closed.PreviousFocus is VisualElement previous && CanFocus(previous))
            {
                previous.Focus();
                return;
            }

            if (FocusTopmost())
            {
                return;
            }

            // Nothing to move to: don't leave focus stranded inside a closing panel.
            if (IsIn(closed))
            {
                Current.Blur();
            }
        }

        /// <summary>Focus the topmost panel that can take focus, never going below the top modal.</summary>
        public bool FocusTopmost()
        {
            int floor = Math.Max(0, TopModalIndex());
            for (int i = stack.Count - 1; i >= floor; i--)
            {
                if (stack[i].Definition.FocusOnOpen && FocusFirst(stack[i].Root))
                {
                    return true;
                }
            }
            return false;
        }

        private void OnFocusIn(FocusInEvent evt)
        {
            if (evt.target is not VisualElement target || IsAllowed(target))
            {
                return;
            }

            // Focus trap: keyboard/gamepad navigation tried to leave the modal.
            // Don't change focus inside the focus event itself; correct it on the next tick.
            root?.schedule.Execute(() =>
            {
                var focused = Current;
                if (focused == null || IsAllowed(focused))
                {
                    return;
                }

                // The player is navigating, so let them into the modal even if it has FocusOnOpen off.
                int modal = TopModalIndex();
                if (!FocusTopmost() && !(modal >= 0 && FocusFirst(stack[modal].Root)))
                {
                    focused.Blur();
                }
            });
        }

        private int TopModalIndex()
        {
            for (int i = stack.Count - 1; i >= 0; i--)
            {
                if (stack[i].Definition.Modal)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Focus is allowed in the topmost modal and anything stacked above it (or anywhere if no modal).</summary>
        private bool IsAllowed(VisualElement target)
        {
            int modal = TopModalIndex();
            if (modal < 0)
            {
                return true;
            }

            for (int i = modal; i < stack.Count; i++)
            {
                if (IsInside(stack[i].Root, target))
                {
                    return true;
                }
            }
            return false;
        }

        private bool CanFocus(VisualElement element) =>
            element.panel != null && element.canGrabFocus && IsAllowed(element);

        private static bool FocusFirst(VisualElement host)
        {
            var initial = host.Q(className: Panel.InitialFocusClass);
            if (initial != null && initial.focusable && initial.canGrabFocus)
            {
                initial.Focus();
                return true;
            }

            var first = host.Query<VisualElement>()
                .Where(e => e.focusable && e.canGrabFocus && e.tabIndex >= 0)
                .First();

            if (first == null)
            {
                return false;
            }

            first.Focus();
            return true;
        }

        private static bool IsInside(VisualElement host, VisualElement element) =>
            element != null && (element == host || host.Contains(element));
    }
}
