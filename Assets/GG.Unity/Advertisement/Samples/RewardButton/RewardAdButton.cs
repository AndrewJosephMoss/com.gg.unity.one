using GG.Unity.Advertisement.Rewards;
using UnityEngine;
using UnityEngine.Events;

namespace GG.Unity.Advertisement.Samples
{
    /// <summary>
    /// Connects any UI button to <see cref="RewardAdFlow"/>. Only handles display: the waiting,
    /// the free rewards and the saving all happen elsewhere.
    ///
    /// Call <see cref="ShowRewardAd"/> from your button. Use <see cref="LoadingChanged"/> to show a
    /// spinner, or override <see cref="SetAdLoadingState"/>.
    /// </summary>
    public class RewardAdButton : MonoBehaviour
    {
        [Tooltip("Give the reward here. Can be raised after this button's screen has closed.")]
        public UnityEvent RewardGranted;

        [Tooltip("Raised after RewardGranted if the reward was free because no ad was available.")]
        public UnityEvent RewardGrantedDueToFailedAttempts;
        public UnityEvent InternetAvailabilityNotDetected;

        [Tooltip("No ad could be shown, and there was no free reward either.")]
        public UnityEvent AdFailed;
        public UnityEvent<bool> LoadingChanged;

        [SerializeField, Tooltip("Optional placement name, exactly as in the ad SDK's dashboard.")]
        private string placementName;

        private RewardAdRequest request;

        public void ShowRewardAd()
        {
            RewardAdFlow flow = RewardAdFlow.Instance;
            if (flow == null)
            {
                Debug.LogWarning($"{name}: no RewardAdFlow found next to the AdsManager.", this);
                return;
            }

            if (flow.IsBusy)
            {
                return;
            }

            bool gotFreeReward = false;
            SetAdLoadingState(true);
            request = flow.Request(
                source =>
                {
                    RewardGranted?.Invoke();
                    if (source == RewardSource.Free)
                    {
                        gotFreeReward = true;
                        RewardGrantedDueToFailedAttempts?.Invoke();
                    }
                },
                end => OnEnded(end, gotFreeReward),
                placementName
            );
        }

        /// <summary>Leaving the screen gives up the wait, so no ad pops up later.</summary>
        protected virtual void OnDisable() => request?.Cancel();

        protected virtual void SetAdLoadingState(bool isLoading) =>
            LoadingChanged?.Invoke(isLoading);

        private void OnEnded(RewardAdEnd end, bool gotFreeReward)
        {
            if (this == null)
            {
                return; // destroyed while the ad was showing
            }

            SetAdLoadingState(false);
            if (end == RewardAdEnd.Offline)
            {
                InternetAvailabilityNotDetected?.Invoke();
            }
            else if (end == RewardAdEnd.Capped || (end == RewardAdEnd.Unavailable && !gotFreeReward))
            {
                AdFailed?.Invoke();
            }
        }
    }
}
