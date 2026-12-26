using System;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    public sealed class ToastArgs
    {
        public string Message { get; set; }

        /// <summary>Seconds before the toast closes. Null uses the definition's.</summary>
        public float? Duration { get; set; }

        public ToastArgs(string message = null, float? duration = null)
        {
            Message = message;
            Duration = duration;
        }
    }

    internal sealed class ToastPanelController : PanelController<ToastArgs>
    {
        private readonly ToastPanelDefinition definition;

        public ToastPanelController(ToastPanelDefinition definition) =>
            this.definition = definition;

        protected override void Bind()
        {
            Root.Require<Label>("message", definition).text = Args?.Message ?? string.Empty;
            Root.Q("toast")?.RegisterCallback<ClickEvent>(_ => Dismiss()); // tap to skip

            float seconds = Args?.Duration ?? definition.DefaultDuration;
            Root.schedule.Execute(Dismiss).ExecuteLater((long)(seconds * 1000f));
        }
    }

    public static class ToastExtensions
    {
        /// <summary>
        /// Show a notice without waiting for it. If one is already showing, this one follows when it closes.
        /// </summary>
        public static async void ShowToast(
            this IPanelService service,
            ToastPanelDefinition definition,
            string message,
            float? duration = null
        )
        {
            try
            {
                await service.OpenAsync(definition, new ToastArgs(message, duration));
            }
            catch (OperationCanceledException)
            {
                // The scene unloaded before the toast was done. Nobody is waiting for it.
            }
        }
    }
}
