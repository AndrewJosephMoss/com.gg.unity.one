using UnityEngine;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// A simple title + body message panel. Default text comes from the asset and can be
    /// overridden per open by passing <see cref="MessageArgs"/>.
    /// </summary>
    [CreateAssetMenu(
        fileName = "MessagePanelDefinition",
        menuName = "GG.Unity/UserInterface/Panel Definitions/Message Panel"
    )]
    public class MessagePanelDefinition : PanelDefinition<MessageArgs>
    {
        [SerializeField]
        private string title;

        [SerializeField, TextArea(2, 6)]
        private string message;

        public string DefaultTitle => title;
        public string DefaultMessage => message;

        protected override PanelKind DefaultKind => PanelKind.Dialog;

        protected override PanelController<MessageArgs, object> CreatePanelController() =>
            new MessagePanelController(this);
    }
}
