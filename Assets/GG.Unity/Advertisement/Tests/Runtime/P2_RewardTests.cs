// Claude written tests
// Priority 2 of 6: rewarded ads and free rewards. A failure here means players lose a reward they
// earned, or get rewards for free.
// Tests are listed most important first.

using System;
using System.Collections;
using GG.Unity.Advertisement.Rewards;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    public class P2_RewardTests : AdsTestBase
    {
        private static readonly DateTime Noon = new DateTime(2030, 5, 10, 12, 0, 0, DateTimeKind.Utc);

        private RewardLog log;
        private FreeRewardState state;

        [SetUp]
        public void CreateLogAndState()
        {
            log = new RewardLog();
            state = new FreeRewardState();
        }

        private AdsRig CreateRigWithLoadedAd()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            rig.Rewards.FinishLoad();
            return rig;
        }

        /// <summary>The ad never finishes loading, and requests give up almost at once.</summary>
        private AdsRig CreateRigWithoutAds()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            Fields.Set(rig.Rewards, "maxWaitSeconds", 0.05f);
            return rig;
        }

        private FreeRewardPolicy CreatePolicy(
            int attemptsRequired,
            int maxPerDay,
            Func<DateTime> utcNow = null
        ) => new FreeRewardPolicy(attemptsRequired, maxPerDay, change => change(state), utcNow);

        private RewardAdRequest Request(AdsRig rig, string placement = null) =>
            rig.Rewards.Request(log.OnReward, log.OnEnded, placement);

        private IEnumerator RequestAndWaitForTheEnd(AdsRig rig)
        {
            int before = log.Ends.Count;
            Assert.That(Request(rig), Is.Not.Null, "still busy with the last request");
            yield return WaitFor(() => log.Ends.Count > before, "the request to end");
        }

        /// <summary>
        /// Tests that watching an ad pays out exactly once, even if the SDK reports the reward
        /// twice.
        /// </summary>
        [Test, Order(1)]
        public void WatchingAnAd_PaysOutExactlyOnce()
        {
            AdsRig rig = CreateRigWithLoadedAd();

            Request(rig);
            Assert.That(log.FromAds, Is.Zero, "paid out before the ad was watched");
            rig.Rewards.Reward();
            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(log.FromAds, Is.EqualTo(1));
            Assert.That(log.Free, Is.Zero);
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.AdClosed }));
        }

        /// <summary>
        /// Tests that the reward still arrives when the SDK reports it after the ad has closed.
        /// </summary>
        [Test, Order(2)]
        public void RewardReportedAfterClosing_StillPaysOut()
        {
            AdsRig rig = CreateRigWithLoadedAd();

            Request(rig);
            rig.Rewards.Close();
            rig.Rewards.Reward();

            Assert.That(log.FromAds, Is.EqualTo(1));
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.AdClosed }));
        }

        /// <summary>
        /// Tests that closing the ad early pays nothing.
        /// </summary>
        [Test, Order(3)]
        public void ClosingTheAdEarly_PaysNothing()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 1, maxPerDay: 0);

            Request(rig);
            rig.Rewards.Close();

            Assert.That(log.FromAds + log.Free, Is.Zero);
        }

        /// <summary>
        /// Tests that a second request while the first is waiting is refused. It used to time out
        /// behind the first one's ad, which could pay out a free reward although ads were working.
        /// </summary>
        [UnityTest, Order(4)]
        public IEnumerator SecondRequestWhileOneIsWaiting_IsRefused()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            Fields.Set(rig.Rewards, "maxWaitSeconds", 0.3f);
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 1, maxPerDay: 0);
            var second = new RewardLog();

            Request(rig);
            RewardAdRequest refused = rig.Rewards.Request(second.OnReward, second.OnEnded);
            rig.Rewards.FinishLoad();
            yield return WaitForThingsToSettle();
            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(refused, Is.Null);
            Assert.That(second.FromAds + second.Free, Is.Zero);
            Assert.That(second.Ends, Is.Empty);
            Assert.That(log.FromAds, Is.EqualTo(1));
            Assert.That(rig.Rewards.ShowCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that the reward still arrives if the screen that asked for it closes while the ad
        /// is playing. Cancelling must only affect a request that is still waiting.
        /// </summary>
        [Test, Order(5)]
        public void CancellingDuringTheAd_StillPaysOut()
        {
            AdsRig rig = CreateRigWithLoadedAd();

            RewardAdRequest request = Request(rig);
            request.Cancel();
            rig.Rewards.Reward();
            rig.Rewards.Close();

            Assert.That(log.FromAds, Is.EqualTo(1));
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.AdClosed }));
        }

        /// <summary>
        /// Tests the daily limit on free rewards, that it is lifted the next day, and that setting
        /// the clock back and forth doesn't lift it.
        /// </summary>
        [Test, Order(6)]
        public void FreeRewards_AreLimitedPerDay()
        {
            DateTime now = Noon;
            FreeRewardPolicy policy = CreatePolicy(1, maxPerDay: 2, utcNow: () => now);

            Assert.That(CountGranted(policy, attempts: 5), Is.EqualTo(2), "first day");

            now = Noon.AddDays(-1);
            Assert.That(CountGranted(policy, attempts: 5), Is.Zero, "clock set back");
            now = Noon;
            Assert.That(CountGranted(policy, attempts: 5), Is.Zero, "clock set right again");

            now = Noon.AddDays(1);
            Assert.That(CountGranted(policy, attempts: 5), Is.EqualTo(2), "next day");
        }

        private static int CountGranted(FreeRewardPolicy policy, int attempts)
        {
            int granted = 0;
            for (int i = 0; i < attempts; i++)
            {
                if (policy.RecordFailedAttempt())
                {
                    granted++;
                }
            }
            return granted;
        }

        /// <summary>
        /// Tests that a free reward needs the configured number of failed requests, and that the
        /// count starts again afterwards.
        /// </summary>
        [UnityTest, Order(7)]
        public IEnumerator FreeReward_NeedsTheConfiguredNumberOfFailures()
        {
            AdsRig rig = CreateRigWithoutAds();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 3, maxPerDay: 0);

            yield return RequestAndWaitForTheEnd(rig);
            yield return RequestAndWaitForTheEnd(rig);
            Assert.That(log.Free, Is.Zero);

            yield return RequestAndWaitForTheEnd(rig);
            Assert.That(log.Free, Is.EqualTo(1));

            yield return RequestAndWaitForTheEnd(rig);
            Assert.That(log.Free, Is.EqualTo(1), "the count did not start again");
            Assert.That(log.Ends, Is.All.EqualTo(RewardAdEnd.Unavailable));
        }

        /// <summary>
        /// Tests that a free reward is counted before it is given, so closing the app at that
        /// moment can't be used to get around the limit.
        /// </summary>
        [UnityTest, Order(8)]
        public IEnumerator FreeReward_IsCountedBeforeItIsGiven()
        {
            AdsRig rig = CreateRigWithoutAds();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 1, maxPerDay: 3);
            int countWhenGiven = -1;

            rig.Rewards.Request(_ => countWhenGiven = state.grantedToday);
            yield return WaitFor(() => !rig.Rewards.IsBusy, "the request to end");

            Assert.That(countWhenGiven, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that nothing is ever free when no policy is set, which is the default.
        /// </summary>
        [UnityTest, Order(9)]
        public IEnumerator WithoutAPolicy_NothingIsFree()
        {
            AdsRig rig = CreateRigWithoutAds();

            for (int i = 0; i < 5; i++)
            {
                yield return RequestAndWaitForTheEnd(rig);
            }

            Assert.That(log.FromAds + log.Free, Is.Zero);
        }

        /// <summary>
        /// Tests that a request while offline, or on a placement capped in the ad dashboard, ends
        /// at once without an ad and doesn't count towards a free reward.
        /// </summary>
        [Order(10)]
        [TestCase(false, false, RewardAdEnd.Offline)]
        [TestCase(true, true, RewardAdEnd.Capped)]
        public void OfflineAndCappedRequests_AreNotCounted(
            bool online,
            bool capped,
            RewardAdEnd expected
        )
        {
            AdsRig rig = CreateRigWithLoadedAd();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 1, maxPerDay: 0);
            rig.Rewards.Online = online;
            rig.Rewards.PlacementCapped = capped;

            Request(rig, "shop");

            Assert.That(log.Ends, Is.EqualTo(new[] { expected }));
            Assert.That(log.Free, Is.Zero);
            Assert.That(state.failedAttempts, Is.Zero);
            Assert.That(rig.Rewards.ShowCalls, Is.Zero);
            Assert.That(rig.Rewards.IsBusy, Is.False);
        }

        /// <summary>
        /// Tests that a failed show, whether reported by the SDK or thrown by it, ends the request
        /// as a failed attempt, and that the next ad can still be shown.
        /// </summary>
        [Order(11)]
        [TestCase(true)]
        [TestCase(false)]
        public void FailedShow_EndsTheRequestAndTheNextAdWorks(bool sdkThrows)
        {
            AdsRig rig = CreateRigWithLoadedAd();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 5, maxPerDay: 0);
            if (sdkThrows)
            {
                rig.Rewards.ThrowOnShow = new InvalidOperationException("cannot show");
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: cannot show");
            }

            Request(rig);
            if (!sdkThrows)
            {
                rig.Rewards.FailShow();
            }
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.Unavailable }));
            Assert.That(state.failedAttempts, Is.EqualTo(1));

            rig.Rewards.ThrowOnShow = null;
            rig.Rewards.FinishLoad();
            Request(rig);
            rig.Rewards.Reward();

            Assert.That(log.FromAds, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a request made before an ad is ready plays it as soon as it has loaded, with
        /// the right placement.
        /// </summary>
        [Test, Order(12)]
        public void RequestBeforeTheAdIsReady_ShowsItOnceLoaded()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();

            RewardAdRequest request = Request(rig, "shop");
            Assert.That(request.IsWaiting, Is.True);
            Assert.That(rig.Rewards.ShowCalls, Is.Zero);

            rig.Rewards.FinishLoad();

            Assert.That(request.IsWaiting, Is.False);
            Assert.That(rig.Rewards.ShowCalls, Is.EqualTo(1));
            Assert.That(rig.Rewards.LastPlacement, Is.EqualTo("shop"));
        }

        /// <summary>
        /// Tests that no ad pops up later if the player left the screen while waiting, and that the
        /// next request is possible.
        /// </summary>
        [Test, Order(13)]
        public void CancellingWhileWaiting_ShowsNoAd()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 1, maxPerDay: 0);

            Request(rig).Cancel();
            rig.Rewards.FinishLoad();

            Assert.That(rig.Rewards.ShowCalls, Is.Zero);
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.Cancelled }));
            Assert.That(log.Free, Is.Zero);
            Assert.That(rig.Rewards.IsBusy, Is.False);
        }

        /// <summary>
        /// Tests that an ad that was really shown clears earlier failures, whether the player
        /// watched it to the end or not.
        /// </summary>
        [Order(14)]
        [TestCase(true)]
        [TestCase(false)]
        public void ShowingAnAd_ClearsFailedAttempts(bool watchedToTheEnd)
        {
            AdsRig rig = CreateRigWithLoadedAd();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 3, maxPerDay: 0);
            state.failedAttempts = 2;

            Request(rig);
            if (watchedToTheEnd)
            {
                rig.Rewards.Reward();
            }
            rig.Rewards.Close();

            Assert.That(state.failedAttempts, Is.Zero);
        }

        /// <summary>
        /// Tests that an error in the game's reward code doesn't block later requests.
        /// </summary>
        [Test, Order(15)]
        public void ErrorInTheRewardCallback_DoesNotBlockLaterRequests()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: bad reward code");

            rig.Rewards.Request(
                _ => throw new InvalidOperationException("bad reward code"),
                log.OnEnded
            );
            rig.Rewards.Reward();
            rig.Rewards.Close();
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.AdClosed }));

            rig.Rewards.FinishLoad();
            Request(rig);
            rig.Rewards.Reward();
            Assert.That(log.FromAds, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a free reward that couldn't be saved, for example because the save slot was
        /// closed, isn't given, and that the request still ends.
        /// </summary>
        [UnityTest, Order(16)]
        public IEnumerator FreeRewardThatCannotBeSaved_IsNotGiven()
        {
            AdsRig rig = CreateRigWithoutAds();
            rig.Rewards.FreeRewards = new FreeRewardPolicy(
                1,
                0,
                _ => throw new InvalidOperationException("save is closed")
            );
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: save is closed");

            yield return RequestAndWaitForTheEnd(rig);

            Assert.That(log.Free, Is.Zero);
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.Unavailable }));
        }

        /// <summary>
        /// Tests that a request while another one's ad is on screen is refused, even if the SDK
        /// already has the next ad.
        /// </summary>
        [Test, Order(17)]
        public void RequestDuringAnAd_IsRefused()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            var second = new RewardLog();

            Request(rig);
            rig.Rewards.Ready = true;

            Assert.That(rig.Rewards.IsBusy, Is.True);
            Assert.That(rig.Rewards.Request(second.OnReward, second.OnEnded), Is.Null);
            Assert.That(rig.Rewards.ShowCalls, Is.EqualTo(1));
            Assert.That(second.Ends, Is.Empty);
        }

        /// <summary>
        /// Tests that a late reward goes to the request whose ad was watched, not to the next one,
        /// which is already waiting.
        /// </summary>
        [Test, Order(18)]
        public void LateReward_GoesToTheRequestWhoseAdWasWatched()
        {
            AdsRig rig = CreateRigWithLoadedAd();
            var second = new RewardLog();

            Request(rig);
            rig.Rewards.Close();
            rig.Rewards.Request(second.OnReward, second.OnEnded);
            rig.Rewards.Reward();
            Assert.That(log.FromAds, Is.EqualTo(1));
            Assert.That(second.FromAds, Is.Zero);

            rig.Rewards.FinishLoad();
            rig.Rewards.Reward();
            Assert.That(log.FromAds, Is.EqualTo(1));
            Assert.That(second.FromAds, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a failed load is retried without anyone asking, and that the next ad is
        /// requested as soon as one closes.
        /// </summary>
        [UnityTest, Order(19)]
        public IEnumerator Ads_AreReloadedAfterAFailureAndAfterClosing()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(1));

            rig.Rewards.FailLoad();
            yield return WaitFor(() => rig.Rewards.LoadCalls == 2, "the retry");

            rig.Rewards.FinishLoad();
            Request(rig);
            rig.Rewards.Close();
            Assert.That(rig.Rewards.LoadCalls, Is.EqualTo(3));
        }

        /// <summary>
        /// Tests that game code can find the rewarded ads through the current AdsManager, and gets
        /// null in a scene without ads.
        /// </summary>
        [Test, Order(20)]
        public void Instance_IsTheOneOnTheCurrentAdsManager()
        {
            Assert.That(RewardAds.Instance == null, Is.True);

            AdsRig rig = CreateRig().Activate();

            Assert.That(RewardAds.Instance, Is.SameAs(rig.Rewards));
        }

        /// <summary>
        /// Tests that an SDK reporting the same close twice doesn't end the next request.
        /// </summary>
        [Test, Order(21)]
        public void RepeatedClose_DoesNotEndTheNextRequest()
        {
            AdsRig rig = CreateRigWithLoadedAd();

            Request(rig);
            rig.Rewards.Close();
            RewardAdRequest next = Request(rig);
            rig.Rewards.Close();

            Assert.That(next.IsWaiting, Is.True);
            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.AdClosed }));
        }

        /// <summary>
        /// Tests that an ad that loads the moment it is requested is shown. The request used to
        /// miss it, time out, and count as a failed attempt.
        /// </summary>
        [Test, Order(22)]
        public void AdThatLoadsAtOnce_IsShown()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            rig.Rewards.FailLoad();
            rig.Rewards.LoadsAtOnce = true;

            Request(rig);

            Assert.That(rig.Rewards.ShowCalls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that cancelling from the free reward callback, as a button does when the reward
        /// closes its screen, doesn't end the request twice.
        /// </summary>
        [UnityTest, Order(23)]
        public IEnumerator CancellingInTheFreeRewardCallback_EndsTheRequestOnce()
        {
            AdsRig rig = CreateRigWithoutAds();
            rig.Rewards.FreeRewards = CreatePolicy(attemptsRequired: 1, maxPerDay: 0);
            RewardAdRequest request = null;

            request = rig.Rewards.Request(_ => request.Cancel(), log.OnEnded);
            yield return WaitFor(() => !rig.Rewards.IsBusy, "the request to end");

            Assert.That(log.Ends, Is.EqualTo(new[] { RewardAdEnd.Unavailable }));
        }
    }
}
