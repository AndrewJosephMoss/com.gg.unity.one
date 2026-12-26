using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>Runtime overrides for a <see cref="ConfirmPanelDefinition"/>. Null fields fall back to the asset.</summary>
    public sealed class ConfirmArgs
    {
        public string Title { get; set; }
        public string Message { get; set; }
        public string ConfirmText { get; set; }
        public string CancelText { get; set; }
    }

    internal sealed class ConfirmPanelController : PanelController<ConfirmArgs, bool>
    {
        private readonly ConfirmPanelDefinition definition;

        public ConfirmPanelController(ConfirmPanelDefinition definition) =>
            this.definition = definition;

        protected override void Bind()
        {
            Root.Q<Label>("title").SetTextOrHide(Args?.Title ?? definition.DefaultTitle);
            Root.Q<Label>("body").SetTextOrHide(Args?.Message ?? definition.DefaultMessage);

            var confirm = Root.Require<Button>("confirm", definition);
            confirm.text = Args?.ConfirmText ?? definition.DefaultConfirmText;
            confirm.clicked += () => Close(true);

            var cancel = Root.Q<Button>("cancel");
            if (cancel == null)
            {
                Debug.LogWarning(
                    $"'{definition.name}': the UXML has no Button named 'cancel'.",
                    definition
                );
                return;
            }
            cancel.text = Args?.CancelText ?? definition.DefaultCancelText;
            cancel.clicked += () => Close(false);
        }
    }
}
