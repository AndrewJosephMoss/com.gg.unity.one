using System;
using System.Collections.Generic;
using GG.Unity.Timers;
using UnityEngine;

namespace GG.Unity.Advertisement
{
    /// <summary>
    /// Keeps each banner in step with the declared <see cref="BannerAdOpportunity"/>s. A banner is
    /// loaded when it is first needed, retried if that load fails, and shown only once loaded.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public abstract class BannerAds : MonoBehaviour
    {
        public enum Placement
        {
            Top,
            Bottom,
        };

        private enum LoadState
        {
            NotLoaded,
            Loading,
            Loaded,
            Unavailable,
        }

        private sealed class Banner
        {
            public readonly HashSet<BannerAdOpportunity> Opportunities =
                new HashSet<BannerAdOpportunity>();
            public LoadState State;
            public bool IsShown;
            public bool AnnouncedVisible;
            public BackOffTimer RetryTimer;

            public bool IsWanted => Opportunities.Count > 0;
        }

        public static BannerAds Instance = null;

        /// <summary>
        /// A banner appeared (true) or disappeared (false). Banners are drawn over your UI, so make
        /// room for them; see <see cref="GetHeight"/>.
        /// </summary>
        public event Action<Placement, bool> VisibilityChanged;

        [Header("Load retry (exponential backoff)")]
        [SerializeField]
        private float baseRetryDelaySeconds = 2f;

        [SerializeField]
        private float maxRetryDelaySeconds = 60f;

        [SerializeField, Range(0f, 0.5f)]
        private float jitterFraction = 0.2f;

        private static readonly HashSet<BannerAdOpportunity> earlyOpportunities =
            new HashSet<BannerAdOpportunity>();

        private readonly Dictionary<Placement, Banner> banners = new Dictionary<Placement, Banner>
        {
            { Placement.Top, new Banner() },
            { Placement.Bottom, new Banner() },
        };

        private bool isInitialised;
        private bool isSuspended;

        void Awake()
        {
            if (Instance == null)
            {
                Instance = this;
                DontDestroyOnLoad(this);
                HandleEarlyDeclarations();
            }
            else
            {
                Destroy(gameObject);
            }
        }

        /// <summary>Call once the SDK is ready. Opportunities declared earlier are picked up here.</summary>
        public void InitialiseBannerAds()
        {
            if (isInitialised)
            {
                return;
            }

            isInitialised = true;

            foreach (KeyValuePair<Placement, Banner> entry in banners)
            {
                Placement placement = entry.Key;
                entry.Value.RetryTimer = new BackOffTimer(
                    this,
                    () => Refresh(placement),
                    baseRetryDelaySeconds,
                    maxRetryDelaySeconds,
                    jitterFraction
                );
                Refresh(placement);
            }
        }

        internal static void Declare(BannerAdOpportunity opportunity)
        {
            if (Instance != null)
            {
                Instance.DeclareOpportunity(opportunity);
            }
            else
            {
                earlyOpportunities.Add(opportunity);
            }
        }

        internal static void Rescind(BannerAdOpportunity opportunity)
        {
            earlyOpportunities.Remove(opportunity);
            if (Instance != null)
            {
                Instance.RescindOpportunity(opportunity);
            }
        }

        private void HandleEarlyDeclarations()
        {
            foreach (BannerAdOpportunity opportunity in earlyOpportunities)
            {
                DeclareOpportunity(opportunity);
            }
            earlyOpportunities.Clear();
        }

        public void DeclareOpportunity(BannerAdOpportunity opportunity)
        {
            foreach (Placement placement in opportunity.Placements)
            {
                banners[placement].Opportunities.Add(opportunity);
                Refresh(placement);
            }
        }

        public void RescindOpportunity(BannerAdOpportunity opportunity)
        {
            foreach (KeyValuePair<Placement, Banner> entry in banners)
            {
                if (entry.Value.Opportunities.Remove(opportunity))
                {
                    Refresh(entry.Key);
                }
            }
        }

        public bool IsVisible(Placement placement) => banners[placement].AnnouncedVisible;

        /// <summary>
        /// How much room a visible banner takes, in screen pixels from the edge of the safe area. 0
        /// if it isn't visible, or if the provider doesn't know.
        /// </summary>
        public float GetHeight(Placement placement) =>
            IsVisible(placement) ? MeasureHeight(placement) : 0f;

        /// <summary>
        /// Throws away banners that were requested under an earlier consent choice. Those still
        /// needed are requested again straight away.
        /// </summary>
        public void DiscardLoadedAds()
        {
            foreach (KeyValuePair<Placement, Banner> entry in banners)
            {
                Banner banner = entry.Value;
                if (banner.State != LoadState.Loaded && banner.State != LoadState.Loading)
                {
                    continue;
                }

                DestroyBanner(entry.Key);
                banner.State = LoadState.NotLoaded;
                banner.IsShown = false;
                AnnounceVisibility(entry.Key, banner);
                Refresh(entry.Key);
            }
        }

        /// <summary>
        /// Stops requesting banners while the SDK doesn't have the player's current consent choice.
        /// Ending it requests the banners that are needed.
        /// </summary>
        internal void SetSuspended(bool suspended)
        {
            if (isSuspended == suspended)
            {
                return;
            }

            isSuspended = suspended;
            foreach (Placement placement in banners.Keys)
            {
                Refresh(placement);
            }
        }

        private void Refresh(Placement placement)
        {
            if (!isInitialised)
            {
                return;
            }

            Banner banner = banners[placement];

            if (banner.State == LoadState.NotLoaded)
            {
                // After a failed load, leave the next request to the timer. Otherwise every screen
                // that opens or closes would send one.
                if (banner.IsWanted && !isSuspended && !banner.RetryTimer.IsPending)
                {
                    banner.RetryTimer.Cancel();
                    Load(placement, banner);
                }
            }
            else if (banner.State == LoadState.Loaded && banner.IsShown != banner.IsWanted)
            {
                banner.IsShown = banner.IsWanted;
                if (banner.IsWanted)
                {
                    ShowBanner(placement);
                }
                else
                {
                    HideBanner(placement);
                }
                AnnounceVisibility(placement, banner);
            }
        }

        private void AnnounceVisibility(Placement placement, Banner banner)
        {
            bool visible = banner.State == LoadState.Loaded && banner.IsShown;
            if (visible == banner.AnnouncedVisible)
            {
                return;
            }
            banner.AnnouncedVisible = visible;

            if (VisibilityChanged == null)
            {
                return;
            }

            foreach (Delegate handler in VisibilityChanged.GetInvocationList())
            {
                try
                {
                    ((Action<Placement, bool>)handler)(placement, visible);
                }
                catch (Exception e)
                {
                    Debug.LogException(e, this);
                }
            }
        }

        private void Load(Placement placement, Banner banner)
        {
            banner.State = LoadState.Loading;
            try
            {
                if (!LoadBanner(placement))
                {
                    banner.State = LoadState.Unavailable;
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                NotifyLoadFailed(placement);
            }
        }

        /// <summary>
        /// Create the SDK's banner if needed and request an ad, without displaying it. Return
        /// false if this banner can never load (e.g. no ad unit ID); it then stays off.
        /// </summary>
        protected abstract bool LoadBanner(Placement placement);

        /// <summary>Display the banner and let it refresh. Only called once it has loaded.</summary>
        protected abstract void ShowBanner(Placement placement);

        /// <summary>Hide the banner and stop it refreshing. Only called once it has loaded.</summary>
        protected abstract void HideBanner(Placement placement);

        /// <summary>Release the SDK's banner object, if there is one.</summary>
        protected abstract void DestroyBanner(Placement placement);

        /// <summary>See <see cref="GetHeight"/>. Only called for a visible banner.</summary>
        protected virtual float MeasureHeight(Placement placement) => 0f;

        protected void NotifyLoadSucceeded(Placement placement)
        {
            Banner banner = banners[placement];
            if (banner.State != LoadState.Loading)
            {
                return; // an automatic refresh, not the first load
            }

            banner.State = LoadState.Loaded;
            banner.RetryTimer.Reset();

            // If the last opportunity went away during the load, make sure it stays hidden.
            banner.IsShown = !banner.IsWanted;
            Refresh(placement);
        }

        protected void NotifyLoadFailed(Placement placement)
        {
            Banner banner = banners[placement];
            if (banner.State != LoadState.Loading)
            {
                return; // a failed automatic refresh; the SDK tries again by itself
            }

            // Also when nobody wants the banner now: someone may again before the delay is over.
            banner.State = LoadState.NotLoaded;
            banner.RetryTimer.Schedule();
        }

        // Subclasses must not declare their own OnDestroy: Unity would call only theirs,
        // skipping the duplicate-instance guard below. Override DestroyBanner instead.
        private void OnDestroy()
        {
            if (Instance != this)
            {
                return;
            }

            foreach (KeyValuePair<Placement, Banner> entry in banners)
            {
                entry.Value.RetryTimer?.Cancel();
                DestroyBanner(entry.Key);
                entry.Value.IsShown = false;
                AnnounceVisibility(entry.Key, entry.Value);
            }

            VisibilityChanged = null;
            Instance = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
            earlyOpportunities.Clear();
        }
    }
}
