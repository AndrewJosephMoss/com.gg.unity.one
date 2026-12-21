using System;
using UnityEngine;
using UnityEngine.Serialization;

namespace GG.Unity.IAP
{
    [Serializable]
    public sealed class IAPSettings
    {
        [Header("Init / reconnect retry (exponential backoff)")]
        [SerializeField]
        private float baseRetryDelaySeconds = 2f;

        [SerializeField]
        private float maxRetryDelaySeconds = 60f;

        [SerializeField, Range(0f, 0.5f)]
        private float jitterFraction = 0.2f;

        [Header("Timeouts")]
        [SerializeField, Min(1f)]
        private float connectTimeoutSeconds = 15f;

        [SerializeField, Min(1f), FormerlySerializedAs("productFetchTimeoutSeconds")]
        private float fetchTimeoutSeconds = 20f;

        public float BaseRetryDelaySeconds => baseRetryDelaySeconds;
        public float MaxRetryDelaySeconds => maxRetryDelaySeconds;
        public float JitterFraction => jitterFraction;
        public float ConnectTimeoutSeconds => connectTimeoutSeconds;
        public float FetchTimeoutSeconds => fetchTimeoutSeconds;

        public TimeSpan ConnectTimeout => TimeSpan.FromSeconds(connectTimeoutSeconds);
        public TimeSpan FetchTimeout => TimeSpan.FromSeconds(fetchTimeoutSeconds);
    }
}
