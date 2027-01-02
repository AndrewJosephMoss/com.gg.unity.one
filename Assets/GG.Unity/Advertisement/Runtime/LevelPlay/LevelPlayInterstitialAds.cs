using GG.Unity.Advertisement.Interstitials;
using GG.Unity.Serialization;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace GG.Unity.Advertisement.LevelPlay
{
    public class LevelPlayInterstitialAds : InterstitialAds
    {
        public InterfaceRef<ILevelPlayInterstitialAdUnitIdProvider> interstitialIdsProvider;

        [
            SerializeField,
            Tooltip(
                "Lowest price to accept, in US dollars per 1000 impressions. 0 = no floor. A floor raises the average price but leaves more requests unfilled."
            )
        ]
        private double bidFloorUsd = 0.4;

        public override bool IsReady => interstitialAd != null && interstitialAd.IsAdReady();

        private LevelPlayInterstitialAd interstitialAd;

        protected override bool InitialiseProvider()
        {
            string adUnitId = interstitialIdsProvider?.Ref?.InterstitialAdUnitId;
            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                Debug.LogError(
                    $"{name}:{GetType().Name}: no interstitial ad unit ID for this platform, so interstitial ads are off. Assign a LevelPlayIdsProvider and fill it in.",
                    this
                );
                return false;
            }

            var config = new LevelPlayInterstitialAd.Config.Builder();
            if (bidFloorUsd > 0)
            {
                config.SetBidFloor(bidFloorUsd);
            }
            interstitialAd = new LevelPlayInterstitialAd(adUnitId, config.Build());

            interstitialAd.OnAdLoaded += HandleAdLoaded;
            interstitialAd.OnAdLoadFailed += HandleAdLoadFailed;
            interstitialAd.OnAdDisplayFailed += HandleAdDisplayFailed;
            interstitialAd.OnAdClosed += HandleAdClosed;
            interstitialAd.OnAdDisplayed += HandleAdDisplayed;
            interstitialAd.OnAdImpressionDataReady += LevelPlayRevenue.Report;
            return true;
        }

        protected override void LoadAd() => interstitialAd.LoadAd();

        protected override void ShowAd(string placementName) =>
            interstitialAd.ShowAd(placementName);

        private void HandleAdLoaded(LevelPlayAdInfo _) => NotifyLoadSucceeded();

        private void HandleAdLoadFailed(LevelPlayAdError _) => NotifyLoadFailed();

        private void HandleAdDisplayFailed(LevelPlayAdInfo _, LevelPlayAdError __) =>
            NotifyShowFailed();

        private void HandleAdClosed(LevelPlayAdInfo _) => NotifyAdClosed();

        private void HandleAdDisplayed(LevelPlayAdInfo _) => NotifyAdDisplayed();

        protected override void DisposeProvider()
        {
            if (interstitialAd == null)
            {
                return;
            }

            interstitialAd.OnAdLoaded -= HandleAdLoaded;
            interstitialAd.OnAdLoadFailed -= HandleAdLoadFailed;
            interstitialAd.OnAdDisplayFailed -= HandleAdDisplayFailed;
            interstitialAd.OnAdClosed -= HandleAdClosed;
            interstitialAd.OnAdDisplayed -= HandleAdDisplayed;
            interstitialAd.OnAdImpressionDataReady -= LevelPlayRevenue.Report;
            interstitialAd.DestroyAd();
            interstitialAd = null;
        }
    }
}
