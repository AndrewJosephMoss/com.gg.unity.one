using GG.Unity.Advertisement.Rewards;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// RewardAdFlow with a switch for being offline. Only for this sample: use RewardAdFlow in your
    /// game.
    /// </summary>
    public sealed class ShowcaseRewardAdFlow : RewardAdFlow
    {
        public bool SimulateOffline { get; set; }

        protected override bool IsInternetReachable() =>
            !SimulateOffline && base.IsInternetReachable();
    }
}
