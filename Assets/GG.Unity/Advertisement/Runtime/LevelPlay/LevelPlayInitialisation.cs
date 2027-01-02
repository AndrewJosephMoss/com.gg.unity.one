using System;
using GG.Unity.Serialization;
using Unity.Services.LevelPlay;
using UnityEngine;
using UnityEngine.Events;
using LP = Unity.Services.LevelPlay;

namespace GG.Unity.Advertisement.LevelPlay
{
    public class LevelPlayInitialisation : AdvertisementInitialisation
    {
        public UnityEvent<LevelPlayConfiguration> LevelPlayInitialisationComplete;

        public InterfaceRef<ILevelPlayAppIdProvider> appIdProvider;

        [SerializeField]
        private bool isTest = false;

        // Editor and development builds only, so a forgotten tick can't reach players.
        private bool IsTestMode => isTest && Debug.isDebugBuild;

        protected override void ApplyPrivacy(AdPrivacy privacy)
        {
            Debug.Log($"LevelPlay applying {privacy}");

            // One yes or no for all networks. Always sent, so that non-personalised is the default
            // and an earlier answer can't linger. LevelPlay also reads the choices per partner from
            // Google UMP; those can't contradict this, because it's only true if nothing was refused.
            // https://docs.unity.com/en-us/grow/levelplay/sdk/unity/regulation-advanced-settings
            LevelPlayPrivacySettings.SetGDPRConsent(privacy.IsPersonalised);

            // US privacy laws: true = the player opted OUT of the sale/sharing of their data.
            // LevelPlay doesn't get this one from UMP.
            LevelPlayPrivacySettings.SetCCPA(privacy.SaleOptOut);

            // COPPA: true = treat the player as a child. Must be set before Init().
            LevelPlayPrivacySettings.SetCOPPA(privacy.IsChildDirected);

            // Google Play Families: also keep the Android advertising ID away from the SDK.
            // The app itself must remove the AD_ID permission from its manifest and add the
            // play-services-appset dependency; see LevelPlay's regulation settings page.
            if (privacy.IsChildDirected)
            {
                LP.LevelPlay.SetMetaData("is_deviceid_optout", "true");
            }
        }

        protected override void InitialiseProvider()
        {
            LP.LevelPlay.OnInitSuccess += OnInitialisationComplete;
            LP.LevelPlay.OnInitFailed += OnInitialisationFailed;

            if (IsTestMode)
            {
                LP.LevelPlay.SetMetaData("is_test_suite", "enable");
            }
        }

        protected override void Initialise()
        {
            string appId = appIdProvider?.Ref?.AppId;
            if (string.IsNullOrWhiteSpace(appId))
            {
                Debug.LogError(
                    $"{name}:{GetType().Name}: no LevelPlay app key for this platform, so ads are off. Assign a LevelPlayIdsProvider and fill it in.",
                    this
                );
                NotifyInitialisationFailed(retry: false);
                return;
            }

            Debug.Log($"LevelPlay Initialising with appId: {appId}");

            LP.LevelPlay.Init(appId);

            if (IsTestMode)
            {
                LP.LevelPlay.ValidateIntegration();
            }
        }

        private void OnInitialisationComplete(LevelPlayConfiguration configuration)
        {
            if (IsInitialised)
            {
                return;
            }

            Debug.Log($"LevelPlay initialisation complete: {configuration}");
            try
            {
                LevelPlayInitialisationComplete?.Invoke(configuration);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this); // must not stop ads from starting
            }
            NotifyInitialisationSucceeded();

            if (IsTestMode)
            {
                Debug.Log("LevelPlay Launching test suite");
                LP.LevelPlay.LaunchTestSuite();
            }
        }

        private void OnInitialisationFailed(LevelPlayInitError error)
        {
            Debug.LogWarning($"LevelPlay initialisation failed: {error}");
            NotifyInitialisationFailed(retry: ShouldRetry(error.ErrorCode));
        }

        // https://docs.unity.com/en-us/grow/levelplay/sdk/unity/troubleshooting/troubleshooting-initialization-errors
        private static bool ShouldRetry(int errorCode)
        {
            switch (errorCode)
            {
                // LevelPlay keeps retrying these itself and reports success when it gets through.
                case 520: // no internet connection
                case 2070: // HTTP request failed
                case 2080: // invalid response
                case 2090: // response decryption failed
                case 2100: // no response key
                    return false;

                // Another attempt with the same app key fails the same way.
                case 2010: // app key not valid
                case 2110: // bad request
                    return false;

                default:
                    return true;
            }
        }

        protected override void DisposeProvider()
        {
            LP.LevelPlay.OnInitSuccess -= OnInitialisationComplete;
            LP.LevelPlay.OnInitFailed -= OnInitialisationFailed;
        }

        #region Validation
        private void OnValidate()
        {
            if (appIdProvider?.Ref == null)
            {
                Debug.LogError(
                    $"{GetType().Name}: appIdProvider is not set or does not implement ILevelPlayAppIdProvider.",
                    this
                );
            }
        }
        #endregion
    }
}
