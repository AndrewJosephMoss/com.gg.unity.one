using System.Threading.Tasks;
using GG.Unity.Advertisement.Ump;
using GG.Unity.UserInterface.Panels;
using UnityEngine.UIElements;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>One button for each feature. Each section below is a complete example of using it.</summary>
    public sealed class AdsHomeController : ShowcaseController
    {
        private readonly AdsHomeDefinition panels;

        private readonly BannerAdOpportunity topBanner = new BannerAdOpportunity(
            BannerAds.Placement.Top
        );
        private readonly BannerAdOpportunity bottomBanner = new BannerAdOpportunity(
            BannerAds.Placement.Bottom
        );
        private bool wantsTopBanner;
        private bool wantsBottomBanner = true;

        private string status = "Tap a button to try something.";

        public AdsHomeController(AdsHomeDefinition panels)
            : base(panels.Toast) => this.panels = panels;

        private static ShowcaseRewardAds RewardAds => (ShowcaseRewardAds)AdsManager.Instance.RewardAds;

        private static ShowcaseRewardAdFlow RewardFlow =>
            AdsManager.Instance.GetComponent<ShowcaseRewardAdFlow>();

        private static UmpConsentFlow Consent =>
            AdsManager.Instance.GetComponent<UmpConsentFlow>();

        protected override void Bind()
        {
            BindRewardButton("reward", coins: 50);
            Root.Q<LoadingButton>("level").OnClickAsync(() => FinishLevel(ignoreGap: false));
            Root.Q<LoadingButton>("boss").OnClickAsync(() => FinishLevel(ignoreGap: true));
            OnClick("top-banner", ToggleTopBanner);
            OnClick("bottom-banner", ToggleBottomBanner);
            OnClick("shop", OpenShop);
            OnClick("privacy", () => Consent.ShowPrivacyOptions());
            OnClick("no-ads", ToggleNoAds);
            OnClick("offline", ToggleOffline);
            OnClick("forget-consent", () => Consent.ResetForTesting());
            OnClick("forget-free", () => Args.ForgetFreeRewards());

            Refresh();
        }

        protected override void OnOpened()
        {
            Args.Changed += Refresh;
            Consent.Updated += Refresh;
            UpdateBanners(visible: true);

            // For players who were offline at launch: a good moment to ask again. Does nothing if ads
            // are allowed already, or if the first attempt is still running.
            Consent.ResolveConsent();
        }

        protected override void OnClosed()
        {
            Args.Changed -= Refresh;
            if (AdsManager.Instance != null)
            {
                Consent.Updated -= Refresh;
            }
            UpdateBanners(visible: false);
        }

        // ---- Interstitials ----

        /// <summary>
        /// The next level starts after the ad, or straight away if there is none. LoadingButton makes
        /// sure that a second press can't finish the level twice.
        /// </summary>
        private async Task FinishLevel(bool ignoreGap)
        {
            bool shown = await ShowInterstitial(ignoreGap);

            Args.FinishLevel();
            ShowStatus(
                shown ? $"Level {Args.Level}, after an ad."
                : ignoreGap ? $"Level {Args.Level}. No ad was ready."
                : $"Level {Args.Level}. No ad: none was ready, or the last one was too recent."
            );
        }

        private static async Task<bool> ShowInterstitial(bool ignoreGap)
        {
            AdsManager ads = AdsManager.Instance;
            var outcome = new TaskCompletionSource<bool>();
            void OnClosed() => outcome.TrySetResult(true);
            void OnFailed() => outcome.TrySetResult(false);

            // Before showing, because the outcome can come before TryShowInterstitialAd returns.
            ads.InterstitialAds.AdClosed += OnClosed;
            ads.InterstitialAds.ShowFailed += OnFailed;
            try
            {
                return ads.InterstitialAdsController.TryShowInterstitialAd(ignoreGap)
                    && await outcome.Task;
            }
            finally
            {
                ads.InterstitialAds.AdClosed -= OnClosed;
                ads.InterstitialAds.ShowFailed -= OnFailed;
            }
        }

        // ---- Banners ----

        private void ToggleTopBanner()
        {
            wantsTopBanner = !wantsTopBanner;
            UpdateBanners(visible: true);
            Refresh();
        }

        private void ToggleBottomBanner()
        {
            wantsBottomBanner = !wantsBottomBanner;
            UpdateBanners(visible: true);
            Refresh();
        }

        /// <summary>
        /// Says where this screen has room for a banner. BannerAds does the rest: it loads one, shows
        /// it when it's ready, and hides it when no screen wants it any more.
        /// </summary>
        private void UpdateBanners(bool visible)
        {
            Declare(topBanner, visible && wantsTopBanner);
            Declare(bottomBanner, visible && wantsBottomBanner);
        }

        private static void Declare(BannerAdOpportunity opportunity, bool wanted)
        {
            if (wanted)
            {
                opportunity.DeclareOpportunity();
            }
            else
            {
                opportunity.RescindOpportunity();
            }
        }

        /// <summary>The shop has no banners. This screen stays open beneath it, so it hides its own.</summary>
        private void OpenShop()
        {
            Panel shop = Service.Open(panels.Shop, Args);
            if (shop == null)
            {
                return; // the reason has been logged
            }

            UpdateBanners(visible: false);
            shop.Closed += _ => UpdateBanners(visible: Panel.IsOpen);
        }

        // ---- Testing ----

        private void ToggleNoAds()
        {
            RewardAds.SimulateNoAds = !RewardAds.SimulateNoAds;
            ShowStatus(
                RewardAds.SimulateNoAds
                    ? $"Now try for a reward {ShowcaseGame.AttemptsForFreeReward} times."
                    : "Rewarded ads can load again."
            );
            Refresh();
        }

        private void ToggleOffline()
        {
            RewardFlow.SimulateOffline = !RewardFlow.SimulateOffline;
            Refresh();
        }

        // ---- Display ----

        private void ShowStatus(string text)
        {
            status = text;
            Root.Q<Label>("status").text = text;
        }

        private void Refresh()
        {
            Root.Q<Label>("status").text = status; // again, in case the UI reloaded
            Root.Q<Label>("free").text =
                $"Failed attempts: {Args.FailedAttempts} of {ShowcaseGame.AttemptsForFreeReward}. "
                + $"Free rewards today: {Args.FreeRewardsToday} of {ShowcaseGame.MaxFreeRewardsPerDay}.";

            // Players must be able to change their choice where UMP says so, e.g. in Europe.
            Root.Q("privacy-section").style.display = Consent.NeedsPrivacyButton
                ? DisplayStyle.Flex
                : DisplayStyle.None;

            SetSwitch("top-banner", "Top banner", wantsTopBanner);
            SetSwitch("bottom-banner", "Bottom banner", wantsBottomBanner);
            SetSwitch("no-ads", "Pretend no rewarded ad loads", RewardAds.SimulateNoAds);
            SetSwitch("offline", "Pretend to be offline", RewardFlow.SimulateOffline);
        }

        private void SetSwitch(string buttonName, string label, bool on)
        {
            var button = Root.Q<Button>(buttonName);
            button.text = $"{label}: {(on ? "on" : "off")}";
            button.EnableInClassList("gg-button--primary", on);
        }
    }
}
