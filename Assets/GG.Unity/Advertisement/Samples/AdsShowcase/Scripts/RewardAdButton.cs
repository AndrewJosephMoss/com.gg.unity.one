using System;
using GG.Unity.Advertisement.Rewards;
using GG.Unity.UserInterface.Panels;
using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// A UI Toolkit button that shows a rewarded ad. It displays a spinner until the player is back
    /// in the game. Everything else (waiting for an ad, giving up, free rewards) is up to
    /// <see cref="RewardAdFlow"/>.
    /// </summary>
    [UxmlElement]
    public partial class RewardAdButton : LoadingButton
    {
        private RewardAdRequest request;

        public RewardAdButton()
        {
            clicked += Show;

            // Leaving the screen gives up the wait, so no ad pops up later. An ad that is already
            // showing isn't affected.
            RegisterCallback<DetachFromPanelEvent>(_ => request?.Cancel());
        }

        /// <summary>
        /// Give the reward here. Can be raised after the button's panel has closed, so don't touch
        /// the UI in it without checking.
        /// </summary>
        public event Action<RewardSource> Rewarded;

        /// <summary>The player is back in the game, with or without a reward.</summary>
        public event Action<RewardAdEnd> Ended;

        /// <summary>Optional. Exactly as in the LevelPlay dashboard.</summary>
        [UxmlAttribute]
        public string PlacementName { get; set; }

        private void Show()
        {
            RewardAdFlow flow = RewardAdFlow.Instance;
            if (flow == null)
            {
                Debug.LogWarning($"{name}: no RewardAdFlow found next to the AdsManager.");
                return;
            }

            if (flow.IsBusy)
            {
                return; // another button's ad is on its way
            }

            // First, because the request can end before Request returns.
            IsLoading = true;
            request = flow.Request(source => Rewarded?.Invoke(source), OnEnded, PlacementName);
        }

        private void OnEnded(RewardAdEnd end)
        {
            IsLoading = false;
            Ended?.Invoke(end);
        }
    }
}
