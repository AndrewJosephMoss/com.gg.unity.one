using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace GG.Unity.Advertisement
{
    /// <summary>
    /// Asks the player for consent. Swap implementations without touching the rest of the
    /// flow: e.g. <c>PanelConsentProvider</c> (your own popup) or a Google UMP / certified-CMP
    /// provider for EEA, UK and Swiss traffic.
    /// </summary>
    public abstract class ConsentProvider : MonoBehaviour
    {
        /// <summary>
        /// Override to return true if your consent platform keeps its own record and decides
        /// for itself whether to prompt (Google UMP and other certified CMPs). It is then
        /// called on every launch, and <see cref="ConsentStore"/> is not used.
        /// </summary>
        public virtual bool ManagesOwnConsent => false;

        /// <summary>
        /// Shows the consent UI and waits for the player.
        /// Returns true (personalised ads allowed), false (declined), or null (dismissed
        /// without making a choice).
        /// </summary>
        public abstract Task<bool?> RequestConsentAsync(CancellationToken cancellationToken);

        /// <summary>
        /// The player asked to change their choice, e.g. from a settings screen. Same results as
        /// <see cref="RequestConsentAsync"/>. Override if your platform has a separate form for
        /// this (Google UMP: the privacy options form).
        /// </summary>
        public virtual Task<bool?> ChangeConsentAsync(CancellationToken cancellationToken) =>
            RequestConsentAsync(cancellationToken);
    }
}
