using UnityEngine;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// A short notice that closes by itself. Open it with <see cref="ToastExtensions.ShowToast"/>, which shows
    /// several one after another.
    /// </summary>
    [CreateAssetMenu(
        fileName = "ToastPanel",
        menuName = "GG.Unity/UserInterface/Panel Definitions/Toast Panel"
    )]
    public class ToastPanelDefinition : PanelDefinition<ToastArgs>
    {
        [Header("Defaults (overridable with ToastArgs)")]
        [SerializeField, Min(0.5f), Tooltip("Seconds before the toast closes.")]
        private float duration = 2.5f;

        public float DefaultDuration => duration;

        protected override PanelKind DefaultKind => PanelKind.Toast;

        protected override PanelController<ToastArgs, object> CreatePanelController() =>
            new ToastPanelController(this);
    }
}
