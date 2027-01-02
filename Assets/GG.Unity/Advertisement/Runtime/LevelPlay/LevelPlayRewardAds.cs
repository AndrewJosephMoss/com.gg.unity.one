using GG.Unity.Advertisement.Rewards;
using GG.Unity.Serialization;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace GG.Unity.Advertisement.LevelPlay
{
    public class LevelPlayRewardAds : RewardAds
    {
        public InterfaceRef<ILevelPlayRewardedAdUnitIdProvider> rewardAdIdsProvider;

        [
            SerializeField,
            Tooltip(
                "Lowest price to accept, in US dollars per 1000 impressions. 0 = no floor. A floor raises the average price but leaves more requests unfilled."
            )
        ]
        private double bidFloorUsd = 0.4;

        public override bool IsReady => rewardAd != null && rewardAd.IsAdReady();

        private LevelPlayRewardedAd rewardAd;

        protected override bool InitialiseProvider()
        {
            string adUnitId = rewardAdIdsProvider?.Ref?.RewardedAdUnitId;
            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                Debug.LogError(
                    $"{name}:{GetType().Name}: no rewarded ad unit ID for this platform, so rewarded ads are off. Assign a LevelPlayIdsProvider and fill it in.",
                    this
                );
                return false;
            }

            var config = new LevelPlayRewardedAd.Config.Builder();
            if (bidFloorUsd > 0)
            {
                config.SetBidFloor(bidFloorUsd);
            }
            rewardAd = new LevelPlayRewardedAd(adUnitId, config.Build());

            rewardAd.OnAdLoaded += HandleAdLoaded;
            rewardAd.OnAdLoadFailed += HandleAdLoadFailed;
            rewardAd.OnAdDisplayFailed += HandleAdDisplayFailed;
            rewardAd.OnAdClosed += HandleAdClosed;
            rewardAd.OnAdRewarded += HandleAdRewarded;
            rewardAd.OnAdImpressionDataReady += LevelPlayRevenue.Report;
            return true;
        }

        public override bool IsPlacementCapped(string placementName) =>
            LevelPlayRewardedAd.IsPlacementCapped(placementName);

        protected override void LoadAd() => rewardAd.LoadAd();

        protected override void ShowAd(string placementName) => rewardAd.ShowAd(placementName);

        private void HandleAdLoaded(LevelPlayAdInfo _) => NotifyLoadSucceeded();

        private void HandleAdLoadFailed(LevelPlayAdError _) => NotifyLoadFailed();

        private void HandleAdDisplayFailed(LevelPlayAdInfo _, LevelPlayAdError __) =>
            NotifyShowFailed();

        private void HandleAdClosed(LevelPlayAdInfo _) => NotifyAdClosed();

        private void HandleAdRewarded(LevelPlayAdInfo info, LevelPlayReward reward)
        {
            NotifyAdRewarded();
        }

        protected override void DisposeProvider()
        {
            if (rewardAd == null)
            {
                return;
            }

            rewardAd.OnAdLoaded -= HandleAdLoaded;
            rewardAd.OnAdLoadFailed -= HandleAdLoadFailed;
            rewardAd.OnAdDisplayFailed -= HandleAdDisplayFailed;
            rewardAd.OnAdClosed -= HandleAdClosed;
            rewardAd.OnAdRewarded -= HandleAdRewarded;
            rewardAd.OnAdImpressionDataReady -= LevelPlayRevenue.Report;
            rewardAd.DestroyAd();
            rewardAd = null;
        }
    }
}
