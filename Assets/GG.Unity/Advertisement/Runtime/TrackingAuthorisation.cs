using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
#if UNITY_IOS && !UNITY_EDITOR && GG_IOS_ATT
using Unity.Advertisement.IosSupport;
#endif

namespace GG.Unity.Advertisement
{
    /// <summary>
    /// iOS App Tracking Transparency. Requires the "iOS 14 Advertising Support" package
    /// (com.unity.ads.ios-support) and an NSUserTrackingUsageDescription entry in Info.plist:
    /// iOS terminates an app that asks without one. GG_IOS_ATT is defined by this package's
    /// asmdef whenever the support package is installed. Without it, iOS counts as not
    /// authorised. Every other platform counts as authorised.
    /// </summary>
    public static class TrackingAuthorisation
    {
        /// <summary>
        /// Returns whether tracking is authorised. If the status is undetermined and
        /// <paramref name="requestIfUndetermined"/> is set, shows the system prompt and waits.
        /// </summary>
        public static Task<bool> ResolveAsync(
            bool requestIfUndetermined,
            CancellationToken cancellationToken,
            float timeoutSeconds = 60f
        )
        {
#if UNITY_IOS && !UNITY_EDITOR && GG_IOS_ATT
            return ResolveOnIosAsync(requestIfUndetermined, cancellationToken, timeoutSeconds);
#elif UNITY_IOS && !UNITY_EDITOR
            Debug.LogWarning(
                "[TrackingAuthorisation] com.unity.ads.ios-support is not installed, so the App Tracking Transparency prompt can't be shown."
            );
            return Task.FromResult(false);
#else
            return Task.FromResult(true);
#endif
        }

#if UNITY_IOS && !UNITY_EDITOR && GG_IOS_ATT
        private static async Task<bool> ResolveOnIosAsync(
            bool requestIfUndetermined,
            CancellationToken cancellationToken,
            float timeoutSeconds
        )
        {
            var status = ATTrackingStatusBinding.GetAuthorizationTrackingStatus();

            if (
                status == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED
                && requestIfUndetermined
            )
            {
                // The timeout stops ads being blocked forever if the system never shows the prompt.
                float deadline = Time.realtimeSinceStartup + timeoutSeconds;

                // iOS ignores the request unless the app is active, which it may not be yet
                // during launch.
                while (!Application.isFocused && Time.realtimeSinceStartup < deadline)
                {
                    await Task.Delay(100, cancellationToken);
                }

                ATTrackingStatusBinding.RequestAuthorizationTracking();

                // The binding has no completion callback in all versions, so poll.
                while (
                    status == ATTrackingStatusBinding.AuthorizationTrackingStatus.NOT_DETERMINED
                    && Time.realtimeSinceStartup < deadline
                )
                {
                    await Task.Delay(250, cancellationToken);
                    status = ATTrackingStatusBinding.GetAuthorizationTrackingStatus();
                }
            }

            return status == ATTrackingStatusBinding.AuthorizationTrackingStatus.AUTHORIZED;
        }
#endif
    }
}
