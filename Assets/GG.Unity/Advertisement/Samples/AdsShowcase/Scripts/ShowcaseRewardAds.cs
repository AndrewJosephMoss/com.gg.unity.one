using GG.Unity.Advertisement.LevelPlay;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// LevelPlay's rewarded ads with two switches for testing: being offline, and loading that
    /// fails, because LevelPlay's mock ads in the Editor never do. Only for this sample: use
    /// LevelPlayRewardAds in your game.
    /// </summary>
    public sealed class ShowcaseRewardAds : LevelPlayRewardAds
    {
        private bool simulateNoAds;

        public bool SimulateOffline { get; set; }

        public bool SimulateNoAds
        {
            get => simulateNoAds;
            set
            {
                if (simulateNoAds == value)
                {
                    return;
                }
                simulateNoAds = value;

                if (value)
                {
                    return;
                }

                if (IsReady)
                {
                    NotifyLoadSucceeded(); // an ad had loaded before, and was only hidden
                }
                else
                {
                    LoadRewardAd();
                }
            }
        }

        public override bool IsReady => !simulateNoAds && base.IsReady;

        protected override bool IsInternetReachable() =>
            !SimulateOffline && base.IsInternetReachable();

        protected override void LoadAd()
        {
            if (simulateNoAds)
            {
                NotifyLoadFailed();
            }
            else
            {
                base.LoadAd();
            }
        }
    }
}
