using System;
using GG.Unity.Timers;
using UnityEngine;

namespace GG.Unity.Advertisement
{
    public abstract class RewardAds : MonoBehaviour
    {
        [Header("Load retry (exponential backoff)")]
        [SerializeField]
        private float baseRetryDelaySeconds = 2f;

        [SerializeField]
        private float maxRetryDelaySeconds = 60f;

        [SerializeField, Range(0f, 0.5f)]
        private float jitterFraction = 0.2f;

        public event Action AdLoaded;
        public event Action LoadFailed;

        // ShowRewardAd(requester), so only the object that started the ad reacts to its outcome.
        public event Action<object> ShowFailed;
        public event Action<object> AdClosed;
        public event Action<object> AdRewarded;

        private BackOffTimer loadRetryTimer;
        private bool isLoading;
        private bool isInitialised;
        private bool isSuspended;
        private bool rewardDelivered;

        private object activeRequester;

        /// <summary>
        /// Who started the current (or most recent) ad. Kept after the ad ends, because the SDK
        /// may report the reward before or after the close. Replaced when the next ad starts.
        /// </summary>
        public object ActiveRequester => activeRequester;

        /// <summary>True from the moment an ad is handed to the SDK until it closes or fails to show.</summary>
        public bool IsShowing { get; private set; }

        public abstract bool IsReady { get; }

        /// <summary>Whether the SDK's own frequency cap currently blocks this placement.</summary>
        public virtual bool IsPlacementCapped(string placementName) => false;

        public void InitialiseRewardAds()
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

        /// <summary>
        /// Shows the ad if ready. The requester is passed back in ShowFailed, AdClosed and
        /// AdRewarded so listeners can tell whether the outcome belongs to them.
        /// Returns true if the ad was handed to the SDK; the outcome then arrives through the
        /// events, possibly before this method returns. Returns false, and starts loading if
        /// nothing is loading yet, when there is no ad to show.
        /// </summary>
        public bool ShowRewardAd(object requester, string placementName = null)
        {
            if (!isInitialised || IsShowing)
            {
                return false;
            }

            if (!IsReady)
            {
                // A player is waiting, so don't sit out the rest of a retry delay.
                LoadRewardAd();
                return false;
            }

            // Set before ShowAd(): some SDKs can call back synchronously.
            activeRequester = requester;
            rewardDelivered = false;
            IsShowing = true;
            try
            {
                ShowAd(placementName);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                NotifyShowFailed();
            }
            return true;
        }

        /// <summary>
        /// Stops requesting ads while the SDK doesn't have the player's current consent choice.
        /// Ending it requests an ad again.
        /// </summary>
        internal void SetSuspended(bool suspended)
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

        /// <summary>
        /// Throws away an ad that was requested under an earlier consent choice and requests a
        /// new one. An ad already on screen is left alone; the next one uses the new choice.
        /// </summary>
        public void DiscardLoadedAd()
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

        protected void NotifyLoadSucceeded()
        {
            Debug.Log($"{GetType()}:NotifyLoadSucceeded");
            isLoading = false;
            loadRetryTimer.Reset();
            SafeInvoke(AdLoaded);
        }

        protected void NotifyLoadFailed()
        {
            Debug.Log($"{GetType()}:NotifyLoadFailed");
            isLoading = false;
            loadRetryTimer.Schedule();
            SafeInvoke(LoadFailed);
        }

        protected void NotifyShowFailed()
        {
            Debug.Log($"{GetType()}:NotifyShowFailed");
            object requester = activeRequester;
            activeRequester = null;
            IsShowing = false;
            isLoading = false;
            LoadRewardAd();
            SafeInvoke(ShowFailed, requester);
        }

        protected void NotifyAdClosed()
        {
            Debug.Log($"{GetType()}:NotifyAdClosed");
            IsShowing = false;
            loadRetryTimer.Reset();
            LoadRewardAd();
            SafeInvoke(AdClosed, activeRequester);
        }

        protected void NotifyAdRewarded()
        {
            Debug.Log($"{GetType()}:NotifyAdRewarded");
            if (rewardDelivered)
            {
                return;
            }

            // activeRequester stays set: AdClosed may still be to come and needs it.
            rewardDelivered = true;
            SafeInvoke(AdRewarded, activeRequester);
        }

        private static void SafeInvoke(Action handlers)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action)handler)();
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        private static void SafeInvoke(Action<object> handlers, object requester)
        {
            if (handlers == null)
            {
                return;
            }

            foreach (Delegate handler in handlers.GetInvocationList())
            {
                try
                {
                    ((Action<object>)handler)(requester);
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                }
            }
        }

        private void OnDestroy()
        {
            loadRetryTimer?.Cancel();
            if (isInitialised)
            {
                DisposeProvider();
            }

            activeRequester = null;
            AdLoaded = null;
            LoadFailed = null;
            ShowFailed = null;
            AdClosed = null;
            AdRewarded = null;
        }
    }
}
