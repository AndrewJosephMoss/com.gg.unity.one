using System;
using UnityEngine;

namespace GG.Unity.Timers
{
    [Serializable]
    public struct BackOffTimerSettings
    {
        [Header("Load retry (exponential backoff)")]
        [SerializeField]
        public float baseRetryDelaySeconds;

        [SerializeField]
        public float maxRetryDelaySeconds;

        [SerializeField, Range(0f, 0.5f)]
        public float jitterFraction;

        public BackOffTimerSettings(
            float baseRetryDelaySeconds = 2f,
            float maxRetryDelaySeconds = 60f,
            float jitterFraction = 0.2f
        )
        {
            this.baseRetryDelaySeconds = baseRetryDelaySeconds;
            this.maxRetryDelaySeconds = maxRetryDelaySeconds;
            this.jitterFraction = jitterFraction;
        }
    }
}

