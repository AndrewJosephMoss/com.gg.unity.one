// ***Claude created tests***
using System;
using GG.Unity.Timers;

namespace GG.Unity.IAP.Tests
{
    /// <summary>
    /// Records Schedule / Reset / Cancel calls and lets a test fire the retry callback on demand.
    /// Implements the members IAPService uses; add any other IBackOffTimer members if the interface has them.
    /// </summary>
    public sealed class FakeBackOffTimer : IBackOffTimer
    {
        private readonly Action onElapsed;

        public FakeBackOffTimer(Action onElapsed)
        {
            this.onElapsed = onElapsed;
        }

        public int ScheduleCount { get; private set; }
        public int ResetCount { get; private set; }
        public int CancelCount { get; private set; }
        public bool IsScheduled { get; private set; }

        public int AttemptCount => throw new NotImplementedException();

        public void Schedule()
        {
            ScheduleCount++;
            IsScheduled = true;
        }

        public void Reset()
        {
            ResetCount++;
        }

        public void Cancel()
        {
            CancelCount++;
            IsScheduled = false;
        }

        /// <summary>Simulates the backoff delay elapsing.</summary>
        public void Fire()
        {
            IsScheduled = false;
            onElapsed();
        }
    }
}
