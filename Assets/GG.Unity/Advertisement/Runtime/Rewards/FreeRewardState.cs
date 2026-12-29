using UnityEngine.Scripting;

namespace GG.Unity.Advertisement.Rewards
{
    /// <summary>
    /// What <see cref="FreeRewardPolicy"/> needs remembered between sessions. Add a field of this
    /// type to your own save data. Best kept in data shared by all save slots: per slot, every
    /// slot has its own daily limit, and deleting a slot resets it.
    /// </summary>
    [Preserve]
    public class FreeRewardState
    {
        /// <summary>Failed attempts since the last ad or free reward.</summary>
        [Preserve]
        public int failedAttempts;

        /// <summary>Free rewards given on <see cref="day"/>.</summary>
        [Preserve]
        public int grantedToday;

        /// <summary>The day the count above is for. See <see cref="GG.Unity.Timers.DailyReset"/>.</summary>
        [Preserve]
        public int day;
    }
}
