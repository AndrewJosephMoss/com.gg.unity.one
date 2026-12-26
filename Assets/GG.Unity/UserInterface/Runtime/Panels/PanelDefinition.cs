using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Data describing a panel. Shared by every instance, so it must not hold runtime state;
    /// put per-instance behaviour in an <see cref="IPanelController"/> via <see cref="CreateController"/>.
    /// </summary>
    [CreateAssetMenu(
        fileName = "PanelDefinition",
        menuName = "GG.Unity/UserInterface/Panel Definitions/Panel Definition"
    )]
    public class PanelDefinition : ScriptableObject
    {
        [SerializeField]
        private VisualTreeAsset tree;

        [
            SerializeField,
            Tooltip(
                "What the panel is for. Sets its layer and how it handles input. Choose Custom to change those settings one by one, starting from the current type's."
            )
        ]
        private PanelKind kind = PanelKind.Custom; // new assets get DefaultKind from Reset

        // Only used when kind is Custom.

        [Header("Custom Behaviour")]
        [SerializeField, Tooltip("Draw/input bucket. Higher layers always sit above lower ones.")]
        private PanelLayer layer = PanelLayer.Window;

        [
            SerializeField,
            Tooltip(
                "Allow only one open instance. Open() brings the existing one to front; OpenAsync() waits its turn, so every caller gets its own answer."
            )
        ]
        private bool singleton = true;

        [SerializeField, Tooltip("Blocks pointer input and focus to everything beneath.")]
        private bool modal = true;

        [SerializeField, Tooltip("Close when the player presses Back/Escape.")]
        private bool closeOnBack = true;

        [SerializeField, Tooltip("Move keyboard/gamepad focus into this panel when it opens.")]
        private bool focusOnOpen = true;

        [Header("Closing")]
        [
            SerializeField,
            Tooltip(
                "Close when the modal backdrop (the host element itself) is clicked. Modal panels only."
            )
        ]
        private bool closeOnBackdropClick;

        [
            SerializeField,
            Min(0f),
            Tooltip(
                "Seconds to keep the panel in the hierarchy after closing so USS transitions can play. Match your stylesheet's transition-duration; 0 removes it immediately."
            )
        ]
        private float closeDuration = 0.15f;

        public VisualTreeAsset Tree => tree;
        public PanelKind Kind => kind;
        public bool CloseOnBackdropClick => closeOnBackdropClick;
        public float CloseDuration => closeDuration;

        public PanelLayer Layer =>
            kind switch
            {
                PanelKind.Screen => PanelLayer.Window,
                PanelKind.Dialog => PanelLayer.Popup,
                PanelKind.Toast or PanelKind.Loading => PanelLayer.Overlay,
                PanelKind.Hud => PanelLayer.Hud,
                _ => layer,
            };

        public bool Singleton => kind != PanelKind.Custom || singleton;
        public bool Modal => kind == PanelKind.Loading || (Interactive ?? modal);
        public bool CloseOnBack => Interactive ?? closeOnBack;
        public bool FocusOnOpen => Interactive ?? focusOnOpen;

        /// <summary>Whether the player acts on this kind of panel: it takes focus and closes on Back.</summary>
        private bool? Interactive =>
            kind switch
            {
                PanelKind.Screen or PanelKind.Dialog => true,
                PanelKind.Toast or PanelKind.Hud or PanelKind.Loading => false,
                _ => null,
            };

        /// <summary>The kind that new assets of this type start with.</summary>
        protected virtual PanelKind DefaultKind => PanelKind.Screen;

        // Without a controller, the args passed to Open become the data source of the panel's elements
        public virtual IPanelController CreateController() => null;

        // Unity calls this in Edit Mode only: for new assets, and from the Inspector's Reset command.
        protected virtual void Reset() => kind = DefaultKind;

        protected virtual void OnValidate()
        {
            if (tree == null)
            {
                Debug.LogWarning(
                    $"PanelDefinition '{name}' has no VisualTreeAsset assigned.",
                    this
                );
            }

            if (closeOnBackdropClick && !Modal)
            {
                Debug.LogWarning(
                    $"PanelDefinition '{name}': closeOnBackdropClick only works on modal panels.",
                    this
                );
            }

            if (Layer == PanelLayer.Hud && (Modal || CloseOnBack))
            {
                Debug.LogWarning(
                    $"PanelDefinition '{name}': this HUD panel is modal or closes on Back, so it blocks other UI or disappears when the player presses Back. Set its kind to Hud unless that's intended.",
                    this
                );
            }
        }
    }
}
