using System;
using GG.Unity.Timers;
using UnityEngine;

namespace GG.Unity.Advertisement
{
    public abstract class InterstitialAds : MonoBehaviour
    {
        [Header("Load retry (exponential backoff)")]
        [SerializeField]
        private float baseRetryDelaySeconds = 2f;

        [SerializeField]
        private float maxRetryDelaySeconds = 60f;

        [SerializeField, Range(0f, 0.5f)]
        private float jitterFraction = 0.2f;

        /// <summary>The ad is on screen: a good moment to pause audio and gameplay.</summary>
        public event Action AdDisplayed;

        /// <summary>The player closed the ad: resume what you paused on <see cref="AdDisplayed"/>.</summary>
        public event Action AdClosed;

        /// <summary>
        /// The ad was started but couldn't be shown, so <see cref="AdClosed"/> won't follow.
        /// </summary>
        public event Action ShowFailed;

        private BackOffTimer loadRetryTimer;
        private bool isLoading;
        private bool isInitialised;
        private bool isSuspended;

        /// <summary>True from the moment an ad is handed to the SDK until it closes or fails to show.</summary>
        public bool IsShowing { get; private set; }

        public abstract bool IsReady { get; }

        public void InitialiseInterstitialAds()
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
                LoadInterstitialAd,
                baseRetryDelaySeconds,
                maxRetryDelaySeconds,
                jitterFraction
            );

            isInitialised = true;
            LoadInterstitialAd();
        }

        public void LoadInterstitialAd()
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

        // Both return nothing so they can be picked in the Inspector for a UnityEvent.
        public void ShowInterstitialAd() => TryShowInterstitialAd();

        public void ShowInterstitialAd(string placementName) =>
            TryShowInterstitialAd(placementName);

        /// <summary>
        /// Shows the ad if ready. Returns true if it was handed to the SDK: either
        /// <see cref="AdClosed"/> or <see cref="ShowFailed"/> then follows, possibly before this
        /// method returns. Returns false if there is nothing to wait for.
        /// </summary>
        public bool TryShowInterstitialAd(string placementName = null)
        {
            if (!isInitialised || IsShowing)
            {
                return false;
            }

            if (!IsReady)
            {
                // Unlike a rewarded ad nobody is waiting for this one, so leave a pending
                // retry to its schedule.
                if (!loadRetryTimer.IsPending)
                {
                    LoadInterstitialAd();
                }
                return false;
            }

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
                LoadInterstitialAd();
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
            LoadInterstitialAd();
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
            isLoading = false;
            loadRetryTimer.Reset();
        }

        protected void NotifyLoadFailed()
        {
            isLoading = false;
            loadRetryTimer.Schedule();
        }

        protected void NotifyShowFailed()
        {
            // The ad was consumed or invalid; get a fresh one.
            IsShowing = false;
            isLoading = false;
            LoadInterstitialAd();
            SafeInvoke(ShowFailed);
        }

        protected void NotifyAdDisplayed()
        {
            SafeInvoke(AdDisplayed);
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

        protected void NotifyAdClosed()
        {
            // Preload the next one right away and start with a fresh backoff.
            IsShowing = false;
            loadRetryTimer.Reset();
            LoadInterstitialAd();
            SafeInvoke(AdClosed);
        }

        private void OnDestroy()
        {
            loadRetryTimer?.Cancel();
            if (isInitialised)
            {
                DisposeProvider();
            }

            AdDisplayed = null;
            AdClosed = null;
            ShowFailed = null;
        }
    }
}
