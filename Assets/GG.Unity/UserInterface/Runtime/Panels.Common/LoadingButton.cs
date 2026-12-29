using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// A button for something that takes a while. While it's loading it shows a <see cref="Spinner"/>
    /// instead of its text, keeps its size and ignores presses.
    /// </summary>
    /// <remarks>
    /// It isn't disabled while loading: that would dim it, and take focus away from a player using a
    /// keyboard or gamepad.
    /// </remarks>
    [UxmlElement]
    public partial class LoadingButton : Button
    {
        /// <summary>On the button while it's loading, for your own USS.</summary>
        public const string LoadingUssClass = "loading-button--loading";

        private readonly VisualElement overlay;
        private bool isLoading;

        public LoadingButton()
        {
            // Covers the button, so the spinner stays in the middle and doesn't affect its size.
            overlay = new VisualElement { pickingMode = PickingMode.Ignore };
            overlay.style.position = Position.Absolute;
            overlay.style.left = 0;
            overlay.style.top = 0;
            overlay.style.right = 0;
            overlay.style.bottom = 0;
            overlay.style.alignItems = Align.Center;
            overlay.style.justifyContent = Justify.Center;

            var spinner = new Spinner();
            spinner.AddToClassList(Spinner.SmallUssClass);
            overlay.Add(spinner);

            // First on the way down, so nothing else on this button hears about the press.
            RegisterCallback<PointerDownEvent>(IgnoreWhileLoading, TrickleDown.TrickleDown);
            RegisterCallback<ClickEvent>(IgnoreWhileLoading, TrickleDown.TrickleDown);
            RegisterCallback<NavigationSubmitEvent>(IgnoreWhileLoading, TrickleDown.TrickleDown);
        }

        /// <summary>Set this yourself, or let <see cref="OnClickAsync"/> do it.</summary>
        [UxmlAttribute]
        public bool IsLoading
        {
            get => isLoading;
            set
            {
                if (isLoading == value)
                {
                    return;
                }
                isLoading = value;

                if (resourcesReleased)
                {
                    return; // the UI reloaded meanwhile, and this button was replaced
                }

                EnableInClassList(LoadingUssClass, value);
                if (value)
                {
                    style.color = Color.clear; // hides the text, but it still sets the size
                    Add(overlay);
                }
                else
                {
                    style.color = StyleKeyword.Null;
                    overlay.RemoveFromHierarchy(); // also stops the spinner's timer
                }
            }
        }

        /// <summary>
        /// Run something on every press, and show that it's loading until it's done. Presses in the
        /// meantime are ignored. If it's cancelled the button just stops loading; other errors are logged.
        /// </summary>
        /// <remarks>
        /// Call this from Bind, like <c>clicked +=</c>. After a UI reload the new button doesn't know about
        /// work that is still running. If that matters, set <see cref="IsLoading"/> in Bind.
        /// </remarks>
        public void OnClickAsync(Func<Task> action)
        {
            if (action == null)
            {
                throw new ArgumentNullException(nameof(action));
            }
            clicked += () => Run(action);
        }

        private async void Run(Func<Task> action)
        {
            if (IsLoading)
            {
                return;
            }

            IsLoading = true;
            try
            {
                await action();
            }
            catch (OperationCanceledException)
            {
                // E.g. the scene unloaded. There is nothing left to do.
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void IgnoreWhileLoading(EventBase evt)
        {
            if (IsLoading)
            {
                evt.StopImmediatePropagation();
            }
        }
    }
}
