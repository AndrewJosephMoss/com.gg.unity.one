// Claude written tests
// DailyReset decides when daily limits start again. A failure here gives players too much, or
// takes a day away from them.
// Tests are listed most important first.

using System;
using NUnit.Framework;

namespace GG.Unity.Timers.Tests
{
    public class DailyResetTests
    {
        private static readonly DateTime Noon = new DateTime(2030, 5, 10, 12, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Tests that a new day is reported exactly once, however often it is checked.
        /// </summary>
        [Test, Order(1)]
        public void NewDay_IsReportedOnce()
        {
            int day = 0;
            Assert.That(DailyReset.TryAdvance(ref day, Noon), Is.True, "first use");
            Assert.That(DailyReset.TryAdvance(ref day, Noon.AddHours(5)), Is.False, "same day");

            Assert.That(DailyReset.TryAdvance(ref day, Noon.AddDays(1)), Is.True, "next day");
            Assert.That(DailyReset.TryAdvance(ref day, Noon.AddDays(1)), Is.False, "next day, again");
        }

        /// <summary>
        /// Tests that setting the clock back, and then right again, doesn't count as a new day.
        /// </summary>
        [Test, Order(2)]
        public void ClockSetBackAndForth_IsNotANewDay()
        {
            int day = 0;
            DailyReset.TryAdvance(ref day, Noon);

            Assert.That(DailyReset.TryAdvance(ref day, Noon.AddDays(-3)), Is.False);
            Assert.That(DailyReset.TryAdvance(ref day, Noon), Is.False);
            Assert.That(DailyReset.TryAdvance(ref day, Noon.AddDays(1)), Is.True);
        }

        /// <summary>
        /// Tests that the day changes exactly at midnight, not 24 hours after the last use.
        /// </summary>
        [Test, Order(3)]
        public void DayChanges_AtMidnight()
        {
            DateTime midnight = Noon.Date.AddDays(1);
            int day = 0;
            DailyReset.TryAdvance(ref day, midnight.AddSeconds(-2));

            Assert.That(DailyReset.TryAdvance(ref day, midnight.AddTicks(-1)), Is.False);
            Assert.That(DailyReset.TryAdvance(ref day, midnight), Is.True);
        }

        /// <summary>
        /// Tests that coming back after several days counts as one new day.
        /// </summary>
        [Test, Order(4)]
        public void SeveralDaysAway_IsOneNewDay()
        {
            int day = 0;
            DailyReset.TryAdvance(ref day, Noon);

            Assert.That(DailyReset.TryAdvance(ref day, Noon.AddDays(30)), Is.True);
            Assert.That(DailyReset.TryAdvance(ref day, Noon.AddDays(30)), Is.False);
        }

        /// <summary>
        /// Tests the documented way to reset at another hour: 04:00 by passing the time minus 4.
        /// </summary>
        [Test, Order(5)]
        public void ShiftedTime_MovesTheResetHour()
        {
            DateTime fourOClock = Noon.Date.AddDays(1).AddHours(4);
            int day = 0;
            DailyReset.TryAdvance(ref day, Noon.AddHours(-4));

            DateTime before = fourOClock.AddMinutes(-1);
            Assert.That(DailyReset.TryAdvance(ref day, before.AddHours(-4)), Is.False);
            Assert.That(DailyReset.TryAdvance(ref day, fourOClock.AddHours(-4)), Is.True);
        }
    }
}
