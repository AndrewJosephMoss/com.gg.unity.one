using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Scene entry point: owns a <see cref="PanelManagingService"/> and keeps it attached to the PanelRenderer's root.
    /// Open panels from code through <see cref="Service"/>. It's ready before other scripts' Awake, because this runs early.
    /// </summary>
    [RequireComponent(typeof(PanelRenderer))]
    [DefaultExecutionOrder(-100)]
    public class PanelManager : MonoBehaviour
    {
        [SerializeField]
        private PanelRenderer panelRenderer;

        [
            SerializeField,
            Tooltip(
                "Optional base styles for panel hosts, the modal backdrop and transitions (e.g. PanelSystem.uss)."
            )
        ]
        private StyleSheet styleSheet;

        private PanelManagingService service;
        private int rendererVersion = -1;

        /// <summary>Opens and closes panels. Null before Awake and after OnDestroy.</summary>
        public IPanelService Service => service;

        private void Awake()
        {
            if (panelRenderer == null)
            {
                TryGetComponent(out panelRenderer);
            }

            service = new PanelManagingService(styleSheet);
        }

        private void OnEnable()
        {
            if (panelRenderer == null)
            {
                Debug.LogError($"{name}: no PanelRenderer found; panels will not be shown.", this);
                return;
            }

            // Fires immediately if the UI is already loaded, and again on every reload.
            panelRenderer.RegisterUIReloadCallback(OnUIReload);
        }

        private void OnDisable()
        {
            if (panelRenderer != null)
            {
                panelRenderer.UnregisterUIReloadCallback(OnUIReload);
            }

            service?.Detach();
        }

        private void OnDestroy()
        {
            service?.Dispose();
            service = null;
        }

        // For buttons and other events set up in the Inspector. In code, use Service.

        public void OpenPanel(PanelDefinition definition)
        {
            if (service == null)
            {
                Debug.LogError($"{name}: panel service is not initialised.", this);
                return;
            }
            service.Open(definition);
        }

        /// <summary>Does what the Back button does. In code, IPanelService.CloseTopPanel also says whether it was handled.</summary>
        public void CloseTopPanel() => service?.CloseTopPanel();

        public void CloseAllPanels() => service?.CloseAll();

        private void OnUIReload(PanelRenderer renderer, VisualElement root, int version)
        {
            if (service == null || root == null)
            {
                return;
            }

            if (version == rendererVersion && service.IsAttached)
            {
                return;
            }

            rendererVersion = version;
            service.Attach(root);
        }

        private void Reset() => TryGetComponent(out panelRenderer);

        private void OnValidate()
        {
            if (panelRenderer == null)
            {
                TryGetComponent(out panelRenderer);
            }
        }
    }
}
