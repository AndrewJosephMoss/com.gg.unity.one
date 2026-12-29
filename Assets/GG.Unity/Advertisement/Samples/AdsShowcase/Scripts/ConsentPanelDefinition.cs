using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.Advertisement.Showcase
{
    public sealed class ConsentPanelArgs
    {
        /// <summary>What the player chose earlier, or null the first time.</summary>
        public bool? CurrentChoice { get; }

        public ConsentPanelArgs(bool? currentChoice) => CurrentChoice = currentChoice;
    }

    /// <summary>
    /// Closes with true (personalised ads are fine), false (declined), or no answer if the player
    /// closes it with Back.
    /// </summary>
    [CreateAssetMenu(menuName = "GG.Unity/Advertisement/Samples/Consent Panel")]
    public sealed class ConsentPanelDefinition : PanelDefinition<ConsentPanelArgs, bool>
    {
        [SerializeField, Tooltip("Opened in the browser. Leave empty to hide the link.")]
        private string privacyPolicyUrl;

        public string PrivacyPolicyUrl => privacyPolicyUrl;

        protected override PanelKind DefaultKind => PanelKind.Dialog;

        protected override PanelController<ConsentPanelArgs, bool> CreatePanelController() =>
            new ConsentPanelController(this);
    }
}
