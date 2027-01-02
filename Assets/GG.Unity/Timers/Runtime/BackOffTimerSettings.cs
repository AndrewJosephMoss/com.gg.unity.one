using System;
using UnityEngine;

namespace GG.Unity.Timers
{
    [Serializable]
    public struct BackOffTimerSettings
    {
        [Header("Load retry (exponential backoff)")]
        public float baseRetryDelaySeconds;

        public float maxRetryDelaySeconds;

        [Range(0f, 0.5f)]
        public float jitterFraction;

        public static BackOffTimerSettings Default => new BackOffTimerSettings(2f, 60f, 0.2f);

        public BackOffTimerSettings(
            float baseRetryDelaySeconds,
            float maxRetryDelaySeconds,
            float jitterFraction
        )
        {
            this.baseRetryDelaySeconds = baseRetryDelaySeconds;
            this.maxRetryDelaySeconds = maxRetryDelaySeconds;
            this.jitterFraction = jitterFraction;
        }
    }
}
