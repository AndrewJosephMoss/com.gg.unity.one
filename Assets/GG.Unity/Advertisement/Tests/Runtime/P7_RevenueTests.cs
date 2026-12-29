// Claude written tests
// Priority 7 of 7: revenue reporting. A failure here doesn't affect players, but makes analytics
// and attribution wrong.
// Tests are listed most important first.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.Tests
{
    public class P7_RevenueTests : AdsTestBase
    {
        private static AdRevenue Impression(string placement, double? usd = 0.01) =>
            new AdRevenue("REWARDED", "network", "unit", placement, usd);

        /// <summary>
        /// Tests that revenue reported on a background thread, as LevelPlay does, reaches
        /// listeners on the main thread with every value intact.
        /// </summary>
        [UnityTest, Order(1)]
        public IEnumerator RevenueFromABackgroundThread_ArrivesOnTheMainThread()
        {
            AdsRig rig = CreateRig().Activate();
            int mainThread = Thread.CurrentThread.ManagedThreadId;
            int deliveryThread = -1;
            AdRevenue received = default;
            rig.Manager.RevenueReported += revenue =>
            {
                deliveryThread = Thread.CurrentThread.ManagedThreadId;
                received = revenue;
            };

            var sdkThread = new Thread(
                () =>
                    AdsManager.ReportRevenue(
                        new AdRevenue("BANNER", "acme", "unit_7", "menu", 0.0123)
                    )
            );
            sdkThread.Start();
            sdkThread.Join();
            Assert.That(deliveryThread, Is.EqualTo(-1), "delivered straight from the SDK's thread");
            yield return WaitFor(() => deliveryThread != -1, "the revenue event");

            Assert.That(deliveryThread, Is.EqualTo(mainThread));
            Assert.That(received.Format, Is.EqualTo("BANNER"));
            Assert.That(received.Network, Is.EqualTo("acme"));
            Assert.That(received.AdUnitId, Is.EqualTo("unit_7"));
            Assert.That(received.Placement, Is.EqualTo("menu"));
            Assert.That(received.RevenueUsd, Is.EqualTo(0.0123));
        }

        /// <summary>
        /// Tests that every impression is delivered once and in order, including one for which
        /// the network gave no price.
        /// </summary>
        [UnityTest, Order(2)]
        public IEnumerator SeveralImpressions_ArriveOnceAndInOrder()
        {
            AdsRig rig = CreateRig().Activate();
            var received = new List<AdRevenue>();
            rig.Manager.RevenueReported += received.Add;

            AdsManager.ReportRevenue(Impression("a"));
            AdsManager.ReportRevenue(Impression("b", usd: null));
            AdsManager.ReportRevenue(Impression("c"));
            yield return WaitForThingsToSettle();

            Assert.That(
                received.ConvertAll(revenue => revenue.Placement),
                Is.EqualTo(new[] { "a", "b", "c" })
            );
            Assert.That(received[1].RevenueUsd, Is.Null);
        }

        /// <summary>
        /// Tests that an error in one listener, say analytics, doesn't hide the impression from
        /// the others, say attribution.
        /// </summary>
        [UnityTest, Order(3)]
        public IEnumerator ListenerThatThrows_DoesNotBlockTheOthers()
        {
            AdsRig rig = CreateRig().Activate();
            int received = 0;
            rig.Manager.RevenueReported += _ =>
                throw new InvalidOperationException("analytics failed");
            rig.Manager.RevenueReported += _ => received++;
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: analytics failed");

            AdsManager.ReportRevenue(Impression("a"));
            yield return WaitForThingsToSettle();

            Assert.That(received, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that a listener that throws on one impression still gets the following ones.
        /// </summary>
        [UnityTest, Order(4)]
        public IEnumerator ListenerThatThrows_StillGetsTheNextImpression()
        {
            AdsRig rig = CreateRig().Activate();
            var received = new List<string>();
            rig.Manager.RevenueReported += revenue =>
            {
                received.Add(revenue.Placement);
                if (revenue.Placement == "a")
                {
                    throw new InvalidOperationException("analytics failed");
                }
            };
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: analytics failed");

            AdsManager.ReportRevenue(Impression("a"));
            AdsManager.ReportRevenue(Impression("b"));
            yield return WaitForThingsToSettle();

            Assert.That(received, Is.EqualTo(new[] { "a", "b" }));
        }
    }
}
