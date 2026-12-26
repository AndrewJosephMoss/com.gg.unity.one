using UnityEngine;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>Asks for a line of text. Returns it, or null if the player cancelled or dismissed the panel.</summary>
    [CreateAssetMenu(
        fileName = "PromptPanel",
        menuName = "GG.Unity/UserInterface/Panel Definitions/Prompt Panel"
    )]
    public class PromptPanelDefinition : PanelDefinition<PromptArgs, string>
    {
        [Header("Defaults (overridable with PromptArgs)")]
        [SerializeField]
        private string title;

        [SerializeField, TextArea(2, 6)]
        private string message;

        [SerializeField]
        private string confirmText = "OK";

        [SerializeField]
        private string cancelText = "Cancel";

        public string DefaultTitle => title;
        public string DefaultMessage => message;
        public string DefaultConfirmText => confirmText;
        public string DefaultCancelText => cancelText;

        protected override PanelKind DefaultKind => PanelKind.Dialog;

        protected override PanelController<PromptArgs, string> CreatePanelController() =>
            new PromptPanelController(this);
    }
}
