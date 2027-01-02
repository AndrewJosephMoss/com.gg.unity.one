using System;
using System.Collections.Concurrent;
using UnityEngine;

namespace GG.Unity.Advertisement
{
    /// <summary>
    /// Singleton for access to advertisement scripts.
    /// Owns the initialisation order: consent → SDK init → ad formats.
    /// Nothing initialises until <see cref="SetPrivacy"/> is called (normally by <see cref="ConsentFlow"/>).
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
        private bool adsAllowed;

        /// <summary>Raised on the main thread for every paid impression, in any ad format.</summary>
        public event Action<AdRevenue> RevenueReported;

        // Ad SDKs report revenue on background threads, where Unity's API is off limits.
        private static readonly ConcurrentQueue<AdRevenue> pendingRevenue =
            new ConcurrentQueue<AdRevenue>();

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
                initialisation.Initialised += OnSdkInitialised;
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
                initialisation.Initialised -= OnSdkInitialised;
            }

            _instance = null;
        }

        /// <summary>For ad format providers. Safe to call from any thread.</summary>
        public static void ReportRevenue(AdRevenue revenue) => pendingRevenue.Enqueue(revenue);

        private void Update()
        {
            while (pendingRevenue.TryDequeue(out AdRevenue revenue))
            {
                if (RevenueReported == null)
                {
                    continue;
                }

                foreach (Delegate handler in RevenueReported.GetInvocationList())
                {
                    RunIsolated(() => ((Action<AdRevenue>)handler)(revenue));
                }
            }
        }

        /// <summary>
        /// Ads are allowed, with these privacy settings. The first call starts SDK initialisation.
        /// Later calls mean that the player changed their choice: every loaded ad is replaced, because
        /// it was requested with the old one. If the SDK fails to take the settings, no ads are
        /// requested until a later call succeeds.
        /// </summary>
        public void SetPrivacy(AdPrivacy privacy)
        {
            adsAllowed = true;

            if (initialisation == null)
            {
                Debug.LogError(
                    $"{gameObject.name}:{GetType().Name} has no AdvertisementInitialisation; ads will not initialise.",
                    this
                );
                return;
            }

            RunIsolated(() => initialisation.BeginInitialisation(privacy));

            if (!formatsInitialised)
            {
                return;
            }

            // Before discarding, so nothing is requested with the player's old choice.
            if (!initialisation.IsPrivacyApplied)
            {
                SetSuspended(true);
            }

            DiscardLoadedAds();

            if (initialisation.IsPrivacyApplied)
            {
                SetSuspended(false);
            }
        }

        /// <summary>
        /// Ads aren't allowed (any more). Loaded ads are thrown away, and no new ones are requested
        /// until <see cref="SetPrivacy"/> is called. An ad that is on screen can finish.
        /// </summary>
        public void StopRequestingAds()
        {
            adsAllowed = false;
            if (formatsInitialised)
            {
                SetSuspended(true);
                DiscardLoadedAds();
            }
        }

        private void SetSuspended(bool suspended)
        {
            if (rewardAds != null)
            {
                RunIsolated(() => rewardAds.SetSuspended(suspended));
            }

            if (interstitialAds != null)
            {
                RunIsolated(() => interstitialAds.SetSuspended(suspended));
            }

            if (bannerAds != null)
            {
                RunIsolated(() => bannerAds.SetSuspended(suspended));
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

        // One failure, such as a misconfigured ad format, must not take the rest down with it.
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

        private void OnSdkInitialised()
        {
            if (formatsInitialised)
            {
                return;
            }

            formatsInitialised = true;
            SetSuspended(!adsAllowed || !initialisation.IsPrivacyApplied);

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

        // Static fields survive between play sessions if domain reload is turned off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            while (pendingRevenue.TryDequeue(out _)) { }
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
