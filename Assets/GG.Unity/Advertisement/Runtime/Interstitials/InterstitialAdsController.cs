using System;
using UnityEngine;

namespace GG.Unity.Advertisement.Interstitials
{
    public class InterstitialAdsController : MonoBehaviour
    {
        private const string LastAdShowTimeKey = "interstitial_last_show_time_ticks_utc";

        [SerializeField]
        private InterstitialAds interstitialAds;

        [SerializeField]
        [Tooltip("Minimum gap between interstitials, in seconds.")]
        private int minSecondsBetweenAds = 16 * 60;

        /// <summary>The one next to the current <see cref="AdsManager"/>, or null.</summary>
        public static InterstitialAdsController Instance
        {
            get
            {
                AdsManager manager = AdsManager.Instance;
                return manager != null ? manager.GetComponent<InterstitialAdsController>() : null;
            }
        }

        private TimeSpan MinTimeSpan => TimeSpan.FromSeconds(minSecondsBetweenAds);

        private DateTime LastAdShowTimeUtc
        {
            get => StoredTime.Load(LastAdShowTimeKey) ?? DateTime.MinValue;
            set
            {
                StoredTime.Set(LastAdShowTimeKey, value);

                // Players often close the app during an ad, and Unity only saves on a normal quit.
                PlayerPrefs.Save();
            }
        }

        private TimeSpan SpanSinceLastAd => DateTime.UtcNow - LastAdShowTimeUtc;
        private bool MinTimeHasPassed
        {
            get
            {
                TimeSpan span = SpanSinceLastAd;
                return span < TimeSpan.Zero || span > MinTimeSpan;
            }
        }

        private void OnEnable()
        {
            if (interstitialAds != null)
            {
                interstitialAds.AdDisplayed += OnAdDisplayed;
            }
        }

        private void OnDisable()
        {
            if (interstitialAds != null)
            {
                interstitialAds.AdDisplayed -= OnAdDisplayed;
            }
        }

        private void OnAdDisplayed()
        {
            LastAdShowTimeUtc = DateTime.UtcNow;
        }

        public void DeclareInterstitialAdOpportunity(bool overrideMinWaitTime = false) =>
            DeclareInterstitialAdOpportunity(overrideMinWaitTime, null);

        public void DeclareInterstitialAdOpportunity(
            bool overrideMinWaitTime,
            string placementName
        ) => TryShowInterstitialAd(overrideMinWaitTime, placementName);

        /// <summary>
        /// Shows an ad if one is ready and the minimum gap has passed. Returns true if one was
        /// started: wait for <see cref="InterstitialAds.AdClosed"/> or
        /// <see cref="InterstitialAds.ShowFailed"/>. Returns false if the game can carry on.
        /// </summary>
        public bool TryShowInterstitialAd(
            bool overrideMinWaitTime = false,
            string placementName = null
        )
        {
            if (interstitialAds == null)
            {
                Debug.LogWarning(
                    $"{gameObject.name}:{GetType()} has no interstitialAds assigned.",
                    this
                );
                return false;
            }

            if (!overrideMinWaitTime && !MinTimeHasPassed)
            {
                return false;
            }

            return interstitialAds.TryShowInterstitialAd(placementName);
        }

        #region Validation
        private void OnValidate()
        {
            if (interstitialAds == null)
            {
                Debug.LogWarning(
                    $"{gameObject.name}:{GetType()} has null interstitialAds, attempting to assign it.",
                    this
                );
                interstitialAds = GetComponent<InterstitialAds>();
            }
        }
        #endregion
    }
}
