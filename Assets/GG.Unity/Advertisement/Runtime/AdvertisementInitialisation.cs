using System;
using GG.Unity.Timers;
using UnityEngine;
using UnityEngine.Events;

namespace GG.Unity.Advertisement
{
    /// <summary>
    /// Initialises the ad SDK once ads are allowed. Nothing happens on Start:
    /// <see cref="AdsManager.SetPrivacy"/> (normally called by <see cref="ConsentFlow"/>)
    /// calls <see cref="BeginInitialisation"/>.
    /// </summary>
    public abstract class AdvertisementInitialisation : MonoBehaviour
    {
        public UnityEvent<AdvertisementInitialisation> InitialisationComplete;
        public UnityEvent<AdvertisementInitialisation> InitialisationFailed;

        [SerializeField]
        private float baseRetryDelaySeconds = 2f;

        [SerializeField]
        private float maxRetryDelaySeconds = 60f;

        [SerializeField, Range(0f, 0.5f)]
        private float jitterFraction = 0.2f;

        /// <summary>Like <see cref="InitialisationComplete"/>, but no other listener can block it.</summary>
        internal event Action Initialised;

        private BackOffTimer retryTimer;
        private bool isInitialising;
        private bool providerInitialised;

        public bool IsInitialised { get; private set; }

        /// <summary>True once <see cref="BeginInitialisation"/> has been called.</summary>
        public bool HasStarted => retryTimer != null;

        public AdPrivacy Privacy { get; private set; }

        /// <summary>False if the SDK failed to take the current <see cref="Privacy"/>.</summary>
        internal bool IsPrivacyApplied { get; private set; }

        /// <summary>
        /// Apply the privacy settings, then start initialising the SDK. Later calls only update the
        /// settings.
        /// </summary>
        public void BeginInitialisation(AdPrivacy privacy)
        {
            if (HasStarted)
            {
                Privacy = privacy;
                ApplyCurrentPrivacy();
                return;
            }

            Privacy = privacy;

            retryTimer = new BackOffTimer(
                this,
                AttemptInitialise,
                baseRetryDelaySeconds,
                maxRetryDelaySeconds,
                jitterFraction
            );

            AttemptInitialise();
        }

        private void ApplyCurrentPrivacy()
        {
            IsPrivacyApplied = false;
            ApplyPrivacy(Privacy);
            IsPrivacyApplied = true;
        }

        private void AttemptInitialise()
        {
            if (IsInitialised || isInitialising)
            {
                return;
            }

            isInitialising = true;
            try
            {
                // Privacy flags must reach the SDK before its init call.
                ApplyCurrentPrivacy();

                if (!providerInitialised)
                {
                    InitialiseProvider();
                    providerInitialised = true;
                }

                Initialise();
            }
            catch (Exception e)
            {
                // Without this, isInitialising would stay set and block every retry.
                Debug.LogException(e, this);
                NotifyInitialisationFailed();
            }
        }

        /// <summary>
        /// Pass the settings to your SDK's privacy API: personalised or not, "do not sell", and
        /// child-directed. Called before every <see cref="Initialise"/> and again whenever the player changes their choice.
        /// </summary>
        protected abstract void ApplyPrivacy(AdPrivacy privacy);

        /// <summary>Subscribe to the SDK's init-result events. Called once, before the first attempt.</summary>
        protected abstract void InitialiseProvider();

        /// <summary>Kick off the SDK's init call. Called on the first attempt and on every retry.</summary>
        protected abstract void Initialise();

        /// <summary>Unsubscribe from the SDK's events. Called on destroy, if <see cref="InitialiseProvider"/> ran.</summary>
        protected virtual void DisposeProvider() { }

        // ---- Provider callbacks: forward your SDK's init result to these --------

        protected void NotifyInitialisationSucceeded()
        {
            if (IsInitialised)
            {
                return;
            }

            isInitialising = false;
            IsInitialised = true;
            retryTimer.Reset();
            InvokeSafely(InitialisationComplete);
            Initialised?.Invoke();
        }

        /// <param name="retry">
        /// Pass false when another attempt is pointless (bad app key) or when the SDK retries
        /// by itself. A success reported later is still accepted.
        /// </param>
        protected void NotifyInitialisationFailed(bool retry = true)
        {
            if (IsInitialised)
            {
                return;
            }

            isInitialising = false;
            if (retry)
            {
                retryTimer.Schedule();
            }
            InvokeSafely(InitialisationFailed);
        }

        // An error in game code must not stop ads from starting.
        private void InvokeSafely(UnityEvent<AdvertisementInitialisation> listeners)
        {
            try
            {
                listeners?.Invoke(this);
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }

        private void OnDestroy()
        {
            retryTimer?.Cancel();
            if (providerInitialised)
            {
                DisposeProvider();
            }
        }
    }
}
