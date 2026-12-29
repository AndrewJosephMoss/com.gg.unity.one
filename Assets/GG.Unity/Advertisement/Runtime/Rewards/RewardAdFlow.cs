using System;
using UnityEngine;

namespace GG.Unity.Advertisement.Rewards
{
    /// <summary>
    /// Shows a rewarded ad and reports the reward: waits for an ad if none is ready, gives up
    /// after a while, and optionally gives a free reward after repeated failures.
    ///
    /// Belongs on the same object as <see cref="AdsManager"/>. It outlives scenes and buttons, so
    /// a reward still arrives after the screen that asked for it has closed. Handles one request
    /// at a time.
    /// </summary>
    [RequireComponent(typeof(AdsManager))]
    public class RewardAdFlow : MonoBehaviour
    {
        [SerializeField, Min(0), Tooltip("How long to wait for an ad to load before giving up.")]
        private float maxWaitSeconds = 10f;

        private RewardAds subscribedAds;
        private RewardAdRequest current;

        /// <summary>The flow on the current <see cref="AdsManager"/>, or null.</summary>
        public static RewardAdFlow Instance
        {
            get
            {
                AdsManager manager = AdsManager.Instance;
                return manager != null ? manager.GetComponent<RewardAdFlow>() : null;
            }
        }

        /// <summary>
        /// Gives free rewards when no ad is available. Null (the default) = never. Set this once
        /// your save data has loaded.
        /// </summary>
        public FreeRewardPolicy FreeRewards { get; set; }

        /// <summary>True while a request is running or any other rewarded ad is on screen.</summary>
        public bool IsBusy => current != null || (subscribedAds != null && subscribedAds.IsShowing);

        private void Awake() => TrySubscribe();

        private void OnDisable() => current?.Cancel();

        private void OnDestroy()
        {
            // Compare the reference, not Unity's "destroyed" null: the C# events still exist.
            if (ReferenceEquals(subscribedAds, null))
            {
                return;
            }

            subscribedAds.AdLoaded -= OnAdLoaded;
            subscribedAds.ShowFailed -= OnShowFailed;
            subscribedAds.AdRewarded -= OnAdRewarded;
            subscribedAds.AdClosed -= OnAdClosed;
        }

        private void Update()
        {
            if (current == null || !current.IsWaiting)
            {
                return;
            }

            if (Time.realtimeSinceStartup >= current.WaitDeadline)
            {
                Fail(current);
            }
        }

        /// <summary>
        /// Shows a rewarded ad, or waits for one to load and then shows it.
        /// Returns null, and calls nothing, if <see cref="IsBusy"/>.
        /// </summary>
        /// <param name="onReward">Give the reward here. Called at most once. It can come after
        /// onEnded, and after the calling screen has closed, so it shouldn't depend on that
        /// screen still existing.</param>
        /// <param name="onEnded">Called once when the player is back in the game, e.g. to remove a
        /// loading state. Can be called before this method returns.</param>
        /// <param name="placementName">Optional, exactly as in the ad SDK's dashboard.</param>
        public RewardAdRequest Request(
            Action<RewardSource> onReward,
            Action<RewardAdEnd> onEnded = null,
            string placementName = null
        )
        {
            if (onReward == null)
            {
                throw new ArgumentNullException(nameof(onReward));
            }

            if (IsBusy)
            {
                return null;
            }

            var request = new RewardAdRequest(this, placementName, onReward, onEnded)
            {
                WaitDeadline = Time.realtimeSinceStartup + maxWaitSeconds,
            };
            current = request;

            // Never show an ad whose reward we couldn't hear about.
            if (!isActiveAndEnabled || !TrySubscribe())
            {
                Debug.LogWarning(
                    $"{name}:{GetType().Name} is disabled or its AdsManager has no RewardAds, so no ad can be shown.",
                    this
                );
                End(request, RewardAdEnd.Cancelled);
            }
            else if (
                !string.IsNullOrEmpty(placementName)
                && subscribedAds.IsPlacementCapped(placementName)
            )
            {
                End(request, RewardAdEnd.Capped);
            }
            else if (!IsInternetReachable())
            {
                End(request, RewardAdEnd.Offline);
            }
            else
            {
                TryShow(request);
            }
            return request;
        }

        protected virtual bool IsInternetReachable() =>
            Application.internetReachability != NetworkReachability.NotReachable;

        private bool TrySubscribe()
        {
            if (subscribedAds != null)
            {
                return true;
            }

            RewardAds ads = GetComponent<AdsManager>().RewardAds;
            if (ads == null)
            {
                return false;
            }

            subscribedAds = ads;
            ads.AdLoaded += OnAdLoaded;
            ads.ShowFailed += OnShowFailed;
            ads.AdRewarded += OnAdRewarded;
            ads.AdClosed += OnAdClosed;
            return true;
        }

        private void TryShow(RewardAdRequest request)
        {
            // Set first: the ad SDK can report the outcome before ShowRewardAd returns.
            request.CurrentStage = RewardAdRequest.Stage.Showing;
            if (!subscribedAds.ShowRewardAd(request, request.PlacementName))
            {
                request.CurrentStage = RewardAdRequest.Stage.Waiting;
            }
        }

        private void OnAdLoaded()
        {
            if (current != null && current.IsWaiting)
            {
                TryShow(current);
            }
        }

        private void OnShowFailed(object requester)
        {
            if (requester is RewardAdRequest request && request == current)
            {
                Fail(request);
            }
        }

        private void OnAdRewarded(object requester)
        {
            // Not compared with current: the reward may come after the ad closed.
            if (requester is RewardAdRequest request && !request.AdRewardReceived)
            {
                request.AdRewardReceived = true;
                RunIsolated(() => FreeRewards?.RecordAdShown());
                RunIsolated(() => request.OnReward(RewardSource.Ad));
            }
        }

        private void OnAdClosed(object requester)
        {
            if (requester is RewardAdRequest request && request == current)
            {
                if (!request.AdRewardReceived)
                {
                    RunIsolated(() => FreeRewards?.RecordAdShown());
                }
                End(request, RewardAdEnd.AdClosed);
            }
        }

        private void Fail(RewardAdRequest request)
        {
            // Someone else's ad is on screen (shown without this flow), so ads do work.
            if (subscribedAds != null && subscribedAds.IsShowing)
            {
                End(request, RewardAdEnd.Cancelled);
                return;
            }

            bool granted = false;
            RunIsolated(() => granted = FreeRewards != null && FreeRewards.RecordFailedAttempt());
            if (granted)
            {
                RunIsolated(() => request.OnReward(RewardSource.Free));
            }
            End(request, RewardAdEnd.Unavailable);
        }

        internal void End(RewardAdRequest request, RewardAdEnd reason)
        {
            // Freed before the callback, so it can start the next request.
            request.CurrentStage = RewardAdRequest.Stage.Ended;
            if (current == request)
            {
                current = null;
            }
            RunIsolated(() => request.OnEnded?.Invoke(reason));
        }

        // An error in game code must not leave the flow stuck or cost the player the reward.
        private void RunIsolated(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }
    }
}
