using UnityEngine;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Blocks all input while something is loading. Open it with <see cref="LoadingExtensions.ShowLoading"/>.
    /// </summary>
    [CreateAssetMenu(
        fileName = "LoadingPanel",
        menuName = "GG.Unity/UserInterface/Panel Definitions/Loading Panel"
    )]
    public class LoadingPanelDefinition : PanelDefinition<LoadingState>
    {
        [Header("Defaults (overridable with ShowLoading)")]
        [SerializeField]
        private string message = "Loading…";

        public string DefaultMessage => message;

        protected override PanelKind DefaultKind => PanelKind.Loading;

        protected override PanelController<LoadingState, object> CreatePanelController() =>
            new LoadingPanelController(this);
    }
}
