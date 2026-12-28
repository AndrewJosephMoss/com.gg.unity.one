using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace GG.Unity.Advertisement
{
    /// <summary>
    /// Singleton for access to advertisement scripts.
    /// Owns the initialisation order: consent → SDK init → ad formats.
    /// Nothing initialises until <see cref="SetConsent"/> is called (normally by <see cref="ConsentFlow"/>).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class AdsManager : MonoBehaviour
    {
        [SerializeField]
        private AdvertisementInitialisation initialisation;
        public AdvertisementInitialisation Initialisation => initialisation;

        [SerializeField]
        private BannerAds bannerAds;
        public BannerAds BannerAds => bannerAds;

        [SerializeField]
        private InterstitialAds interstitialAds;
        public InterstitialAds InterstitialAds => interstitialAds;

        [SerializeField]
        private InterstitialAdsController interstitialAdsController;
        public InterstitialAdsController InterstitialAdsController => interstitialAdsController;

        [SerializeField]
        private RewardAds rewardAds;
        public RewardAds RewardAds => rewardAds;

        private bool formatsInitialised;

        /// <summary>Raised on the main thread for every paid impression, in any ad format.</summary>
        public event Action<AdRevenue> RevenueReported;

        // Ad SDKs report revenue on background threads, where Unity's API is off limits.
        private static readonly ConcurrentQueue<AdRevenue> pendingRevenue =
            new ConcurrentQueue<AdRevenue>();

        /// <summary>The consent the SDK was last configured with. Restrictive until <see cref="SetConsent"/> runs.</summary>
        public AdConsent Consent { get; private set; } = AdConsent.Restrictive();
        public bool HasConsent { get; private set; }

        private static AdsManager _instance;
        public static AdsManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<AdsManager>();
                }

                return _instance;
            }
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);

            if (initialisation != null)
            {
                initialisation.InitialisationComplete.AddListener(OnSdkInitialised);
            }
        }

        private void OnDestroy()
        {
            if (_instance != this)
            {
                return;
            }

            if (initialisation != null)
            {
                initialisation.InitialisationComplete.RemoveListener(OnSdkInitialised);
            }

            _instance = null;
        }

        /// <summary>For ad format providers. Safe to call from any thread.</summary>
        public static void ReportRevenue(AdRevenue revenue) => pendingRevenue.Enqueue(revenue);

        private void Update()
        {
            while (pendingRevenue.TryDequeue(out AdRevenue revenue))
            {
                try
                {
                    RevenueReported?.Invoke(revenue);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                }
            }
        }

        /// <summary>
        /// Configure the SDK's privacy settings. The first call starts SDK initialisation;
        /// later calls (the player changed their choice) update the privacy settings and
        /// replace any ads that were loaded under the old ones.
        /// </summary>
        public void SetConsent(AdConsent consent)
        {
            bool changed =
                consent.PersonalisedAdsAllowed != Consent.PersonalisedAdsAllowed
                || consent.IsChildDirected != Consent.IsChildDirected;

            Consent = consent;
            HasConsent = true;

            if (initialisation == null)
            {
                Debug.LogError(
                    $"{gameObject.name}:{GetType().Name} has no AdvertisementInitialisation; ads will not initialise.",
                    this
                );
                return;
            }

            initialisation.BeginInitialisation(consent);

            // The SDK applies new settings to future requests only.
            if (changed && formatsInitialised)
            {
                DiscardLoadedAds();
            }
        }

        private void DiscardLoadedAds()
        {
            if (rewardAds != null)
            {
                RunIsolated(rewardAds.DiscardLoadedAd);
            }

            if (interstitialAds != null)
            {
                RunIsolated(interstitialAds.DiscardLoadedAd);
            }

            if (bannerAds != null)
            {
                RunIsolated(bannerAds.DiscardLoadedAds);
            }
        }

        // One misconfigured ad format must not take the others down with it.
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

        private void OnSdkInitialised(AdvertisementInitialisation _)
        {
            if (formatsInitialised)
            {
                return;
            }

            formatsInitialised = true;

            if (rewardAds != null)
            {
                RunIsolated(rewardAds.InitialiseRewardAds);
            }

            if (interstitialAds != null)
            {
                RunIsolated(interstitialAds.InitialiseInterstitialAds);
            }

            if (bannerAds != null)
            {
                RunIsolated(bannerAds.InitialiseBannerAds);
            }
        }

        #region Validation
        private void OnValidate()
        {
            if (initialisation == null)
            {
                Debug.LogWarning(
                    $"{gameObject.name}:{GetType()} has null initialisation, attempting to assign it.",
                    this
                );
                initialisation = GetComponent<AdvertisementInitialisation>();
            }
            if (bannerAds == null)
            {
                Debug.LogWarning(
                    $"{gameObject.name}:{GetType()} has null bannerAds, attempting to assign it.",
                    this
                );
                bannerAds = GetComponent<BannerAds>();
            }
            if (interstitialAds == null)
            {
                Debug.LogWarning(
                    $"{gameObject.name}:{GetType()} has null interstitialAds, attempting to assign it.",
                    this
                );
                interstitialAds = GetComponent<InterstitialAds>();
            }
            if (rewardAds == null)
            {
                Debug.LogWarning(
                    $"{gameObject.name}:{GetType()} has null rewardAds, attempting to assign it.",
                    this
                );
                rewardAds = GetComponent<RewardAds>();
            }
            if (interstitialAdsController == null)
            {
                Debug.LogWarning(
                    $"{gameObject.name}:{GetType()} has null interstitialAdsController, attempting to assign it.",
                    this
                );
                interstitialAdsController = GetComponent<InterstitialAdsController>();
            }
        }
        #endregion
    }
}
