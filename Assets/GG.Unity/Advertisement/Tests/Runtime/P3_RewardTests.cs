// Claude written tests
// Priority 3 of 7: rewarded ads and the reward button. A failure here means players lose a reward
// they earned, or get rewards for free.
// Tests are listed most important first.

using System;
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    public class P3_RewardTests : AdsTestBase
    {
        private const float ShortWait = 0.05f;

        private AdsRig CreateRigWithLoadedAd()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            rig.Rewards.FinishLoad();
            return rig;
        }

        private static IEnumerator TapAndWaitForTimeout(FakeRewardAdButton button)
        {
            button.ShowRewardAd();
            Assert.That(button.IsWaiting, Is.True, "The tap should start a wait for an ad.");
            yield return WaitFor(() => !button.IsWaiting, "the wait for an ad to time out");
        }

        /// <summary>
        /// Tests that watching an ad pays out exactly once, even if the SDK reports the reward
        /// twice.
        /// </summary>
        [Test, Order(1)]
        public void WatchingAnAd_PaysOutExactlyOnce()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            FakeRewardAdButton button = CreateButton();

            button.ShowRewardAd();
            Assert.That(button.Granted, Is.Zero, "paid out before the ad was watched");
            rig.Rewards.Reward();
            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(button.Granted, Is.EqualTo(1));
            Assert.That(button.GrantedWithoutAd, Is.Zero);
        }

        /// <summary>
        /// Tests that the reward still arrives when the SDK reports it after the ad has closed.
        /// </summary>
        [Test, Order(2)]
        public void RewardReportedAfterClosing_StillPaysOut()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            FakeRewardAdButton button = CreateButton();

            button.ShowRewardAd();
            rig.Rewards.Close();
            rig.Rewards.Reward();

            Assert.That(button.Granted, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that closing the ad early pays nothing and does not count as a technical failure.
        /// </summary>
        [Test, Order(3)]
        public void ClosingTheAdEarly_PaysNothing()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            FakeRewardAdButton button = CreateButton();

            button.ShowRewardAd();
            rig.Rewards.Close();

            Assert.That(button.Granted, Is.Zero);
            Assert.That(button.Failed, Is.Zero);
        }

        /// <summary>
        /// Tests that with several buttons on screen, only the one that was tapped pays out.
        /// </summary>
        [Test, Order(4)]
        public void OnlyTheTappedButton_PaysOut()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            FakeRewardAdButton tapped = CreateButton();
            FakeRewardAdButton other = CreateButton();

            tapped.ShowRewardAd();
            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(tapped.Granted, Is.EqualTo(1));
            Assert.That(other.Granted, Is.Zero);
        }

        /// <summary>
        /// Tests that a button whose panel is hidden while the ad plays still pays out.
        /// </summary>
        [Test, Order(5)]
        public void ButtonHiddenDuringTheAd_StillPaysOut()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            FakeRewardAdButton button = CreateButton();

            button.ShowRewardAd();
            button.gameObject.SetActive(false);
            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(button.Granted, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests the limit on free rewards: after the daily maximum, failed attempts pay nothing.
        /// </summary>
        [UnityTest, Order(6)]
        public IEnumerator FreeRewards_StopAtTheDailyLimit()
        {
            CreateRig().ActivateAndInitialise(); // the ad never finishes loading
            FakeRewardAdButton button = CreateButton(
                maxWaitSeconds: ShortWait,
                attemptsForFreeReward: 1,
                maxFreeRewardsPerDay: 2
            );

            for (int i = 0; i < 4; i++)
            {
                yield return TapAndWaitForTimeout(button);
            }

            Assert.That(button.Granted, Is.EqualTo(2));
            Assert.That(button.Failed, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that a free reward needs the configured number of failed attempts, and that the
        /// count starts again afterwards.
        /// </summary>
        [UnityTest, Order(7)]
        public IEnumerator FreeReward_NeedsTheConfiguredNumberOfFailedAttempts()
        {
            CreateRig().ActivateAndInitialise();
            FakeRewardAdButton button = CreateButton(
                maxWaitSeconds: ShortWait,
                attemptsForFreeReward: 3
            );

            yield return TapAndWaitForTimeout(button);
            yield return TapAndWaitForTimeout(button);
            Assert.That(button.Granted, Is.Zero);
            Assert.That(button.Failed, Is.EqualTo(2));

            yield return TapAndWaitForTimeout(button);
            Assert.That(button.Granted, Is.EqualTo(1));
            Assert.That(button.GrantedWithoutAd, Is.EqualTo(1));

            yield return TapAndWaitForTimeout(button);
            Assert.That(button.Granted, Is.EqualTo(1), "the count did not start again");
        }

        /// <summary>
        /// Tests that no free reward is ever given when that option is off.
        /// </summary>
        [UnityTest, Order(8)]
        public IEnumerator FreeRewardsTurnedOff_NeverPaysWithoutAnAd()
        {
            CreateRig().ActivateAndInitialise();
            FakeRewardAdButton button = CreateButton(
                maxWaitSeconds: ShortWait,
                attemptsForFreeReward: 1,
                grantIfUnavailable: false
            );

            yield return TapAndWaitForTimeout(button);
            yield return TapAndWaitForTimeout(button);

            Assert.That(button.Granted, Is.Zero);
            Assert.That(button.Failed, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that tapping while offline, or on a placement capped in the ad dashboard, neither
        /// shows an ad nor counts towards a free reward.
        /// </summary>
        [Order(9)]
        [TestCase(false, false)]
        [TestCase(true, true)]
        public void OfflineOrCappedTaps_DoNotCountTowardsAFreeReward(bool online, bool capped)
        {
            AdsRig rig = CreateRigWithLoadedAd();
            rig.Rewards.PlacementCapped = capped;
            FakeRewardAdButton button = CreateButton(attemptsForFreeReward: 1, placement: "shop");
            button.Online = online;

            button.ShowRewardAd();
            button.ShowRewardAd();

            Assert.That(rig.Rewards.ShowCalls, Is.Zero);
            Assert.That(button.Granted, Is.Zero);
            Assert.That(button.IsWaiting, Is.False);
            Assert.That(button.OfflineNotices, Is.EqualTo(online ? 0 : 2));
            Assert.That(button.Failed, Is.EqualTo(capped ? 2 : 0));
        }

        /// <summary>
        /// Tests that a failed show, whether reported by the SDK or thrown by it, tells the button
        /// and leaves rewarded ads usable: the next ad loads and can be shown.
        /// </summary>
        [Order(10)]
        [TestCase(true)]
        [TestCase(false)]
        public void FailedShow_IsReportedAndTheNextAdStillWorks(bool sdkThrows)
        {
            AdsRig rig = CreateRigWithLoadedAd();
            FakeRewardAdButton button = CreateButton();
            if (sdkThrows)
            {
                rig.Rewards.ThrowOnShow = new InvalidOperationException("cannot show");
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: cannot show");
            }

            button.ShowRewardAd();
            if (!sdkThrows)
            {
                rig.Rewards.FailShow();
            }

            Assert.That(button.Failed, Is.EqualTo(1));
            Assert.That(button.ShowsLoading, Is.False);
            Assert.That(rig.Rewards.IsShowing, Is.False);

            rig.Rewards.ThrowOnShow = null;
            rig.Rewards.FinishLoad();
            button.ShowRewardAd();
            rig.Rewards.Reward();

            Assert.That(button.Granted, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that tapping before an ad is ready shows the loading state, then plays the ad as
        /// soon as it has loaded.
        /// </summary>
        [Test, Order(11)]
        public void TapBeforeTheAdIsReady_ShowsItOnceLoaded()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            FakeRewardAdButton button = CreateButton();

            button.ShowRewardAd();
            Assert.That(button.ShowsLoading, Is.True);
            Assert.That(rig.Rewards.ShowCalls, Is.Zero);

            rig.Rewards.FinishLoad();

            Assert.That(rig.Rewards.ShowCalls, Is.EqualTo(1));
            Assert.That(button.ShowsLoading, Is.False);
        }

        /// <summary>
        /// Tests that an ad does not pop up later if the player left the screen while waiting.
        /// </summary>
        [Test, Order(12)]
        public void LeavingTheScreenWhileWaiting_CancelsTheAd()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            FakeRewardAdButton button = CreateButton();

            button.ShowRewardAd();
            button.gameObject.SetActive(false);
            rig.Rewards.FinishLoad();

            Assert.That(rig.Rewards.ShowCalls, Is.Zero);
            Assert.That(button.ShowsLoading, Is.False);
        }

        /// <summary>
        /// Tests that extra taps while an ad is on screen, on any button or straight from code, don't
        /// start another one.
        /// </summary>
        [Test, Order(13)]
        public void TapsWhileAnAdIsShowing_AreIgnored()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            FakeRewardAdButton first = CreateButton();
            FakeRewardAdButton second = CreateButton();

            first.ShowRewardAd();
            rig.Rewards.Ready = true; // even if the SDK already has another ad
            first.ShowRewardAd();
            second.ShowRewardAd();
            bool shownFromCode = rig.Rewards.ShowRewardAd(this);

            Assert.That(shownFromCode, Is.False);
            Assert.That(rig.Rewards.ShowCalls, Is.EqualTo(1));
            Assert.That(second.IsWaiting, Is.False);
        }

        /// <summary>
        /// Tests that watching a real ad clears earlier failed attempts, so they don't add up to a
        /// free reward later.
        /// </summary>
        [UnityTest, Order(14)]
        public IEnumerator WatchingAnAd_ClearsFailedAttempts()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            FakeRewardAdButton button = CreateButton(
                maxWaitSeconds: ShortWait,
                attemptsForFreeReward: 2
            );
            yield return TapAndWaitForTimeout(button);

            rig.Rewards.FinishLoad();
            button.ShowRewardAd();
            rig.Rewards.Reward();
            rig.Rewards.Close();
            yield return TapAndWaitForTimeout(button);

            Assert.That(button.Granted, Is.EqualTo(1), "only the watched ad should pay");
            Assert.That(button.GrantedWithoutAd, Is.Zero);
        }

        /// <summary>
        /// Tests that an error in one listener doesn't stop the others from hearing about a reward.
        /// </summary>
        [Test, Order(15)]
        public void BrokenListener_DoesNotBlockTheReward()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            rig.Rewards.AdRewarded += _ => throw new InvalidOperationException("bad listener");
            FakeRewardAdButton button = CreateButton();
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: bad listener");

            button.ShowRewardAd();
            rig.Rewards.Reward();

            Assert.That(button.Granted, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a failed load is retried without anyone asking, and that the next ad is
        /// requested as soon as one closes.
        /// </summary>
        [UnityTest, Order(16)]
        public IEnumerator Ads_AreReloadedAfterAFailureAndAfterClosing()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));

            rig.Rewards.FailLoad();
            yield return WaitFor(() => rig.Rewards.LoadCalls == 2, "the retry");

            rig.Rewards.FinishLoad();
            rig.Rewards.ShowRewardAd(this);
            rig.Rewards.Close();
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(3));
        }
    }
}
