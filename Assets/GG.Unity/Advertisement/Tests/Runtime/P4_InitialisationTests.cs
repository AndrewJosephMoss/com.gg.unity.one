// Claude written tests
// Priority 4 of 7: starting the SDK and the ad formats. A failure here means no ads, and no
// revenue, for the whole session.
// Tests are listed most important first.

using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    public class P4_InitialisationTests : AdsTestBase
    {
        /// <summary>
        /// Tests the startup order: ad formats wait for the SDK to report success, and start only
        /// once even if success is reported twice.
        /// </summary>
        [Test, Order(1)]
        public void AdFormats_StartOnceAndOnlyAfterTheSdkIsReady()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Manager.SetConsent(AdConsent.Restrictive());
            Assert.That(rig.Rewards.LoadCalls, Is.Zero, "requested before the SDK was ready");
            Assert.That(rig.Interstitials.LoadCalls, Is.Zero, "requested before the SDK was ready");

            rig.Sdk.Succeed();
            rig.Sdk.Succeed();

            Assert.That(rig.Sdk.IsInitialised, Is.True);
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that an error in the game's own InitialisationComplete listener doesn't stop ads
        /// from starting. AdsManager used to miss the event, which cost the whole session its ads.
        /// </summary>
        [Test, Order(2)]
        public void BrokenInitListener_DoesNotStopAdsFromStarting()
        {
            AdsRig rig = CreateRig();
            rig.Sdk.InitialisationComplete.AddListener(
                _ => throw new InvalidOperationException("bad listener")
            );
            rig.Activate();
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: bad listener");

            rig.Manager.SetConsent(AdConsent.Restrictive());
            rig.Sdk.Succeed();

            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a failed init is retried, that consent is applied again before the retry,
        /// and that the SDK's events are subscribed to only once.
        /// </summary>
        [UnityTest, Order(3)]
        public IEnumerator FailedInit_IsRetriedWithConsentAppliedFirst()
        {
            AdsRig rig = CreateRig().Activate();
            rig.Manager.SetConsent(AdConsent.Restrictive());

            rig.Sdk.Fail(retry: true);
            yield return WaitFor(() => rig.Sdk.InitCalls == 2, "the init retry");

            Assert.That(
                rig.Sdk.Calls,
                Is.EqualTo(new[] { "consent", "subscribe", "init", "consent", "init" })
            );
        }

        /// <summary>
        /// Tests that an exception thrown by the SDK's init call is logged and retried instead of
        /// leaving initialisation stuck.
        /// </summary>
        [UnityTest, Order(4)]
        public IEnumerator InitThatThrows_IsLoggedAndRetried()
        {
            AdsRig rig = CreateRig().Activate();
            rig.Sdk.ThrowOnInitialise = new InvalidOperationException("sdk broke");
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: sdk broke");

            rig.Manager.SetConsent(AdConsent.Restrictive());
            rig.Sdk.ThrowOnInitialise = null;
            yield return WaitFor(() => rig.Sdk.InitCalls == 2, "the init retry");
            rig.Sdk.Succeed();

            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that one misconfigured ad format doesn't stop the others from starting.
        /// </summary>
        [Test, Order(5)]
        public void OneBrokenAdFormat_DoesNotStopTheOthers()
        {
            AdsRig rig = CreateRig().Activate();
            rig.Rewards.ThrowOnInitialise = new InvalidOperationException("bad rewarded setup");
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: bad rewarded setup");
            new BannerAdOpportunity(BannerAds.Placement.Bottom).DeclareOpportunity();

            rig.Manager.SetConsent(AdConsent.Restrictive());
            rig.Sdk.Succeed();

            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(1));
            Assert.That(rig.Banners.Requests, Is.EqualTo(new[] { BannerAds.Placement.Bottom }));
        }

        /// <summary>
        /// Tests that a permanent failure, such as a bad app key, is not retried, but that a
        /// success the SDK reports later by itself is still accepted.
        /// </summary>
        [UnityTest, Order(6)]
        public IEnumerator PermanentFailure_IsNotRetriedButLateSuccessCounts()
        {
            AdsRig rig = CreateRig().Activate();
            int failures = 0;
            rig.Sdk.InitialisationFailed.AddListener(_ => failures++);
            rig.Manager.SetConsent(AdConsent.Restrictive());

            rig.Sdk.Fail(retry: false);
            yield return WaitForThingsToSettle();
            Assert.That(rig.Sdk.InitCalls, Is.EqualTo(1));
            Assert.That(failures, Is.EqualTo(1));

            rig.Sdk.Succeed();
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that changing consent while the SDK is still starting updates the settings
        /// without a second init call.
        /// </summary>
        [Test, Order(7)]
        public void ConsentChangedDuringInit_UpdatesSettingsWithoutASecondInit()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Manager.SetConsent(new AdConsent(true, false, false));
            rig.Manager.SetConsent(AdConsent.Restrictive());

            Assert.That(rig.Sdk.InitCalls, Is.EqualTo(1));
            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.False);
        }

        /// <summary>
        /// Tests that a second ads object, for example after reloading the first scene, removes
        /// itself and leaves the original one working.
        /// </summary>
        [UnityTest, Order(8)]
        public IEnumerator SecondAdsObject_RemovesItself()
        {
            AdsRig original = CreateRig().ActivateAndInitialise();
            AdsRig duplicate = CreateRig().Activate();
            yield return WaitFor(() => duplicate.Root == null, "the duplicate to be destroyed");

            Assert.That(AdsManager.Instance, Is.SameAs(original.Manager));
            Assert.That(BannerAds.Instance, Is.SameAs(original.Banners));
        }

        /// <summary>
        /// Tests that destroying the ads object unsubscribes from the SDK and releases loaded ads.
        /// </summary>
        [Test, Order(9)]
        public void Destroying_ReleasesTheSdk()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();

            UnityEngine.Object.DestroyImmediate(rig.Root);

            Assert.That(rig.Sdk.Calls, Does.Contain("dispose"));
            Assert.That(rig.Rewards.DisposeCalls, Is.EqualTo(1));
            Assert.That(rig.Interstitials.DisposeCalls, Is.EqualTo(1));
            Assert.That(AdsManager.Instance == null, Is.True);
        }
    }
}
