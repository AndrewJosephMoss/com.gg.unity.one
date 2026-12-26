#if GG_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Routes a Back/Cancel input action to <see cref="IPanelService.CloseTopPanel"/>.
    /// Only compiled when the Input System package is installed (GG_INPUT_SYSTEM is set by this
    /// assembly's version defines) and enabled in Player Settings.
    /// </summary>
    public class PanelBackInput : MonoBehaviour
    {
        [SerializeField]
        private PanelManager manager;

        [
            SerializeField,
            Tooltip(
                "Optional, typically UI/Cancel. Leave empty for the default: Escape, which is also Android's Back button, or gamepad B/East."
            )
        ]
        private InputActionReference backAction;

        [
            SerializeField,
            Tooltip(
                "Invoked when Back was pressed but no panel consumed it, e.g. to open a pause menu."
            )
        ]
        private UnityEvent unhandledBack;

        private InputAction action;
        private InputAction defaultAction;
        private bool enabledByThis;

        private void Awake()
        {
            if (manager == null)
            {
                manager = GetComponentInParent<PanelManager>(true);
            }
        }

        private void OnEnable()
        {
            action = backAction != null ? backAction.action : GetDefaultAction();
            if (action == null)
            {
                Debug.LogError($"{name}: the assigned back action no longer exists.", this);
                return;
            }

            action.performed += OnBack;
            if (!action.enabled)
            {
                action.Enable();
                enabledByThis = true;
            }
        }

        private void OnDisable()
        {
            if (action == null)
            {
                return;
            }

            action.performed -= OnBack;
            if (enabledByThis)
            {
                action.Disable();
                enabledByThis = false;
            }
            action = null;
        }

        private void OnDestroy() => defaultAction?.Dispose();

        private InputAction GetDefaultAction()
        {
            if (defaultAction == null)
            {
                defaultAction = new InputAction("Back", InputActionType.Button);
                defaultAction.AddBinding("<Keyboard>/escape");
                defaultAction.AddBinding("<Gamepad>/buttonEast");
            }
            return defaultAction;
        }

        private void OnBack(InputAction.CallbackContext context)
        {
            var service = manager != null ? manager.Service : null;
            if (service == null || !service.CloseTopPanel())
            {
                unhandledBack?.Invoke();
            }
        }
    }
}
#endif
