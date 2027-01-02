using System;
using System.Threading.Tasks;
using UnityEngine;

namespace GG.Unity.Advertisement
{
    /// <summary>What a consent platform says after asking the player, or deciding not to.</summary>
    public readonly struct ConsentState
    {
        /// <summary>Ads may be requested. Not the same as "accepted": a player who declined gets
        /// non-personalised ads.</summary>
        public bool CanRequestAds { get; }

        /// <summary>The player must be able to reach the privacy options, e.g. in your settings.</summary>
        public bool NeedsPrivacyButton { get; }

        /// <summary>See <see cref="AdPrivacy.SaleOptOut"/>.</summary>
        public bool SaleOptOut { get; }

        /// <summary>Every permission for personalised ads is there, or none is needed here.</summary>
        public bool AllowsPersonalised { get; }

        public ConsentState(
            bool canRequestAds,
            bool needsPrivacyButton,
            bool saleOptOut,
            bool allowsPersonalised = false
        )
        {
            AllowsPersonalised = allowsPersonalised;
            CanRequestAds = canRequestAds;
            NeedsPrivacyButton = needsPrivacyButton;
            SaleOptOut = saleOptOut;
        }
    }

    /// <summary>
    /// Asks a consent platform whether ads may be requested, and only then starts them through
    /// <see cref="AdsManager.SetPrivacy"/>. Belongs on the ads object. The platform decides whether
    /// and what to ask, and remembers the answer; this class stores nothing.
    /// UmpConsentFlow is the implementation for Google UMP.
    /// </summary>
    public abstract class ConsentFlow : MonoBehaviour
    {
        [
            SerializeField,
            Tooltip(
                "Treat every player as a child (COPPA / Google Play Families) who can't be asked for consent."
            )
        ]
        private bool childDirected;

        [
            SerializeField,
            Tooltip("Ask on Start. Turn off if another script calls ResolveConsent().")
        ]
        private bool resolveOnStart = true;

        /// <summary>Asking has finished, or the player has closed the privacy options.</summary>
        public event Action Updated;

        /// <summary>A form is open or on its way.</summary>
        public bool IsBusy { get; private set; }

        /// <summary>False until the consent platform allows ads.</summary>
        public bool CanRequestAds { get; private set; }

        /// <summary>
        /// Show a button that calls <see cref="ShowPrivacyOptions"/> while this is true. Check it
        /// again after every <see cref="Updated"/>.
        /// </summary>
        public bool NeedsPrivacyButton { get; private set; }

        private void Start()
        {
            if (resolveOnStart)
            {
                ResolveConsent();
            }
        }

        /// <summary>
        /// Asks the player if necessary, then starts ads if allowed. Does nothing if ads are allowed
        /// already, so you can call it again at a good moment, such as opening the main menu, for
        /// players who were offline at launch.
        /// </summary>
        public void ResolveConsent()
        {
            if (!CanRequestAds)
            {
                AskAgain();
            }
        }

        /// <summary>Lets the player change their choice. Call it from your privacy button.</summary>
        public void ShowPrivacyOptions() => _ = RunAsync(ShowPrivacyOptionsAsync);

        /// <summary>Like <see cref="ResolveConsent"/>, even if ads are allowed already.</summary>
        protected void AskAgain() => _ = RunAsync(() => AskIfRequiredAsync(childDirected));

        /// <summary>
        /// Update the consent information and show a form if the platform requires one. If that fails,
        /// log why and return what the platform still knows from earlier sessions.
        /// </summary>
        /// <param name="childDirected">The player is a child and must not be asked.</param>
        protected abstract Task<ConsentState> AskIfRequiredAsync(bool childDirected);

        /// <summary>Show the platform's privacy options and wait until they're closed.</summary>
        protected abstract Task<ConsentState> ShowPrivacyOptionsAsync();

        private async Task RunAsync(Func<Task<ConsentState>> ask)
        {
            if (IsBusy)
            {
                return;
            }

            IsBusy = true;
            try
            {
                ConsentState state = await ask();
                if (this != null) // destroyed while the form was open
                {
                    Apply(state);
                }
            }
            catch (Exception e)
            {
                // Without an answer nothing changes: ads that weren't allowed stay off.
                Debug.LogException(e);
            }
            finally
            {
                IsBusy = false;
            }

            if (this != null)
            {
                NotifyUpdated();
            }
        }

        private void Apply(ConsentState state)
        {
            CanRequestAds = state.CanRequestAds;
            NeedsPrivacyButton = state.NeedsPrivacyButton;
            Debug.Log(
                $"[ConsentFlow] Ads allowed: {state.CanRequestAds}, personalised: {state.AllowsPersonalised}, sale opt-out: {state.SaleOptOut}"
            );

            AdsManager ads = AdsManager.Instance;
            if (ads == null)
            {
                Debug.LogError("[ConsentFlow] No AdsManager found; ads will not start.", this);
            }
            else if (state.CanRequestAds)
            {
                ads.SetPrivacy(
                    new AdPrivacy(childDirected, state.SaleOptOut, state.AllowsPersonalised)
                );
            }
            else
            {
                ads.StopRequestingAds();
            }
        }

        private void NotifyUpdated()
        {
            try
            {
                Updated?.Invoke();
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
            }
        }
    }
}
