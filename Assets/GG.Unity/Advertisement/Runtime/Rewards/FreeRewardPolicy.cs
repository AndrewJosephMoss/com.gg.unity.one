using System;
using GG.Unity.Timers;

namespace GG.Unity.Advertisement.Rewards
{
    /// <summary>
    /// Gives a free reward after several failed attempts to show an ad, up to a daily limit.
    /// Optional: assign one to <see cref="RewardAdFlow.FreeRewards"/>, or leave that null.
    ///
    /// Knows nothing about saving. It changes its state only through the function it is given,
    /// so your game decides where the state lives:
    /// <code>
    /// new FreeRewardPolicy(3, 3, change => save.Update(data => change(data.freeRewards)));
    /// </code>
    /// </summary>
    public sealed class FreeRewardPolicy
    {
        private readonly int attemptsRequired;
        private readonly int maxPerDay;
        private readonly Action<Action<FreeRewardState>> updateState;
        private readonly Func<DateTime> utcNow;

        /// <param name="attemptsRequired">The failed attempt that pays out: 3 = the third.</param>
        /// <param name="maxPerDay">Most free rewards per day (UTC). 0 = no limit.</param>
        /// <param name="updateState">Runs the given change on the saved state, then saves it.</param>
        /// <param name="utcNow">Where the time comes from. Defaults to the device clock, which
        /// players can change; pass your server's time if you have it.</param>
        public FreeRewardPolicy(
            int attemptsRequired,
            int maxPerDay,
            Action<Action<FreeRewardState>> updateState,
            Func<DateTime> utcNow = null
        )
        {
            if (attemptsRequired < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(attemptsRequired), "Must be at least 1");
            }
            if (maxPerDay < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maxPerDay), "Can't be negative");
            }

            this.attemptsRequired = attemptsRequired;
            this.maxPerDay = maxPerDay;
            this.updateState = updateState ?? throw new ArgumentNullException(nameof(updateState));
            this.utcNow = utcNow ?? (() => DateTime.UtcNow);
        }

        /// <summary>
        /// Counts a failed attempt. Returns true if the player should now get a free reward; that
        /// reward has then already been counted and saved.
        /// </summary>
        public bool RecordFailedAttempt()
        {
            bool granted = false;
            updateState(state =>
            {
                if (DailyReset.TryAdvance(ref state.day, utcNow()))
                {
                    state.grantedToday = 0;
                }

                state.failedAttempts++;
                if (state.failedAttempts < attemptsRequired)
                {
                    return;
                }

                state.failedAttempts = 0;
                if (maxPerDay > 0 && state.grantedToday >= maxPerDay)
                {
                    return;
                }

                state.grantedToday++;
                granted = true;
            });
            return granted;
        }

        /// <summary>An ad was really shown, so earlier failures no longer count.</summary>
        public void RecordAdShown() => updateState(state => state.failedAttempts = 0);
    }
}
