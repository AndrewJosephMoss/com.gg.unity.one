// Claude written tests
// Priority 1 of 7: consent. A failure here can mean requesting ads the player never agreed to.
// Tests are listed most important first.

using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    public class P1_ConsentTests : AdsTestBase
    {
        /// <summary>
        /// Tests that the SDK is not initialised, and no ad is requested, while the consent
        /// screen is still waiting for an answer.
        /// </summary>
        [UnityTest, Order(1)]
        public IEnumerator BeforeThePlayerAnswers_NothingReachesTheAdSdk()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            yield return WaitForThingsToSettle();

            Assert.That(rig.ConsentScreen.TimesAsked, Is.EqualTo(1));
            Assert.That(rig.Consent.IsBusy, Is.True);
            Assert.That(rig.Sdk.Calls, Is.Empty);
            Assert.That(rig.Rewards.LoadCalls, Is.Zero);
            Assert.That(rig.Interstitials.LoadCalls, Is.Zero);
            Assert.That(rig.Manager.HasConsent, Is.False);
        }

        /// <summary>
        /// Tests that declining gives the SDK non-personalised settings, that it gets them before
        /// its init call, and that the refusal is remembered.
        /// </summary>
        [UnityTest, Order(2)]
        public IEnumerator Declining_ConfiguresTheSdkAsNonPersonalisedBeforeInit()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            rig.ConsentScreen.Answer(false);
            yield return WaitFor(() => rig.Consent.HasResolved, "consent to resolve");

            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.False);
            Assert.That(
                rig.Sdk.Calls.IndexOf("consent"),
                Is.LessThan(rig.Sdk.Calls.IndexOf("init")),
                "Privacy settings must be applied before the SDK's init call."
            );
            Assert.That(ConsentStore.TryLoad(1, 365, out bool stored), Is.True);
            Assert.That(stored, Is.False);
        }

        /// <summary>
        /// Tests that a child-directed app never shows the prompt and never personalises ads,
        /// even if an earlier version stored an "accept".
        /// </summary>
        [UnityTest, Order(3)]
        public IEnumerator ChildDirected_NeverAsksAndNeverPersonalises()
        {
            ConsentStore.Save(1, true);
            AdsRig rig = CreateRig();
            Fields.Set(rig.Consent, "childDirected", true);
            rig.Activate();

            rig.Consent.ResolveConsent();
            yield return WaitFor(() => rig.Consent.HasResolved, "consent to resolve");

            Assert.That(rig.ConsentScreen.TimesAsked, Is.Zero);
            Assert.That(rig.Sdk.LastConsent.IsChildDirected, Is.True);
            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.False);
        }

        /// <summary>
        /// Tests that withdrawing consent throws away the ads already loaded under the old choice,
        /// in all three formats, and requests new ones only after the SDK has the new choice.
        /// </summary>
        [Test, Order(4)]
        public void WithdrawingConsent_ReplacesEveryLoadedAd()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise(personalised: true);
            new BannerAdOpportunity(BannerAds.Placement.Top).DeclareOpportunity();
            rig.Rewards.FinishLoad();
            rig.Interstitials.FinishLoad();
            rig.Banners.FinishLoad(BannerAds.Placement.Top);

            rig.Manager.SetConsent(AdConsent.Restrictive());

            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.False);
            Assert.That(rig.Rewards.IsReady, Is.False, "old rewarded ad");
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(2), "rewarded ad requests");
            Assert.That(rig.Interstitials.IsReady, Is.False, "old interstitial");
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(2), "interstitial requests");
            Assert.That(rig.Banners.Destroyed, Does.Contain(BannerAds.Placement.Top));
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(2), "banner requests");
        }

        /// <summary>
        /// Tests what happens if the SDK throws while taking the player's new choice: loaded ads are
        /// discarded, nothing more is requested with the old choice, and ads come back once the SDK
        /// accepts the settings.
        /// </summary>
        [Test, Order(5)]
        public void SdkThatRejectsANewChoice_GetsNoRequestsUntilItAcceptsIt()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise(personalised: true);
            var banner = new BannerAdOpportunity(BannerAds.Placement.Top);
            banner.DeclareOpportunity();
            rig.Rewards.FinishLoad();
            rig.Interstitials.FinishLoad();
            rig.Banners.FinishLoad(BannerAds.Placement.Top);
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: sdk broke");

            rig.Sdk.ThrowOnApplyConsent = new InvalidOperationException("sdk broke");
            rig.Manager.SetConsent(AdConsent.Restrictive());
            rig.Rewards.LoadRewardAd();
            rig.Interstitials.LoadInterstitialAd();
            new BannerAdOpportunity(BannerAds.Placement.Bottom).DeclareOpportunity();

            Assert.That(rig.Rewards.IsReady, Is.False, "old rewarded ad kept");
            Assert.That(rig.Interstitials.IsReady, Is.False, "old interstitial kept");
            Assert.That(rig.Banners.Visible, Is.Empty, "old banner kept");
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1), "rewarded ad requests");
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(1), "interstitial requests");
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(1), "banner requests");

            rig.Sdk.ThrowOnApplyConsent = null;
            rig.Manager.SetConsent(AdConsent.Restrictive());

            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(2), "rewarded ads did not come back");
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(2), "interstitials did not come back");
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(3), "banners did not come back");
        }

        /// <summary>
        /// Tests the same rejection while the SDK is still starting: when it then reports success,
        /// no ad may be requested with the old choice.
        /// </summary>
        [Test, Order(6)]
        public void ChoiceRejectedDuringStartup_KeepsAdsOff()
        {
            AdsRig rig = CreateRig().Activate();
            rig.Manager.SetConsent(new AdConsent(true, false, false));
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: sdk broke");

            rig.Sdk.ThrowOnApplyConsent = new InvalidOperationException("sdk broke");
            rig.Manager.SetConsent(AdConsent.Restrictive());
            rig.Sdk.Succeed();
            Assert.That(rig.Rewards.LoadCalls, Is.Zero);
            Assert.That(rig.Interstitials.LoadCalls, Is.Zero);

            rig.Sdk.ThrowOnApplyConsent = null;
            rig.Manager.SetConsent(AdConsent.Restrictive());
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a crash in the consent screen falls back to the most restrictive settings,
        /// still lets ads start, and is not stored as if the player had decided.
        /// </summary>
        [UnityTest, Order(7)]
        public IEnumerator BrokenConsentScreen_FallsBackToRestrictiveAndIsNotRemembered()
        {
            AdsRig rig = CreateRig().Activate();
            rig.ConsentScreen.ThrowOnRequest = new InvalidOperationException("broken screen");
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: broken screen");

            rig.Consent.ResolveConsent();
            yield return WaitFor(() => rig.Consent.HasResolved, "consent to resolve");

            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.False);
            Assert.That(rig.Sdk.InitCalls, Is.EqualTo(1));
            Assert.That(ConsentStore.TryLoad(1, 365, out _), Is.False);
        }

        /// <summary>
        /// Tests that closing the prompt without choosing counts as "no" for this session only:
        /// nothing is stored, so the player is asked again next launch.
        /// </summary>
        [UnityTest, Order(8)]
        public IEnumerator ClosingWithoutChoosing_IsRestrictiveAndAsksAgainNextLaunch()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            rig.ConsentScreen.Answer(null);
            yield return WaitFor(() => rig.Consent.HasResolved, "consent to resolve");

            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.False);
            Assert.That(ConsentStore.TryLoad(1, 365, out _), Is.False);
        }

        /// <summary>
        /// Tests that accepting reaches the SDK as personalised and is stored. This is the
        /// counterpart of the "declining" test: without it, always sending "no" would pass.
        /// </summary>
        [UnityTest, Order(9)]
        public IEnumerator Accepting_ConfiguresTheSdkAsPersonalisedAndIsRemembered()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            rig.ConsentScreen.Answer(true);
            yield return WaitFor(() => rig.Consent.HasResolved, "consent to resolve");

            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.True);
            Assert.That(ConsentStore.TryLoad(1, 365, out bool stored), Is.True);
            Assert.That(stored, Is.True);
        }

        /// <summary>
        /// Tests that closing the settings prompt without choosing keeps the current choice, both
        /// in the SDK and in storage, and keeps the loaded ads.
        /// </summary>
        [UnityTest, Order(10)]
        public IEnumerator ClosingTheSettingsPrompt_KeepsTheCurrentChoice()
        {
            ConsentStore.Save(1, true);
            AdsRig rig = CreateRig().Activate();
            rig.Consent.ResolveConsent();
            yield return WaitFor(() => rig.Consent.HasResolved, "stored consent to resolve");
            rig.Sdk.Succeed();
            rig.Rewards.FinishLoad();

            rig.Consent.ChangeConsent();
            rig.ConsentScreen.Answer(null);
            yield return WaitFor(() => !rig.Consent.IsBusy, "the settings prompt to finish");

            Assert.That(rig.Consent.Current.PersonalisedAdsAllowed, Is.True);
            Assert.That(rig.Sdk.ReceivedConsents.Count, Is.EqualTo(1));
            Assert.That(rig.Rewards.IsReady, Is.True);
            Assert.That(ConsentStore.TryLoad(1, 365, out bool stored) && stored, Is.True);
        }

        /// <summary>
        /// Tests that a returning player's stored choice is used without prompting again.
        /// </summary>
        [UnityTest, Order(11)]
        public IEnumerator StoredChoice_IsUsedWithoutAskingAgain()
        {
            ConsentStore.Save(1, true);
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            yield return WaitFor(() => rig.Consent.HasResolved, "consent to resolve");

            Assert.That(rig.ConsentScreen.TimesAsked, Is.Zero);
            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.True);
        }

        /// <summary>
        /// Tests that a certified consent platform is asked on every launch, that its answer wins
        /// over anything in ConsentStore, and that ConsentStore is left alone.
        /// </summary>
        [UnityTest, Order(12)]
        public IEnumerator CertifiedConsentPlatform_IsAlwaysAskedAndOverridesTheStore()
        {
            ConsentStore.Save(1, true);
            AdsRig rig = CreateRig().Activate();
            rig.ConsentScreen.OwnsConsent = true;

            rig.Consent.ResolveConsent();
            rig.ConsentScreen.Answer(false);
            yield return WaitFor(() => rig.Consent.HasResolved, "consent to resolve");

            Assert.That(rig.ConsentScreen.TimesAsked, Is.EqualTo(1));
            Assert.That(rig.Sdk.LastConsent.PersonalisedAdsAllowed, Is.False);
            Assert.That(ConsentStore.TryLoad(1, 365, out bool stored) && stored, Is.True);
        }

        /// <summary>
        /// Tests that an answer arriving after the ads object was destroyed does nothing, for
        /// example when the scene is unloaded while the prompt is open.
        /// </summary>
        [UnityTest, Order(13)]
        public IEnumerator AnswerAfterDestruction_IsNotApplied()
        {
            AdsRig rig = CreateRig().Activate();
            bool resolved = false;
            rig.Consent.ConsentResolved += _ => resolved = true;
            rig.Consent.ResolveConsent();

            UnityEngine.Object.DestroyImmediate(rig.Root);
            rig.ConsentScreen.Answer(true);
            yield return WaitForThingsToSettle();

            Assert.That(resolved, Is.False);
            Assert.That(rig.Sdk.Calls, Is.Empty);
        }

        /// <summary>
        /// Tests that an ad already on screen is not destroyed when consent changes, so the player
        /// still gets the reward, and that the next ad is requested once it closes.
        /// </summary>
        [Test, Order(14)]
        public void ChangingConsentDuringAnAd_LetsThatAdFinish()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise(personalised: true);
            rig.Rewards.FinishLoad();
            object player = new object();
            object rewarded = null;
            rig.Rewards.AdRewarded += requester => rewarded = requester;
            rig.Rewards.ShowRewardAd(player);

            rig.Rewards.Ready = true; // some SDKs still report "ready" while the ad is on screen
            rig.Manager.SetConsent(AdConsent.Restrictive());
            Assert.That(rig.Rewards.DisposeCalls, Is.Zero, "ad destroyed while on screen");
            rig.Rewards.Ready = false;

            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(rewarded, Is.SameAs(player));
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that confirming the same choice again keeps the loaded ads instead of wasting them.
        /// </summary>
        [Test, Order(15)]
        public void ConfirmingTheSameChoice_KeepsLoadedAds()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise(personalised: true);
            rig.Rewards.FinishLoad();
            rig.Interstitials.FinishLoad();

            rig.Manager.SetConsent(new AdConsent(true, false, false));

            Assert.That(rig.Rewards.IsReady, Is.True);
            Assert.That(rig.Interstitials.IsReady, Is.True);
        }

        /// <summary>
        /// Tests that asking twice at the same moment opens only one prompt.
        /// </summary>
        [Test, Order(16)]
        public void ResolvingTwice_OpensOnePrompt()
        {
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            rig.Consent.ResolveConsent();
            rig.Consent.ChangeConsent();

            Assert.That(rig.ConsentScreen.TimesAsked, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that the flow starts by itself when "resolve on start" is ticked, as in the prefab.
        /// </summary>
        [UnityTest, Order(17)]
        public IEnumerator ResolveOnStart_AsksWithoutAnyScriptCallingIt()
        {
            AdsRig rig = CreateRig();
            Fields.Set(rig.Consent, "resolveOnStart", true);
            rig.Activate();

            yield return WaitFor(() => rig.ConsentScreen.TimesAsked == 1, "the prompt to open");
        }

        /// <summary>
        /// Tests the rules inside AdConsent itself: a child is never personalised, and tracking is
        /// never authorised without personalised ads.
        /// </summary>
        [Order(18)]
        [TestCase(true, false, true, true, true)]
        [TestCase(true, false, false, true, false)]
        [TestCase(true, true, true, false, false)]
        [TestCase(false, false, true, false, false)]
        public void AdConsent_CannotHoldAContradiction(
            bool personalised,
            bool child,
            bool tracking,
            bool expectedPersonalised,
            bool expectedTracking
        )
        {
            var consent = new AdConsent(personalised, child, tracking);

            Assert.That(consent.PersonalisedAdsAllowed, Is.EqualTo(expectedPersonalised));
            Assert.That(consent.TrackingAuthorised, Is.EqualTo(expectedTracking));
            Assert.That(consent.IsChildDirected, Is.EqualTo(child));
        }
    }
}
