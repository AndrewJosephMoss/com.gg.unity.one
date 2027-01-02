using System;
using GG.Unity.Timers;
using UnityEngine;

namespace GG.Unity.Advertisement.Rewards
{
    /// <summary>
    /// Shows a rewarded ad and reports the reward: waits for an ad if none is ready, gives up
    /// after a while, and optionally gives a free reward after repeated failures. Keeps the next ad
    /// loaded in the meantime.
    ///
    /// Belongs on the same object as <see cref="AdsManager"/>. It outlives scenes and buttons, so
    /// a reward still arrives after the screen that asked for it has closed. Handles one request
    /// at a time.
    /// </summary>
    public abstract class RewardAds : MonoBehaviour, IAdFormat
    {
        [SerializeField, Min(0), Tooltip("How long to wait for an ad to load before giving up.")]
        private float maxWaitSeconds = 10f;

        [Header("Load retry (exponential backoff)")]
        [SerializeField]
        private float baseRetryDelaySeconds = 2f;

        [SerializeField]
        private float maxRetryDelaySeconds = 60f;

        [SerializeField, Range(0f, 0.5f)]
        private float jitterFraction = 0.2f;

        private BackOffTimer loadRetryTimer;
        private bool isLoading;
        private bool isInitialised;
        private bool isSuspended;

        /// <summary>The request that is waiting for an ad or showing one. Null = free for the next.</summary>
        private RewardAdRequest current;

        /// <summary>
        /// The request whose ad was shown last. Kept after that ad ends, because the SDK may report
        /// the reward before or after the close.
        /// </summary>
        private RewardAdRequest lastShown;

        /// <summary>The one next to the current <see cref="AdsManager"/>, or null.</summary>
        public static RewardAds Instance
        {
            get
            {
                AdsManager manager = AdsManager.Instance;
                return manager != null ? manager.GetComponent<RewardAds>() : null;
            }
        }

        /// <summary>
        /// Gives free rewards when no ad is available. Null (the default) = never. Set this once
        /// your save data has loaded.
        /// </summary>
        public FreeRewardPolicy FreeRewards { get; set; }

        /// <summary>True while a request is waiting for an ad or showing one.</summary>
        public bool IsBusy => current != null;

        /// <summary>True from the moment an ad is handed to the SDK until it closes or fails to show.</summary>
        public bool IsShowing =>
            current != null && current.CurrentStage == RewardAdRequest.Stage.Showing;

        public abstract bool IsReady { get; }

        /// <summary>Whether the SDK's own frequency cap currently blocks this placement.</summary>
        public virtual bool IsPlacementCapped(string placementName) => false;

        protected virtual bool IsInternetReachable() =>
            Application.internetReachability != NetworkReachability.NotReachable;

        // ---- Requests ----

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

            if (!isActiveAndEnabled)
            {
                Debug.LogWarning(
                    $"{name}:{GetType().Name} is disabled, so no ad can be shown.",
                    this
                );
                End(request, RewardAdEnd.Cancelled);
            }
            else if (!string.IsNullOrEmpty(placementName) && IsPlacementCapped(placementName))
            {
                End(request, RewardAdEnd.Capped);
            }
            else if (!IsInternetReachable())
            {
                End(request, RewardAdEnd.Offline);
            }
            else
            {
                ShowOrLoad(request);
            }
            return request;
        }

        private void ShowOrLoad(RewardAdRequest request)
        {
            if (!isInitialised || !IsReady)
            {
                // A player is waiting, so don't sit out the rest of a retry delay. Once an ad has
                // loaded, NotifyLoadSucceeded comes back here.
                LoadRewardAd();
                return;
            }

            // Set before ShowAd(): some SDKs can call back synchronously.
            request.CurrentStage = RewardAdRequest.Stage.Showing;
            lastShown = request;
            try
            {
                ShowAd(request.PlacementName);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                NotifyShowFailed();
            }
        }

        /// <summary>No ad could be shown: give a free reward if the policy says so, then end.</summary>
        private void Fail(RewardAdRequest request)
        {
            // First, so that cancelling it from the reward callback doesn't end it twice.
            request.CurrentStage = RewardAdRequest.Stage.Ended;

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

        // An error in game code must not leave this stuck or cost the player the reward.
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

        // ---- Loading ----

        void IAdFormat.Initialise()
        {
            if (isInitialised)
            {
                return;
            }

            if (!InitialiseProvider())
            {
                return;
            }

            loadRetryTimer = new BackOffTimer(
                this,
                LoadRewardAd,
                baseRetryDelaySeconds,
                maxRetryDelaySeconds,
                jitterFraction
            );

            isInitialised = true;
            LoadRewardAd();
        }

        void IAdFormat.SetSuspended(bool suspended)
        {
            if (isSuspended == suspended)
            {
                return;
            }

            isSuspended = suspended;
            if (!suspended)
            {
                LoadRewardAd();
            }
        }

        void IAdFormat.DiscardLoadedAds()
        {
            if (!isInitialised || IsShowing || (!isLoading && !IsReady))
            {
                return;
            }

            DisposeProvider();
            isLoading = false;
            isInitialised = InitialiseProvider();
            LoadRewardAd();
        }

        public void LoadRewardAd()
        {
            if (!isInitialised || isSuspended || isLoading || IsShowing || IsReady)
            {
                return;
            }

            // An explicit load supersedes any pending scheduled retry.
            loadRetryTimer.Cancel();

            isLoading = true;
            try
            {
                LoadAd();
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                NotifyLoadFailed();
            }
        }

        // ---- For the provider: what your SDK has to do ----

        /// <summary>
        /// Create the SDK's ad object and subscribe to its events. Return false if that isn't
        /// possible (e.g. no ad unit ID); the format then stays off. Called again after
        /// <see cref="DisposeProvider"/> when consent changes.
        /// </summary>
        protected abstract bool InitialiseProvider();

        protected abstract void LoadAd();

        /// <summary>
        /// Show the loaded ad. Every call must end in <see cref="NotifyAdClosed"/> or
        /// <see cref="NotifyShowFailed"/>, otherwise no further ad can be shown.
        /// </summary>
        protected abstract void ShowAd(string placementName);

        protected virtual void DisposeProvider() { }

        // ---- Provider callbacks: forward your SDK's events to these ----

        protected void NotifyLoadSucceeded()
        {
            Debug.Log($"{GetType()}:NotifyLoadSucceeded");
            isLoading = false;
            loadRetryTimer.Reset();
            if (current != null && current.IsWaiting)
            {
                ShowOrLoad(current);
            }
        }

        protected void NotifyLoadFailed()
        {
            Debug.Log($"{GetType()}:NotifyLoadFailed");
            isLoading = false;
            loadRetryTimer.Schedule();
        }

        protected void NotifyShowFailed()
        {
            Debug.Log($"{GetType()}:NotifyShowFailed");
            if (!IsShowing)
            {
                return;
            }

            RewardAdRequest request = current;
            request.CurrentStage = RewardAdRequest.Stage.Ended; // or LoadRewardAd does nothing
            lastShown = null;
            isLoading = false;
            LoadRewardAd();
            Fail(request);
        }

        protected void NotifyAdClosed()
        {
            Debug.Log($"{GetType()}:NotifyAdClosed");
            if (!IsShowing)
            {
                return; // a repeated close must not end the next request, which may be waiting
            }

            RewardAdRequest request = current;
            request.CurrentStage = RewardAdRequest.Stage.Ended; // or LoadRewardAd does nothing
            loadRetryTimer.Reset();
            LoadRewardAd();
            if (!request.AdRewardReceived)
            {
                RunIsolated(() => FreeRewards?.RecordAdShown());
            }
            End(request, RewardAdEnd.AdClosed);
        }

        protected void NotifyAdRewarded()
        {
            Debug.Log($"{GetType()}:NotifyAdRewarded");

            // Not current: the reward may come after the ad closed.
            RewardAdRequest request = lastShown;
            if (request == null || request.AdRewardReceived)
            {
                return;
            }

            request.AdRewardReceived = true;
            RunIsolated(() => FreeRewards?.RecordAdShown());
            RunIsolated(() => request.OnReward(RewardSource.Ad));
        }

        // ---- Unity messages ----
        // Subclasses must not declare their own: Unity would call only theirs.

        private void Update()
        {
            if (
                current != null
                && current.IsWaiting
                && Time.realtimeSinceStartup >= current.WaitDeadline
            )
            {
                Fail(current);
            }
        }

        private void OnDisable() => current?.Cancel();

        private void OnDestroy()
        {
            loadRetryTimer?.Cancel();
            if (isInitialised)
            {
                DisposeProvider();
            }

            current = null;
            lastShown = null;
        }
    }
}
