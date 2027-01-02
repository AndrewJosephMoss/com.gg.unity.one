using System;
using GG.Unity.Timers;
using UnityEngine;

namespace GG.Unity.IAP
{
    [Serializable]
    public sealed class IAPSettings
    {
        [Header("Init / reconnect retry (exponential backoff)")]
        [SerializeField]
        public BackOffTimerSettings backOffTimerSettings = BackOffTimerSettings.Default;

        [Header("Timeouts")]
        [SerializeField, Min(1f)]
        private float connectTimeoutSeconds = 15f;

        [SerializeField, Min(1f)]
        private float fetchTimeoutSeconds = 20f;

        public float BaseRetryDelaySeconds => backOffTimerSettings.baseRetryDelaySeconds;
        public float MaxRetryDelaySeconds => backOffTimerSettings.maxRetryDelaySeconds;
        public float JitterFraction => backOffTimerSettings.jitterFraction;
        public float ConnectTimeoutSeconds => connectTimeoutSeconds;
        public float FetchTimeoutSeconds => fetchTimeoutSeconds;

        public TimeSpan ConnectTimeout => TimeSpan.FromSeconds(connectTimeoutSeconds);
        public TimeSpan FetchTimeout => TimeSpan.FromSeconds(fetchTimeoutSeconds);
    }
}
