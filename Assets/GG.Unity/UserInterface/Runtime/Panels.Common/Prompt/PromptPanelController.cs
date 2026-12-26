using System;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>Runtime settings for a <see cref="PromptPanelDefinition"/>. Null texts fall back to the asset.</summary>
    public sealed class PromptArgs
    {
        public string Title { get; set; }
        public string Message { get; set; }
        public string ConfirmText { get; set; }
        public string CancelText { get; set; }

        /// <summary>The text to start with.</summary>
        public string Value { get; set; }

        /// <summary>Shown while the field is empty.</summary>
        public string Placeholder { get; set; }

        /// <summary>The most characters allowed, or 0 for no limit.</summary>
        public int MaxLength { get; set; }

        /// <summary>Let the player confirm without typing anything.</summary>
        public bool AllowEmpty { get; set; }

        /// <summary>Checks the text on confirm. Return a message to show, or null to accept it.</summary>
        public Func<string, string> Validate { get; set; }
    }

    internal sealed class PromptPanelController : PanelController<PromptArgs, string>
    {
        private readonly PromptPanelDefinition definition;
        private string value; // kept here so that a UI reload doesn't lose what was typed

        public PromptPanelController(PromptPanelDefinition definition) =>
            this.definition = definition;

        protected override void Bind()
        {
            Root.Q<Label>("title").SetTextOrHide(Args?.Title ?? definition.DefaultTitle);
            Root.Q<Label>("body").SetTextOrHide(Args?.Message ?? definition.DefaultMessage);
            ShowError(null);

            var input = Root.Require<TextField>("input", definition);
            var confirm = Root.Require<Button>("confirm", definition);

            value ??= Args?.Value ?? string.Empty;
            input.textEdition.placeholder = Args?.Placeholder ?? string.Empty;
            if (Args?.MaxLength > 0)
            {
                input.maxLength = Args.MaxLength;
            }
            input.SetValueWithoutNotify(value);
            input.RegisterValueChangedCallback(change =>
            {
                value = change.newValue;
                confirm.SetEnabled(CanConfirm());
                ShowError(null);
            });

            confirm.text = Args?.ConfirmText ?? definition.DefaultConfirmText;
            confirm.SetEnabled(CanConfirm());
            confirm.clicked += Confirm;

            var cancel = Root.Q<Button>("cancel");
            if (cancel != null)
            {
                cancel.text = Args?.CancelText ?? definition.DefaultCancelText;
                cancel.clicked += Dismiss;
            }
        }

        private bool CanConfirm() => Args?.AllowEmpty == true || !string.IsNullOrWhiteSpace(value);

        private void Confirm()
        {
            string error = Args?.Validate?.Invoke(value);
            if (string.IsNullOrEmpty(error))
            {
                Close(value);
            }
            else
            {
                ShowError(error);
            }
        }

        private void ShowError(string error) => Root.Q<Label>("error").SetTextOrHide(error);
    }
}
