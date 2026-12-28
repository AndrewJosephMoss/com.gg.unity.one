using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace GG.Unity.Advertisement
{
    /// <summary>
    /// Shows a rewarded ad and grants the reward. Stays subscribed while disabled, so a panel
    /// that closes with the ad still pays out. A destroyed button can't: keep the button alive
    /// until the reward arrives, or listen to <see cref="RewardAds.AdRewarded"/> elsewhere.
    /// </summary>
    public abstract class RewardAdButton : MonoBehaviour
    {
        public UnityEvent RewardGranted;
        public UnityEvent RewardGrantedDueToFailedAttempts;
        public UnityEvent InternetAvailabilityNotDetected;
        public UnityEvent AdFailed;

        [SerializeField]
        private int attemptsRequiredForReward = 3;

        [SerializeField]
        private float maxWaitSeconds = 10;

        [SerializeField]
        private bool grantRewardIfAdUnavailable = true;

        [
            SerializeField,
            Min(0),
            Tooltip(
                "Most rewards a player can get per day (UTC) without watching an ad. 0 = no limit."
            )
        ]
        private int maxFreeRewardsPerDay = 3;

        [SerializeField, Tooltip("Optional placement name, exactly as in the ad SDK's dashboard.")]
        private string placementName;

        // RewardAdButtons storing to the same path will jointly accumulate attempt counts
        [SerializeField]
        private string attemptsBasePath = "attempts_";

        protected bool IsWaitingForAd { get; private set; }
        private Coroutine waitTimeoutCoroutine;
        private RewardAds subscribedAds;

        // PlayerPrefs is already per install, so the keys need no device ID.
        private string AttemptsPath => string.Concat(attemptsBasePath, "count");
        private string FreeRewardDayPath => string.Concat(attemptsBasePath, "free_day");
        private string FreeRewardCountPath => string.Concat(attemptsBasePath, "free_count");

        private int Attempts
        {
            get { return PlayerPrefs.GetInt(AttemptsPath, 0); }
            set { PlayerPrefs.SetInt(AttemptsPath, value); }
        }

        private static string Today => DateTime.UtcNow.ToString("yyyyMMdd");

        private int FreeRewardsToday
        {
            get
            {
                return PlayerPrefs.GetString(FreeRewardDayPath, "") == Today
                    ? PlayerPrefs.GetInt(FreeRewardCountPath, 0)
                    : 0;
            }
            set
            {
                PlayerPrefs.SetString(FreeRewardDayPath, Today);
                PlayerPrefs.SetInt(FreeRewardCountPath, value);
            }
        }

        protected virtual void OnEnable()
        {
            EnsureSubscribed();
        }

        /// <summary>
        /// Resets the loading state if the button was waiting. If you override this and release
        /// UI references in it, call the base method first.
        /// </summary>
        protected virtual void OnDisable()
        {
            if (IsWaitingForAd)
            {
                CancelWait();
                SetAdLoadingState(false);
            }
        }

        protected virtual void OnDestroy()
        {
            Unsubscribe();
        }

        /// <summary>
        /// Subscribes to the current AdsManager's reward ads, once. Also called on every tap, so
        /// a button enabled before the AdsManager existed still hears about its reward.
        /// </summary>
        private bool EnsureSubscribed()
        {
            AdsManager manager = AdsManager.Instance;
            RewardAds ads = manager != null ? manager.RewardAds : null;
            if (ads == null)
            {
                return false;
            }

            if (ads == subscribedAds)
            {
                return true;
            }

            Unsubscribe();
            subscribedAds = ads;
            ads.AdLoaded += OnAdLoaded;
            ads.ShowFailed += OnAdShowFailed;
            ads.AdRewarded += OnAdRewarded;
            ads.AdClosed += OnAdClosed;
            return true;
        }

        private void Unsubscribe()
        {
            // Compare the reference, not Unity's "destroyed" null: the C# events still exist.
            if (ReferenceEquals(subscribedAds, null))
            {
                return;
            }

            subscribedAds.AdLoaded -= OnAdLoaded;
            subscribedAds.ShowFailed -= OnAdShowFailed;
            subscribedAds.AdRewarded -= OnAdRewarded;
            subscribedAds.AdClosed -= OnAdClosed;
            subscribedAds = null;
        }

        protected virtual bool IsInternetReachable()
        {
            return Application.internetReachability != NetworkReachability.NotReachable;
        }

        public void ShowRewardAd()
        {
            Debug.Log($"{name}:{GetType()}: ShowRewardAD - IsWaitingForAd:{IsWaitingForAd}");

            if (IsWaitingForAd)
            {
                return;
            }

            // Never show an ad whose reward we couldn't hear about.
            if (!EnsureSubscribed())
            {
                Debug.LogWarning($"{name}:{GetType()}: no AdsManager with RewardAds found.", this);
                return;
            }

            // Second tap while an ad (from this or any other button) is already on its way.
            if (subscribedAds.IsShowing)
            {
                return;
            }

            // The dashboard's cap is deliberate, so it doesn't count towards a free reward.
            if (!string.IsNullOrEmpty(placementName) && subscribedAds.IsPlacementCapped(placementName))
            {
                AdFailed?.Invoke();
                return;
            }

            if (!IsInternetReachable())
            {
                HandleInternetNotReachable();
                return;
            }

            IsWaitingForAd = true;
            SetAdLoadingState(true);

            if (TryShowAd())
            {
                return;
            }

            waitTimeoutCoroutine = StartCoroutine(WaitForAdOrTimeout());
        }

        private bool TryShowAd()
        {
            // True means "handed to the SDK", not "on screen": attempts are only reset once
            // the ad has really been shown (see OnAdRewarded and OnAdClosed).
            bool handedOver =
                EnsureSubscribed() && subscribedAds.ShowRewardAd(this, placementName);
            if (handedOver && IsWaitingForAd)
            {
                CancelWait();
                SetAdLoadingState(false);
            }
            return handedOver;
        }

        private IEnumerator WaitForAdOrTimeout()
        {
            yield return new WaitForSecondsRealtime(maxWaitSeconds);
            waitTimeoutCoroutine = null;

            if (!IsWaitingForAd)
            {
                yield break;
            }

            HandleAdUnavailable();
        }

        private void CancelWait()
        {
            if (waitTimeoutCoroutine != null)
            {
                StopCoroutine(waitTimeoutCoroutine);
                waitTimeoutCoroutine = null;
            }
            IsWaitingForAd = false;
        }

        protected abstract void SetAdLoadingState(bool isLoading);

        protected virtual void HandleInternetNotReachable()
        {
            InternetAvailabilityNotDetected?.Invoke();
        }

        protected virtual void HandleAdUnavailable()
        {
            CancelWait();
            SetAdLoadingState(false);

            int attempts = Attempts + 1;

            if (!grantRewardIfAdUnavailable || attempts < attemptsRequiredForReward)
            {
                Attempts = attempts;
                AdFailed?.Invoke();
                return;
            }

            ResetAttemptsIfNeeded();

            int freeRewards = FreeRewardsToday;
            if (maxFreeRewardsPerDay > 0 && freeRewards >= maxFreeRewardsPerDay)
            {
                AdFailed?.Invoke();
                return;
            }

            FreeRewardsToday = freeRewards + 1;
            RewardGranted?.Invoke();
            RewardGrantedDueToFailedAttempts?.Invoke();
        }

        private bool IsMine(object requester) => ReferenceEquals(requester, this);

        protected virtual void OnAdLoaded()
        {
            Debug.Log($"{name}:{GetType()}:OnAdLoaded");
            if (!IsWaitingForAd)
            {
                return;
            }

            // If this returns false we hit a rare race (became unready again between events).
            TryShowAd();
        }

        protected virtual void OnAdShowFailed(object requester)
        {
            Debug.Log($"{name}:{GetType()}:OnAdShowFailed");
            if (!IsMine(requester))
            {
                return;
            }

            HandleAdUnavailable();
        }

        protected virtual void OnAdRewarded(object requester)
        {
            Debug.Log($"{name}:{GetType()}:OnAdRewarded");
            if (!IsMine(requester))
            {
                return;
            }

            CancelWait();
            ResetAttemptsIfNeeded();
            RewardGranted?.Invoke();
        }

        protected virtual void OnAdClosed(object requester)
        {
            Debug.Log($"{name}:{GetType()}:OnAdClosed");
            if (!IsMine(requester))
            {
                return;
            }

            CancelWait();
            SetAdLoadingState(false);
            ResetAttemptsIfNeeded();
        }

        private void ResetAttemptsIfNeeded()
        {
            if (Attempts != 0)
            {
                Attempts = 0;
            }
        }
    }
}
