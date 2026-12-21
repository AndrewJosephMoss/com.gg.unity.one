using UnityEngine;
using GG.Unity.Serialization;

namespace GG.Unity.IAP
{
    /// <summary>
    /// Owns the IAP service lifetime. Place on a root GameObject in your bootstrap scene,
    /// with the grant handler on the same GameObject so it survives scene loads.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class IAPServiceHost : MonoBehaviour
    {
        private const string MissingReferencesError =
            "[GG.IAP] IAPServiceHost needs a catalog config and a grant handler.";

        [SerializeField]
        private IAPCatalogConfig catalog;

        [SerializeField]
        private InterfaceRef<IIAPServiceFactory> serviceFactory = new InterfaceRef<IIAPServiceFactory>();

        [SerializeField]
        private InterfaceRef<IGrantHandler> grantHandler = new InterfaceRef<IGrantHandler>();

        [SerializeField]
        private IAPSettings settings = new IAPSettings();

        public static IAPServiceHost Instance { get; private set; }

        public IIAPService Service { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            // Unity's null check: unassigned inspector references are not C# null in the editor.
            if (catalog == null || grantHandler == null)
            {
                Debug.LogError(MissingReferencesError, this);
                enabled = false;
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            Service = serviceFactory.Ref.Create(catalog, grantHandler.Ref, settings);
            Service.Initialise();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused)
            {
                Service?.RefreshPurchases();
            }
        }

        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            Instance = null;
            Service?.Dispose();
            Service = null;
        }
    }
}
