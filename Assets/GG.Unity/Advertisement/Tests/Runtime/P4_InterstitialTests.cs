// Claude written tests
// Priority 4 of 6: interstitial ads. A failure here means players see too many ads, or none.
// Tests are listed most important first.

using System;
using System.Collections;
using GG.Unity.Advertisement.Interstitials;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    public class P4_InterstitialTests : AdsTestBase
    {
        private const int CooldownSeconds = 600;

        private AdsRig CreateRigWithLoadedAd()
        {
            AdsRig rig = CreateRig();
            Fields.Set(rig.InterstitialController, "minSecondsBetweenAds", CooldownSeconds);
            rig.ActivateAndInitialise();
            rig.Interstitials.FinishLoad();
            return rig;
        }

        private static void StoreLastShown(DateTime utc) =>
            PlayerPrefs.SetString(LastInterstitialKey, utc.Ticks.ToString());

        /// <summary>
        /// Tests that a second opportunity inside the minimum gap shows nothing, even though
        /// another ad is ready.
        /// </summary>
        [Test, Order(1)]
        public void SecondOpportunityWithinTheGap_ShowsNothing()
        {
            AdsRig rig = CreateRigWithLoadedAd();

            rig.InterstitialController.DeclareInterstitialAdOpportunity();
            rig.Interstitials.Display();
            rig.Interstitials.Close();
            rig.Interstitials.FinishLoad();
            rig.InterstitialController.DeclareInterstitialAdOpportunity();

            Assert.That(rig.Interstitials.ShowCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests both sides of the minimum gap, using a time stored by an earlier session. This
        /// also covers restarting the game to try to get around the gap.
        /// </summary>
        [Order(2)]
        [TestCase(CooldownSeconds - 60, 0)]
        [TestCase(CooldownSeconds + 60, 1)]
        public void Gap_IsMeasuredAcrossRestarts(int secondsSinceLastAd, int expectedShows)
        {
            StoreLastShown(DateTime.UtcNow.AddSeconds(-secondsSinceLastAd));
            AdsRig rig = CreateRigWithLoadedAd();

            rig.InterstitialController.DeclareInterstitialAdOpportunity();

            Assert.That(rig.Interstitials.ShowCalls, Is.EqualTo(expectedShows));
        }

        /// <summary>
        /// Tests that closing an ad raises AdClosed, which games use to resume, and requests the
        /// next ad.
        /// </summary>
        [Test, Order(3)]
        public void ClosingAnAd_TellsTheGameAndLoadsTheNext()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            int displayed = 0;
            int closed = 0;
            rig.Interstitials.AdDisplayed += () => displayed++;
            rig.Interstitials.AdClosed += () => closed++;

            rig.Interstitials.ShowInterstitialAd();
            Assert.That(rig.Interstitials.IsShowing, Is.True);
            rig.Interstitials.Display();
            rig.Interstitials.Close();

            Assert.That(displayed, Is.EqualTo(1));
            Assert.That(closed, Is.EqualTo(1));
            Assert.That(rig.Interstitials.IsShowing, Is.False);
            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that an ad that failed to appear doesn't use up the gap, and that the next one
        /// can still be shown.
        /// </summary>
        [Test, Order(4)]
        public void AdThatFailsToShow_DoesNotStartTheGap()
        {
            AdsRig rig = CreateRigWithLoadedAd();

            rig.InterstitialController.DeclareInterstitialAdOpportunity();
            rig.Interstitials.FailShow();
            rig.Interstitials.FinishLoad();
            rig.InterstitialController.DeclareInterstitialAdOpportunity();

            Assert.That(rig.Interstitials.ShowCalls, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests what TryShowInterstitialAd tells the game: false means carry on now, true means
        /// wait, and then exactly one of AdClosed and ShowFailed follows.
        /// </summary>
        [Order(5)]
        [TestCase(true)]
        [TestCase(false)]
        public void TryShow_TellsTheGameWhetherToWait(bool adFails)
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            int closed = 0;
            int failed = 0;
            rig.Interstitials.AdClosed += () => closed++;
            rig.Interstitials.ShowFailed += () => failed++;

            Assert.That(rig.InterstitialController.TryShowInterstitialAd(), Is.False, "no ad yet");
            rig.Interstitials.FinishLoad();
            Assert.That(rig.InterstitialController.TryShowInterstitialAd(), Is.True);
            Assert.That(rig.InterstitialController.TryShowInterstitialAd(), Is.False, "already showing");

            if (adFails)
            {
                rig.Interstitials.FailShow();
            }
            else
            {
                rig.Interstitials.Display();
                rig.Interstitials.Close();
                rig.Interstitials.FinishLoad();
                Assert.That(
                    rig.InterstitialController.TryShowInterstitialAd(),
                    Is.False,
                    "inside the minimum gap"
                );
            }

            Assert.That(closed, Is.EqualTo(adFails ? 0 : 1));
            Assert.That(failed, Is.EqualTo(adFails ? 1 : 0));
        }

        /// <summary>
        /// Tests that a failed load is retried by itself.
        /// </summary>
        [UnityTest, Order(6)]
        public IEnumerator FailedLoad_IsRetried()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();

            rig.Interstitials.FailLoad();

            yield return WaitFor(() => rig.Interstitials.LoadCalls == 2, "the retry");
        }

        /// <summary>
        /// Tests that opportunities during a retry delay don't send extra requests, so the backoff
        /// is respected.
        /// </summary>
        [Test, Order(7)]
        public void OpportunityDuringARetryDelay_WaitsForTheSchedule()
        {
            AdsRig rig = CreateRig();
            rig.SetRetryDelay(1000f);
            rig.ActivateAndInitialise();
            rig.Interstitials.FailLoad();

            rig.InterstitialController.DeclareInterstitialAdOpportunity();
            rig.InterstitialController.DeclareInterstitialAdOpportunity();

            Assert.That(rig.Interstitials.LoadCalls, Is.EqualTo(1));
            Assert.That(rig.Interstitials.ShowCalls, Is.Zero);
        }

        /// <summary>
        /// Tests that moving the device clock back doesn't block interstitials until that date.
        /// </summary>
        [Test, Order(8)]
        public void ClockMovedBack_DoesNotBlockAds()
        {
            StoreLastShown(DateTime.UtcNow.AddYears(1));
            AdsRig rig = CreateRigWithLoadedAd();

            rig.InterstitialController.DeclareInterstitialAdOpportunity();

            Assert.That(rig.Interstitials.ShowCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that an impossible stored time is ignored. It used to throw into the game code
        /// that declared the opportunity.
        /// </summary>
        [Order(9)]
        [TestCase("-1")]
        [TestCase("9000000000000000000")]
        [TestCase("not a number")]
        public void CorruptStoredTime_DoesNotBlockAds(string stored)
        {
            PlayerPrefs.SetString(LastInterstitialKey, stored);
            AdsRig rig = CreateRigWithLoadedAd();

            rig.InterstitialController.DeclareInterstitialAdOpportunity();

            Assert.That(rig.Interstitials.ShowCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that the opportunity component passes on its placement name and can ignore the
        /// minimum gap when told to.
        /// </summary>
        [Order(10)]
        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void OpportunityComponent_PassesOnItsSettings(bool ignoreGap, int expectedShows)
        {
            StoreLastShown(DateTime.UtcNow);
            AdsRig rig = CreateRigWithLoadedAd();
            var opportunity = Track(new GameObject("Opportunity"))
                .AddComponent<InterstitialAdOpportunity>();
            Fields.Set(opportunity, "overrideMinWaitTime", ignoreGap);
            Fields.Set(opportunity, "placementName", "level_end");

            opportunity.DeclareInterstitialAdOpportunity();

            Assert.That(rig.Interstitials.ShowCalls, Is.EqualTo(expectedShows));
            Assert.That(rig.Interstitials.LastPlacement, Is.EqualTo(ignoreGap ? "level_end" : null));
        }

        /// <summary>
        /// Tests that the opportunity component does nothing in a scene without ads.
        /// </summary>
        [Test, Order(11)]
        public void OpportunityWithoutAnAdsManager_DoesNothing()
        {
            var opportunity = Track(new GameObject("Opportunity"))
                .AddComponent<InterstitialAdOpportunity>();

            Assert.DoesNotThrow(() => opportunity.DeclareInterstitialAdOpportunity());
        }

        /// <summary>
        /// Tests that game code can find both interstitial components through the current
        /// AdsManager, and gets null in a scene without ads.
        /// </summary>
        [Test, Order(12)]
        public void Instances_AreTheOnesOnTheCurrentAdsManager()
        {
            Assert.That(InterstitialAds.Instance == null, Is.True);
            Assert.That(InterstitialAdsController.Instance == null, Is.True);

            AdsRig rig = CreateRig().Activate();

            Assert.That(InterstitialAds.Instance, Is.SameAs(rig.Interstitials));
            Assert.That(InterstitialAdsController.Instance, Is.SameAs(rig.InterstitialController));
        }
    }
}
