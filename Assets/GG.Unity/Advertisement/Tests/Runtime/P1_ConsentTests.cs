// Claude written tests
// Priority 1 of 6: consent. A failure here can mean requesting ads that aren't allowed.
// Tests are listed most important first.

using System;
using System.Collections;
using GG.Unity.Advertisement.Banners;
using GG.Unity.Advertisement.Rewards;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    public class P1_ConsentTests : AdsTestBase
    {
        private const string SdkError = "InvalidOperationException: sdk broke";

        private AdsRig CreateRigWithEveryAdLoaded()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            new BannerAdOpportunity(BannerAds.Placement.Top).DeclareOpportunity();
            rig.Rewards.FinishLoad();
            rig.Interstitials.FinishLoad();
            rig.Banners.FinishLoad(BannerAds.Placement.Top);
            return rig;
        }

        private static void AssertNoAdsLeft(AdsRig rig)
        {
            Assert.That(rig.Rewards.IsReady, Is.False, "old rewarded ad kept");
            Assert.That(rig.Interstitials.IsReady, Is.False, "old interstitial kept");
            Assert.That(rig.Banners.Visible, Is.Empty, "old banner kept");
        }

        private static void AssertRequests(AdsRig rig, int each)
        {
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(each), "rewarded ad requests");
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(each), "interstitial requests");
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(each), "banner requests");
        }

        /// <summary>
        /// Tests that the ad SDK isn't touched, and no ad is requested, while the consent platform is
        /// still asking.
        /// </summary>
        [UnityTest, Order(1)]
        public IEnumerator BeforeThereIsAnAnswer_NothingReachesTheAdSdk()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            yield return WaitForThingsToSettle();

            Assert.That(rig.Consent.TimesAsked, Is.EqualTo(1));
            Assert.That(rig.Consent.IsBusy, Is.True);
            Assert.That(rig.Consent.CanRequestAds, Is.False);
            Assert.That(rig.Sdk.Calls, Is.Empty);
        }

        /// <summary>
        /// Tests that the ad SDK stays off if ads aren't allowed, or if asking fails with an error.
        /// </summary>
        [Order(2)]
        [TestCase(false)]
        [TestCase(true)]
        public void WithoutPermission_TheAdSdkStaysOff(bool askingFails)
        {
            AdsRig rig = CreateRig().Activate();
            int updates = 0;
            rig.Consent.Updated += () => updates++;
            if (askingFails)
            {
                rig.Consent.ThrowOnAsk = new InvalidOperationException("broken platform");
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: broken platform");
            }

            rig.Consent.ResolveConsent();
            if (!askingFails)
            {
                rig.Consent.Answer(canRequestAds: false);
            }

            Assert.That(rig.Sdk.Calls, Is.Empty);
            Assert.That(rig.Consent.CanRequestAds, Is.False);
            Assert.That(rig.Consent.IsBusy, Is.False);
            Assert.That(updates, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that ads are non-personalised unless the player allows more, and that they follow the
        /// choice both ways when it changes later.
        /// </summary>
        [Test, Order(3)]
        public void Ads_AreNonPersonalisedUnlessAllowed()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            rig.Consent.Answer(canRequestAds: true);
            Assert.That(rig.Sdk.Calls, Does.Contain("init"), "a refusal must not stop ads");
            Assert.That(rig.Sdk.LastPrivacy.IsPersonalised, Is.False);

            rig.Consent.ShowPrivacyOptions();
            rig.Consent.Answer(canRequestAds: true, allowsPersonalised: true);
            Assert.That(rig.Sdk.LastPrivacy.IsPersonalised, Is.True);

            rig.Consent.ShowPrivacyOptions();
            rig.Consent.Answer(canRequestAds: true);
            Assert.That(rig.Sdk.LastPrivacy.IsPersonalised, Is.False);
        }

        /// <summary>
        /// Tests that a child, or a player who opted out in the US, never gets personalised ads,
        /// whatever else was allowed.
        /// </summary>
        [Order(4)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void ChildOrSaleOptOut_IsNeverPersonalised(bool child, bool saleOptOut)
        {
            var privacy = new AdPrivacy(child, saleOptOut, allowsPersonalised: true);

            Assert.That(privacy.IsPersonalised, Is.False);
        }

        /// <summary>
        /// Tests that permission starts the ad SDK, that it's told about a US opt-out first, and that
        /// the game knows whether to show a privacy button.
        /// </summary>
        [UnityTest, Order(5)]
        public IEnumerator Permission_StartsTheAdSdkWithThePrivacySettings()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            rig.Consent.Answer(canRequestAds: true, needsButton: true, saleOptOut: true);
            yield return WaitFor(() => !rig.Consent.IsBusy, "the answer to be used");

            Assert.That(rig.Sdk.Calls, Is.EqualTo(new[] { "privacy", "subscribe", "init" }));
            Assert.That(rig.Sdk.LastPrivacy.SaleOptOut, Is.True);
            Assert.That(rig.Sdk.LastPrivacy.IsChildDirected, Is.False);
            Assert.That(rig.Consent.CanRequestAds, Is.True);
            Assert.That(rig.Consent.NeedsPrivacyButton, Is.True);
        }

        /// <summary>
        /// Tests that the child-directed setting reaches both the consent platform, which must not
        /// ask, and the ad SDK.
        /// </summary>
        [Test, Order(6)]
        public void ChildDirected_ReachesThePlatformAndTheAdSdk()
        {
            AdsRig rig = CreateRig();
            Fields.Set(rig.Consent, "childDirected", true);
            rig.Activate();

            rig.Consent.ResolveConsent();
            rig.Consent.Answer(canRequestAds: true);

            Assert.That(rig.Consent.AskedAsChild, Is.True);
            Assert.That(rig.Sdk.LastPrivacy.IsChildDirected, Is.True);
        }

        /// <summary>
        /// Tests that closing the privacy options replaces every loaded ad. A player can change the
        /// choice for a single partner there, which only the ad networks see, so this can't depend on
        /// a visible difference.
        /// </summary>
        [Test, Order(7)]
        public void ClosingThePrivacyOptions_ReplacesEveryLoadedAd()
        {
            AdsRig rig = CreateRigWithEveryAdLoaded();

            rig.Consent.ShowPrivacyOptions();
            Assert.That(rig.Consent.TimesOptionsShown, Is.EqualTo(1));
            Assert.That(rig.Rewards.IsReady, Is.True, "replaced before the player was done");
            rig.Consent.Answer(canRequestAds: true);

            AssertNoAdsLeft(rig);
            AssertRequests(rig, each: 2);
        }

        /// <summary>
        /// Tests that ads stop if they're no longer allowed: loaded ones are thrown away and none are
        /// requested, until they are allowed again.
        /// </summary>
        [Test, Order(8)]
        public void PermissionWithdrawn_StopsAdsUntilItIsBack()
        {
            AdsRig rig = CreateRigWithEveryAdLoaded();

            rig.Consent.ShowPrivacyOptions();
            rig.Consent.Answer(canRequestAds: false);
            rig.Rewards.LoadRewardAd();
            rig.Interstitials.LoadInterstitialAd();
            AssertNoAdsLeft(rig);
            AssertRequests(rig, each: 1);

            rig.Consent.ResolveConsent();
            rig.Consent.Answer(canRequestAds: true);
            AssertRequests(rig, each: 2);
        }

        /// <summary>
        /// Tests what happens if the ad SDK throws while taking a new choice: loaded ads are discarded,
        /// nothing more is requested with the old choice, and ads come back once the SDK accepts it.
        /// </summary>
        [Test, Order(9)]
        public void SdkThatRejectsANewChoice_GetsNoRequestsUntilItAcceptsIt()
        {
            AdsRig rig = CreateRigWithEveryAdLoaded();
            LogAssert.Expect(LogType.Exception, SdkError);

            rig.Sdk.ThrowOnApplyPrivacy = new InvalidOperationException("sdk broke");
            rig.Manager.SetPrivacy(new AdPrivacy(isChildDirected: false, saleOptOut: true));
            rig.Rewards.LoadRewardAd();
            rig.Interstitials.LoadInterstitialAd();
            AssertNoAdsLeft(rig);
            AssertRequests(rig, each: 1);

            rig.Sdk.ThrowOnApplyPrivacy = null;
            rig.Manager.SetPrivacy(new AdPrivacy(isChildDirected: false, saleOptOut: true));
            AssertRequests(rig, each: 2);
        }

        /// <summary>
        /// Tests both reasons to keep ads off, this time while the SDK is still starting: when it then
        /// reports success, nothing may be requested.
        /// </summary>
        [Order(10)]
        [TestCase(true)]
        [TestCase(false)]
        public void AdsTurnedOffDuringStartup_StayOff(bool sdkRejectsTheChoice)
        {
            AdsRig rig = CreateRig().Activate();
            rig.Manager.SetPrivacy(default);
            if (sdkRejectsTheChoice)
            {
                LogAssert.Expect(LogType.Exception, SdkError);
                rig.Sdk.ThrowOnApplyPrivacy = new InvalidOperationException("sdk broke");
                rig.Manager.SetPrivacy(new AdPrivacy(isChildDirected: false, saleOptOut: true));
            }
            else
            {
                rig.Manager.StopRequestingAds();
            }

            rig.Sdk.Succeed();
            Assert.That(rig.Rewards.LoadCalls, Is.Zero);
            Assert.That(rig.Interstitials.LoadCalls, Is.Zero);

            rig.Sdk.ThrowOnApplyPrivacy = null;
            rig.Manager.SetPrivacy(default);
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that an ad already on screen isn't destroyed when the choice changes, so the player
        /// still gets the reward, and that the next ad is requested once it closes.
        /// </summary>
        [Test, Order(11)]
        public void ChangingTheChoiceDuringAnAd_LetsThatAdFinish()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            rig.Rewards.FinishLoad();
            var log = new RewardLog();
            rig.Rewards.Request(log.OnReward, log.OnEnded);

            rig.Rewards.Ready = true; // some SDKs still report "ready" while the ad is on screen
            rig.Manager.SetPrivacy(new AdPrivacy(isChildDirected: false, saleOptOut: true));
            Assert.That(rig.Rewards.DisposeCalls, Is.Zero, "ad destroyed while on screen");
            rig.Rewards.Ready = false;

            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(log.FromAds, Is.EqualTo(1));
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.AdClosed }));
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that an answer arriving after the ads object was destroyed does nothing.
        /// </summary>
        [UnityTest, Order(12)]
        public IEnumerator AnswerAfterDestruction_IsNotUsed()
        {
            AdsRig rig = CreateRig().Activate();
            bool updated = false;
            rig.Consent.Updated += () => updated = true;
            rig.Consent.ResolveConsent();

            UnityEngine.Object.DestroyImmediate(rig.Root);
            rig.Consent.Answer(canRequestAds: true);
            yield return WaitForThingsToSettle();

            Assert.That(updated, Is.False);
            Assert.That(rig.Sdk.Calls, Is.Empty);
        }

        /// <summary>
        /// Tests that ResolveConsent can be called at any time: never two forms at once, another
        /// attempt while ads aren't allowed, and nothing once they are.
        /// </summary>
        [Test, Order(13)]
        public void ResolveConsent_CanBeCalledAtAnyTime()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            rig.Consent.ResolveConsent();
            rig.Consent.ShowPrivacyOptions();
            Assert.That(rig.Consent.TimesAsked, Is.EqualTo(1));
            Assert.That(rig.Consent.TimesOptionsShown, Is.Zero);

            rig.Consent.Answer(canRequestAds: false); // for example offline
            rig.Consent.ResolveConsent();
            Assert.That(rig.Consent.TimesAsked, Is.EqualTo(2));

            rig.Consent.Answer(canRequestAds: true);
            rig.Consent.ResolveConsent();
            Assert.That(rig.Consent.TimesAsked, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that the flow starts by itself when "resolve on start" is ticked, as in the prefab,
        /// and that an error in the game's own listener doesn't stop ads.
        /// </summary>
        [UnityTest, Order(14)]
        public IEnumerator ResolveOnStart_WorksWithoutAnyScriptCallingIt()
        {
            AdsRig rig = CreateRig();
            Fields.Set(rig.Consent, "resolveOnStart", true);
            rig.Consent.Updated += () => throw new InvalidOperationException("bad listener");
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: bad listener");
            rig.Activate();

            yield return WaitFor(() => rig.Consent.TimesAsked == 1, "the platform to be asked");
            rig.Consent.Answer(canRequestAds: true);
            yield return WaitFor(() => rig.Sdk.InitCalls == 1, "the ad SDK to start");
        }
    }
}
