// Claude written tests
// The retry timers. A failure here means retries that never come, or far too many of them.
// Tests are listed most important first.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.Remoting.Messaging;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Timers.Tests
{
    /// <summary>Something for BackOffTimer to run its coroutine on.</summary>
    public class TimerAnchor : MonoBehaviour { }

    public class BackOffTimerTests
    {
        private const float ShortestDelay = 0.5f; // both timers never wait less than this

        private GameObject item;
        private TimerAnchor anchor;
        private int calls;

        [SetUp]
        public void SetUp()
        {
            calls = 0;
            item = new GameObject("Timer under test");
            anchor = item.AddComponent<TimerAnchor>();
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(item);

        private BackOffTimer CreateTimer() => 
                new BackOffTimer(anchor, () => calls++, 
                    new BackOffTimerSettings (
                    ShortestDelay,
                    ShortestDelay,
                    0f
                )
            );
        

        /// <summary>
        /// Tests that the callback runs once, after the delay and not before, even if the timer is
        /// scheduled again while it's already pending.
        /// </summary>
        [UnityTest, Order(1)]
        public IEnumerator Schedule_RunsTheCallbackOnceAfterTheDelay()
        {
            BackOffTimer timer = CreateTimer();

            timer.Schedule();
            timer.Schedule();
            Assert.That(timer.IsPending, Is.True);
            Assert.That(timer.AttemptCount, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(ShortestDelay / 2);
            Assert.That(calls, Is.Zero, "ran too early");

            yield return new WaitForSecondsRealtime(ShortestDelay * 2);
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(timer.IsPending, Is.False);
        }

        /// <summary>
        /// Tests that the timer can be used again after its object was switched off during a delay.
        /// Unity stops the coroutine then; the timer used to count as pending for good and ignore
        /// every later Schedule.
        /// </summary>
        [UnityTest, Order(2)]
        public IEnumerator SwitchingTheObjectOffAndOn_DoesNotLeaveTheTimerStuck()
        {
            BackOffTimer timer = CreateTimer();
            timer.Schedule();

            item.SetActive(false);
            yield return new WaitForSecondsRealtime(ShortestDelay * 1.5f);
            item.SetActive(true);
            Assert.That(calls, Is.Zero);
            Assert.That(timer.IsPending, Is.False);

            timer.Schedule();
            yield return new WaitForSecondsRealtime(ShortestDelay * 1.5f);
            Assert.That(calls, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a cancelled timer stays silent, and that Reset also restarts the backoff.
        /// </summary>
        [UnityTest, Order(3)]
        public IEnumerator CancelAndReset_StopThePendingCallback()
        {
            BackOffTimer timer = CreateTimer();

            timer.Schedule();
            timer.Cancel();
            Assert.That(timer.IsPending, Is.False);
            Assert.That(timer.AttemptCount, Is.EqualTo(1));

            timer.Schedule();
            timer.Reset();
            Assert.That(timer.IsPending, Is.False);
            Assert.That(timer.AttemptCount, Is.Zero);

            yield return new WaitForSecondsRealtime(ShortestDelay * 1.5f);
            Assert.That(calls, Is.Zero);
        }

        /// <summary>
        /// Tests the delays themselves: they double, stop at the maximum, never drop below half a
        /// second, and start again after Reset. Uses the async timer, whose wait can be replaced.
        /// </summary>
        [UnityTest, Order(4)]
        public IEnumerator Delays_DoubleUpToTheMaximum()
        {
            var delays = new List<double>();
            var timer = new BackOffTimerAsync(
                () => calls++,
                baseDelaySeconds: 0.3f,
                maxDelaySeconds: 2f,
                jitterFraction: 0f,
                delay: (wait, _) =>
                {
                    delays.Add(Math.Round(wait.TotalSeconds, 2));
                    return Task.CompletedTask;
                }
            );

            for (int i = 1; i <= 6; i++)
            {
                if (i == 6)
                {
                    timer.Reset();
                }
                timer.Schedule();
                yield return WaitForCalls(i);
            }

            Assert.That(delays, Is.EqualTo(new[] { 0.5, 0.6, 1.2, 2, 2, 0.5 }));
        }

        /// <summary>
        /// Tests that the async timer stays silent if it's cancelled when the delay is already over
        /// but the callback hasn't run yet, and that it can be used again.
        /// </summary>
        [UnityTest, Order(5)]
        public IEnumerator AsyncTimer_CancelledAtTheLastMoment_StaysSilent()
        {
            var wait = new TaskCompletionSource<bool>();
            var timer = new BackOffTimerAsync(() => calls++, delay: (_, __) => wait.Task);

            timer.Schedule();
            var finish = new Thread(() => wait.SetResult(true));
            finish.Start();
            finish.Join();
            timer.Cancel();
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(calls, Is.Zero);
            Assert.That(timer.IsPending, Is.False);

            timer.Schedule();
            yield return WaitForCalls(1);
        }

        private IEnumerator WaitForCalls(int expected)
        {
            float deadline = Time.realtimeSinceStartup + 5f;
            while (calls < expected && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(calls, Is.EqualTo(expected));
        }
    }
}
