using System;

namespace GG.Unity.Advertisement.Rewards
{
    public enum RewardSource
    {
        /// <summary>The player watched an ad.</summary>
        Ad,

        /// <summary>No ad was available, and <see cref="FreeRewardPolicy"/> gave the reward.</summary>
        Free,
    }

    public enum RewardAdEnd
    {
        /// <summary>
        /// The ad was shown and closed. This says nothing about the reward, which the ad SDK may
        /// report before or after closing.
        /// </summary>
        AdClosed,

        /// <summary>No ad loaded in time, or it failed to show. Counts as a failed attempt.</summary>
        Unavailable,

        /// <summary>The device is offline. Doesn't count as a failed attempt.</summary>
        Offline,

        /// <summary>The ad SDK's own limit blocks this placement. Doesn't count as a failed attempt.</summary>
        Capped,

        /// <summary>The wait was given up before an ad was shown. Doesn't count as a failed attempt.</summary>
        Cancelled,
    }

    /// <summary>One request made through <see cref="RewardAdFlow.Request"/>.</summary>
    public sealed class RewardAdRequest
    {
        internal enum Stage
        {
            Waiting,
            Showing,
            Ended,
        }

        private readonly RewardAdFlow flow;

        internal readonly Action<RewardSource> OnReward;
        internal readonly Action<RewardAdEnd> OnEnded;
        internal Stage CurrentStage;
        internal bool AdRewardReceived;
        internal float WaitDeadline;

        internal RewardAdRequest(
            RewardAdFlow flow,
            string placementName,
            Action<RewardSource> onReward,
            Action<RewardAdEnd> onEnded
        )
        {
            this.flow = flow;
            PlacementName = placementName;
            OnReward = onReward;
            OnEnded = onEnded;
        }

        public string PlacementName { get; }

        /// <summary>True while no ad has been shown yet, e.g. to display a loading state.</summary>
        public bool IsWaiting => CurrentStage == Stage.Waiting;

        /// <summary>Gives up waiting for an ad. Does nothing once an ad is showing or the request has ended.</summary>
        public void Cancel()
        {
            if (IsWaiting)
            {
                flow.End(this, RewardAdEnd.Cancelled);
            }
        }
    }
}
