// Claude written tests
// Bugs in the current version. These tests describe the correct behaviour, so THEY FAIL until the
// package is fixed. Once one passes, move it to the matching P1-P7 file.
// To leave them out of a run, exclude the category "KnownIssue".
// Tests are listed most important first.

using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    [Category("KnownIssue")]
    public class KnownIssueTests : AdsTestBase
    {
        /// <summary>
        /// Tests that withdrawing consent discards personalised ads even if the SDK throws while
        /// taking the new settings.
        /// Now: AdsManager.SetConsent stops at the exception, before DiscardLoadedAds. Repeating
        /// the choice doesn't help either, because it no longer counts as a change.
        /// </summary>
        [Test, Order(1)]
        public void WithdrawingConsent_DiscardsAdsEvenIfTheSdkThrows()
        {
            LogAssert.ignoreFailingMessages = true; // a fix may log the exception
            AdsRig rig = CreateRig().ActivateAndInitialise(personalised: true);
            rig.Rewards.FinishLoad();

            rig.Sdk.ThrowOnApplyConsent = new InvalidOperationException("sdk broke");
            try
            {
                rig.Manager.SetConsent(AdConsent.Restrictive());
            }
            catch (InvalidOperationException) { }
            rig.Sdk.ThrowOnApplyConsent = null;
            rig.Manager.SetConsent(AdConsent.Restrictive());

            Assert.That(
                rig.Rewards.IsReady,
                Is.False,
                "The ad loaded with personalisation is still there after consent was withdrawn."
            );
        }

        /// <summary>
        /// Tests that a listener error on InitialisationComplete doesn't cost the whole session
        /// its ads.
        /// Now: listeners set in the Inspector run before AdsManager's own. If one throws,
        /// AdsManager never hears that the SDK is ready, and no ad format starts.
        /// </summary>
        [Test, Order(2)]
        public void BrokenInitListener_DoesNotStopAdsFromStarting()
        {
            LogAssert.ignoreFailingMessages = true;
            AdsRig rig = CreateRig();
            rig.Sdk.InitialisationComplete.AddListener(
                _ => throw new InvalidOperationException("bad listener")
            );
            rig.Activate();

            rig.Manager.SetConsent(AdConsent.Restrictive());
            try
            {
                rig.Sdk.Succeed();
            }
            catch (InvalidOperationException) { }

            Assert.That(rig.Sdk.IsInitialised, Is.True);
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1), "rewarded ads never started");
        }

        /// <summary>
        /// Tests that a button waiting for an ad isn't treated as failed because another button's
        /// ad is playing.
        /// Now: tap two buttons while an ad is loading. The first gets the ad; the second times out
        /// behind it, which counts as a failed attempt and can pay out a free reward.
        /// </summary>
        [UnityTest, Order(3)]
        public IEnumerator SecondWaitingButton_IsNotPaidWhileTheFirstOnesAdPlays()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            FakeRewardAdButton first = CreateButton(maxWaitSeconds: 0.1f, attemptsForFreeReward: 1);
            FakeRewardAdButton second = CreateButton(
                maxWaitSeconds: 0.1f,
                attemptsForFreeReward: 1
            );

            first.ShowRewardAd();
            second.ShowRewardAd();
            rig.Rewards.FinishLoad();
            Assert.That(rig.Rewards.IsShowing, Is.True);
            yield return WaitForThingsToSettle();

            Assert.That(second.Granted, Is.Zero, "paid out although ads were working");
        }

        /// <summary>
        /// Tests that a stored consent date outside the valid range makes the game ask again.
        /// Now: ConsentStore throws, so the player silently gets restrictive ads on every launch
        /// and is never asked.
        /// </summary>
        [UnityTest, Order(4)]
        public IEnumerator CorruptConsentDate_AsksAgain()
        {
            LogAssert.ignoreFailingMessages = true;
            ConsentStore.Save(1, true);
            PlayerPrefs.SetString(ConsentDateKey, "-1");
            AdsRig rig = CreateRig().Activate();

            rig.Consent.ResolveConsent();
            yield return WaitForThingsToSettle();

            Assert.That(rig.ConsentScreen.TimesAsked, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a stored interstitial time outside the valid range is ignored.
        /// Now: declaring an opportunity throws an exception into the game code that called it,
        /// every time.
        /// </summary>
        [Test, Order(5)]
        public void CorruptInterstitialTime_DoesNotThrowIntoTheGame()
        {
            PlayerPrefs.SetString(LastInterstitialKey, "-1");
            AdsRig rig = CreateRig().ActivateAndInitialise();
            rig.Interstitials.FinishLoad();

            Assert.DoesNotThrow(
                () => rig.InterstitialController.DeclareInterstitialAdOpportunity()
            );
        }

        /// <summary>
        /// Tests that one failing revenue listener doesn't hide the impression from the others.
        /// Now: with, say, analytics and attribution both listening, an error in the first means
        /// the second never hears about that impression.
        /// </summary>
        [UnityTest, Order(6)]
        public IEnumerator BrokenRevenueListener_DoesNotBlockTheOthers()
        {
            LogAssert.ignoreFailingMessages = true;
            AdsRig rig = CreateRig().Activate();
            int received = 0;
            rig.Manager.RevenueReported += _ =>
                throw new InvalidOperationException("analytics failed");
            rig.Manager.RevenueReported += _ => received++;

            AdsManager.ReportRevenue(new AdRevenue("BANNER", "network", "unit", "menu", 0.01));
            yield return WaitForThingsToSettle();

            Assert.That(received, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that opening or closing screens doesn't bypass a banner's retry delay.
        /// Now: any declare or rescind during the delay sends a new request at once, even
        /// rescinding one of two opportunities.
        /// </summary>
        [Test, Order(7)]
        public void ClosingAScreenDuringARetryDelay_DoesNotRequestABanner()
        {
            AdsRig rig = CreateRig();
            rig.SetRetryDelay(1000f);
            rig.ActivateAndInitialise();
            var first = new BannerAdOpportunity(BannerAds.Placement.Top);
            var second = new BannerAdOpportunity(BannerAds.Placement.Top);
            first.DeclareOpportunity();
            second.DeclareOpportunity();
            rig.Banners.FailLoad(BannerAds.Placement.Top);

            second.RescindOpportunity();

            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(1));
        }
    }
}
