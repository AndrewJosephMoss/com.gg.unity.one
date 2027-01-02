using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
using UnityEngine;

namespace GG.Unity.Advertisement.Ump
{
    /// <summary>
    /// Consent through Google's User Messaging Platform (UMP), on Android and iOS. The messages are
    /// made in AdMob under Privacy &amp; messaging: European regulations, US states, and on iOS the
    /// IDFA explainer. UMP picks the right ones for the player's region, and after the IDFA explainer
    /// it also shows Apple's tracking prompt, so don't request that yourself.
    /// </summary>
    public sealed class UmpConsentFlow : ConsentFlow
    {
        [Header("Testing: Editor and development builds only")]
        [
            SerializeField,
            Tooltip("Pretend to be in this region. On a device, also add its ID below.")
        ]
        private DebugGeography debugGeography = DebugGeography.Disabled;

        [
            SerializeField,
            Tooltip("The device's hashed ID. UMP writes it to the device log on the first launch.")
        ]
        private string[] testDeviceIds = Array.Empty<string>();

        /// <summary>
        /// For testing: forget the player's answer and ask again. Only works in the Editor and in
        /// development builds.
        /// </summary>
        public void ResetForTesting()
        {
            if (Debug.isDebugBuild && !IsBusy)
            {
                ConsentInformation.Reset();
                AskAgain();
            }
        }

        protected override async Task<ConsentState> AskIfRequiredAsync(bool childDirected)
        {
            var request = new ConsentRequestParameters { TagForUnderAgeOfConsent = childDirected };
            if (Debug.isDebugBuild)
            {
                request.ConsentDebugSettings = new ConsentDebugSettings
                {
                    DebugGeography = debugGeography,
                    TestDeviceHashedIds = new List<string>(testDeviceIds),
                };
            }

            // Google wants this on every launch. It also decides whether there is anything to ask.
            if (await Succeeds("update", done => ConsentInformation.Update(request, done)))
            {
                await Succeeds("show the form", ConsentForm.LoadAndShowConsentFormIfRequired);
            }
            return ReadState();
        }

        protected override async Task<ConsentState> ShowPrivacyOptionsAsync()
        {
            await Succeeds("show the privacy options", ConsentForm.ShowPrivacyOptionsForm);
            return ReadState();
        }

        // Also after an error: UMP then goes by the answer from an earlier session, if there is one.
        private static ConsentState ReadState() =>
            new ConsentState(
                ConsentInformation.CanRequestAds(),
                ConsentInformation.PrivacyOptionsRequirementStatus
                    == PrivacyOptionsRequirementStatus.Required,
                UsPrivacy.IsOptedOut(ApplicationPreferences.GetString(UsPrivacy.StorageKey)),
                EuropeanPrivacy.AllowsPersonalised(
                    ApplicationPreferences.GetInt(EuropeanPrivacy.AppliesKey),
                    ApplicationPreferences.GetString(EuropeanPrivacy.PurposesKey),
                    ApplicationPreferences.GetString(EuropeanPrivacy.VendorsKey),
                    ApplicationPreferences.GetString(EuropeanPrivacy.PartnersKey)
                )
            );

        /// <summary>
        /// Waits for one of UMP's callbacks. They can come on another thread; await brings us back to
        /// Unity's.
        /// </summary>
        private static async Task<bool> Succeeds(string action, Action<Action<FormError>> call)
        {
            var done = new TaskCompletionSource<FormError>();
            call(error => done.TrySetResult(error));

            FormError result = await done.Task;
            if (result != null)
            {
                Debug.LogWarning($"[UMP] Couldn't {action}: {result.Message} ({result.ErrorCode})");
            }
            return result == null;
        }
    }
}
