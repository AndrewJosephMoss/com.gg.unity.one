using GG.Unity.UserInterface.Panels;
using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.Advertisement.Showcase
{
    public sealed class ConsentPanelController : PanelController<ConsentPanelArgs, bool>
    {
        private readonly ConsentPanelDefinition definition;

        public ConsentPanelController(ConsentPanelDefinition definition) =>
            this.definition = definition;

        // Both buttons look the same in the UXML: declining has to be as easy as accepting.
        protected override void Bind()
        {
            Root.Q<Button>("accept").clicked += () => Close(true);
            Root.Q<Button>("decline").clicked += () => Close(false);

            var current = Root.Q<Label>("current");
            current.style.display = Args.CurrentChoice.HasValue
                ? DisplayStyle.Flex
                : DisplayStyle.None;
            current.text =
                Args.CurrentChoice == true
                    ? "Now: personalised ads are allowed."
                    : "Now: personalised ads are not allowed.";

            var policy = Root.Q<Button>("policy");
            policy.style.display = string.IsNullOrEmpty(definition.PrivacyPolicyUrl)
                ? DisplayStyle.None
                : DisplayStyle.Flex;
            policy.clicked += () => Application.OpenURL(definition.PrivacyPolicyUrl);
        }
    }
}
