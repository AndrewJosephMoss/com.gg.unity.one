using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>Runtime overrides for a <see cref="MessagePanelDefinition"/>. Null fields fall back to the asset.</summary>
    public sealed class MessageArgs
    {
        public string Title { get; set; }
        public string Message { get; set; }

        public MessageArgs(string message = null, string title = null)
        {
            Message = message;
            Title = title;
        }
    }

    internal sealed class MessagePanelController : PanelController<MessageArgs>
    {
        private readonly MessagePanelDefinition definition;

        public MessagePanelController(MessagePanelDefinition definition) =>
            this.definition = definition;

        protected override void Bind()
        {
            Root.Q<Label>("title").SetTextOrHide(Args?.Title ?? definition.DefaultTitle);
            Root.Q<Label>("body").SetTextOrHide(Args?.Message ?? definition.DefaultMessage);
        }
    }
}
