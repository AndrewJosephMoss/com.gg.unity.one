using GG.Unity.Advertisement.Interstitials;
using GG.Unity.Advertisement.Rewards;
using GG.Unity.UserInterface.Panels;
using UnityEngine.UIElements;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>Shows what the ads are doing.</summary>
    public sealed class AdsHudController : PanelController<ShowcaseGame>
    {
        private bool initialisationFailed;

        protected override void Bind()
        {
            // Not everything here has an event, and it's only for display, so just look twice a second.
            Root.schedule.Execute(Refresh).Every(500);
            Refresh();
        }

        protected override void OnOpened()
        {
            Args.Changed += Refresh;
            AdsManager.Instance.Initialisation.InitialisationFailed.AddListener(OnFailed);
        }

        protected override void OnClosed()
        {
            Args.Changed -= Refresh;
            AdsManager ads = AdsManager.Instance;
            if (ads != null)
            {
                ads.Initialisation.InitialisationFailed.RemoveListener(OnFailed);
            }
        }

        private void OnFailed(AdvertisementInitialisation _) => initialisationFailed = true;

        private void Refresh()
        {
            AdsManager ads = AdsManager.Instance;
            if (ads == null)
            {
                return;
            }

            Root.Q<Label>("level").text = $"Level {Args.Level}";
            Root.Q<Label>("coins").text = $"{Args.Coins} coins";
            Root.Q<Label>("ads").text = DescribeSdk(ads);
            Root.Q<Label>("formats").text =
                $"Rewarded: {DescribeAd(RewardAds.Instance.IsReady)}   "
                + $"Interstitial: {DescribeAd(InterstitialAds.Instance.IsReady)}";
            Root.Q<Label>("revenue").text = Args.LastRevenue is AdRevenue revenue
                ? $"Last ad: {revenue.Format}, {revenue.Network}, ${revenue.RevenueUsd ?? 0:0.0000}"
                : "Last ad: none yet";
        }

        private string DescribeSdk(AdsManager ads)
        {
#if !UNITY_ANDROID && !UNITY_IOS
            return "Ads are off: set the build target to Android or iOS";
#else
            var consent = ads.GetComponent<ConsentFlow>();
            string kind =
                consent.IsBusy ? "asking for consent"
                : !consent.CanRequestAds ? "not allowed"
                : ads.Initialisation.Privacy.IsPersonalised ? "personalised"
                : "non-personalised";
            string sdk =
                !ads.Initialisation.HasStarted ? "waiting"
                : ads.Initialisation.IsInitialised ? "ready"
                : initialisationFailed ? "failed to start, see the Console"
                : "starting";
            return $"Ads: {kind}   LevelPlay: {sdk}";
#endif
        }

        private static string DescribeAd(bool isReady) => isReady ? "ready" : "not ready";
    }
}
