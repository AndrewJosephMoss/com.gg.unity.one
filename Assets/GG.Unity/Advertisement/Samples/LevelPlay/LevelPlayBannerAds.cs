using System.Collections.Generic;
using GG.Unity.Serialization;
using Unity.Services.LevelPlay;
using UnityEngine;

namespace GG.Unity.Advertisement.LevelPlay
{
    public class LevelPlayBannerAds : BannerAds
    {
        public InterfaceRef<ILevelPlayBannerAdUnitIdProvider> bannerIdsProvider;

        [SerializeField, Tooltip("Optional placement name, used by LevelPlay for reporting only.")]
        private string placementName;

        private readonly Dictionary<Placement, LevelPlayBannerAd> ads =
            new Dictionary<Placement, LevelPlayBannerAd>();

        protected override bool LoadBanner(Placement placement)
        {
            // After a failed load the same object is loaded again, as LevelPlay requires.
            if (!ads.TryGetValue(placement, out LevelPlayBannerAd ad))
            {
                ad = Create(placement);
                if (ad == null)
                {
                    return false;
                }
                ads.Add(placement, ad);
            }

            ad.LoadAd();
            return true;
        }

        private LevelPlayBannerAd Create(Placement placement)
        {
            ILevelPlayBannerAdUnitIdProvider ids = bannerIdsProvider?.Ref;
            string adUnitId =
                placement == Placement.Top ? ids?.TopBannerAdUnitId : ids?.BottomBannerAdUnitId;

            if (string.IsNullOrWhiteSpace(adUnitId))
            {
                Debug.LogError(
                    $"{name}:{GetType().Name}: no {placement} banner ad unit ID for this platform, so that banner is off. Assign a LevelPlayIdsProvider and fill it in.",
                    this
                );
                return null;
            }

            var config = new LevelPlayBannerAd.Config.Builder()
                .SetSize(LevelPlayAdSize.BANNER)
                .SetPosition(
                    placement == Placement.Top
                        ? LevelPlayBannerPosition.TopCenter
                        : LevelPlayBannerPosition.BottomCenter
                )
                .SetDisplayOnLoad(false) // BannerAds shows it once loaded, if still needed
                .SetRespectSafeArea(true);

            if (!string.IsNullOrEmpty(placementName))
            {
                config.SetPlacementName(placementName);
            }

            var ad = new LevelPlayBannerAd(adUnitId, config.Build());
            ad.OnAdLoaded += _ =>
            {
                if (IsCurrent(placement, ad))
                {
                    NotifyLoadSucceeded(placement);
                }
            };
            ad.OnAdLoadFailed += _ =>
            {
                if (IsCurrent(placement, ad))
                {
                    NotifyLoadFailed(placement);
                }
            };
            ad.OnAdImpressionDataReady += LevelPlayRevenue.Report;
            return ad;
        }

        // A banner that was thrown away may still report back; its result must not be taken for
        // its replacement's.
        private bool IsCurrent(Placement placement, LevelPlayBannerAd ad) =>
            ads.TryGetValue(placement, out LevelPlayBannerAd current) && ReferenceEquals(current, ad);

        protected override void ShowBanner(Placement placement)
        {
            if (ads.TryGetValue(placement, out LevelPlayBannerAd ad))
            {
                ad.ShowAd();
                ad.ResumeAutoRefresh();
            }
        }

        protected override void HideBanner(Placement placement)
        {
            if (ads.TryGetValue(placement, out LevelPlayBannerAd ad))
            {
                ad.HideAd();
                ad.PauseAutoRefresh(); // hidden banners keep requesting ads otherwise
            }
        }

        protected override void DestroyBanner(Placement placement)
        {
            if (ads.TryGetValue(placement, out LevelPlayBannerAd ad))
            {
                ads.Remove(placement);
                ad.DestroyAd();
            }
        }
    }
}
