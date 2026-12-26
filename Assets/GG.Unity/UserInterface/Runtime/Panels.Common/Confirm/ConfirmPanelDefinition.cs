using UnityEngine;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Yes/no dialog. Closes with <c>true</c> (confirm), <c>false</c> (cancel) or no answer
    /// (Back / backdrop), so <c>OpenAsync</c> returns <c>true</c> only for Confirm.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ConfirmPanel",
        menuName = "GG.Unity/UserInterface/Panel Definitions/Confirm Panel"
    )]
    public class ConfirmPanelDefinition : PanelDefinition<ConfirmArgs, bool>
    {
        [Header("Defaults (overridable with ConfirmArgs)")]
        [SerializeField]
        private string title = "Are you sure?";

        [SerializeField, TextArea(2, 6)]
        private string message;

        [SerializeField]
        private string confirmText = "Confirm";

        [SerializeField]
        private string cancelText = "Cancel";

        public string DefaultTitle => title;
        public string DefaultMessage => message;
        public string DefaultConfirmText => confirmText;
        public string DefaultCancelText => cancelText;

        protected override PanelKind DefaultKind => PanelKind.Dialog;

        protected override PanelController<ConfirmArgs, bool> CreatePanelController() =>
            new ConfirmPanelController(this);
    }
}
