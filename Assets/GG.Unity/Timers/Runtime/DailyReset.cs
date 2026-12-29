using System;

namespace GG.Unity.Timers
{
    /// <summary>
    /// Tells when a new day has started, for daily limits, rewards and quests. Doesn't run in the
    /// background and doesn't save anything: call it when you need to know, and keep the day it
    /// gives you in your own save data.
    /// </summary>
    public static class DailyReset
    {
        /// <summary>
        /// Returns true, and moves <paramref name="lastDay"/> on, the first time it's called on a
        /// new day. Reset your daily counters when it does.
        ///
        /// Only moves forward: if the clock is set back, it returns false until the stored day has
        /// passed. Setting a device clock forward does start a new day, so pass your server's time
        /// where that matters.
        /// </summary>
        /// <param name="lastDay">The stored day. Start with 0, which makes the first call return true.</param>
        /// <param name="now">Days change at midnight in this time. Pass UTC, or shift it for
        /// another reset hour: utcNow.AddHours(-4) resets at 04:00 UTC.</param>
        public static bool TryAdvance(ref int lastDay, DateTime now)
        {
            int today = (int)(now.Ticks / TimeSpan.TicksPerDay);
            if (today <= lastDay)
            {
                return false;
            }

            lastDay = today;
            return true;
        }
    }
}
