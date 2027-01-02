// Claude written tests
// Priority 5 of 6: banner ads. A failure here means banners over screens that shouldn't have one,
// or missing where they should be.
// Tests are listed most important first.

using System;
using System.Collections;
using System.Collections.Generic;
using GG.Unity.Advertisement.Banners;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Placement = GG.Unity.Advertisement.Banners.BannerAds.Placement;

namespace GG.Unity.Advertisement.Tests
{
    public class P5_BannerTests : AdsTestBase
    {
        /// <summary>
        /// Tests that a banner nobody wants any more by the time it loads is never shown.
        /// </summary>
        [Test, Order(1)]
        public void BannerNoLongerWantedWhenItLoads_NeverAppears()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            var opportunity = new BannerAdOpportunity(Placement.Top);

            opportunity.DeclareOpportunity();
            opportunity.RescindOpportunity();
            rig.Banners.FinishLoad(Placement.Top);

            Assert.That(rig.Banners.ShowCalls, Is.Zero);
            Assert.That(rig.Banners.Visible, Is.Empty);
        }

        /// <summary>
        /// Tests the normal life of a banner: requested when declared, visible only once loaded,
        /// hidden when rescinded, and shown again without a new request.
        /// </summary>
        [Test, Order(2)]
        public void Banner_FollowsItsOpportunity()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            var opportunity = new BannerAdOpportunity(Placement.Bottom);
            Assert.That(rig.Banners.Requests, Is.Empty, "requested although nobody wants it");

            opportunity.DeclareOpportunity();
            Assert.That(rig.Banners.Requests, Is.EqualTo(new[] { Placement.Bottom }));
            Assert.That(rig.Banners.Visible, Is.Empty, "shown before it loaded");

            rig.Banners.FinishLoad(Placement.Bottom);
            Assert.That(rig.Banners.Visible, Is.EquivalentTo(new[] { Placement.Bottom }));

            opportunity.RescindOpportunity();
            Assert.That(rig.Banners.Visible, Is.Empty);

            opportunity.DeclareOpportunity();
            Assert.That(rig.Banners.Visible, Is.EquivalentTo(new[] { Placement.Bottom }));
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests that when two screens want the same banner, it stays until both have let go.
        /// </summary>
        [Test, Order(3)]
        public void SharedBanner_StaysUntilTheLastOpportunityIsRescinded()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            var first = new BannerAdOpportunity(Placement.Top);
            var second = new BannerAdOpportunity(Placement.Top);
            first.DeclareOpportunity();
            second.DeclareOpportunity();
            rig.Banners.FinishLoad(Placement.Top);

            first.RescindOpportunity();
            Assert.That(rig.Banners.Visible, Does.Contain(Placement.Top));

            second.RescindOpportunity();
            Assert.That(rig.Banners.Visible, Is.Empty);
        }

        /// <summary>
        /// Tests that opportunities declared before the ads object exists, or before the SDK is
        /// ready, are honoured later, and that ones rescinded in the meantime are not.
        /// </summary>
        [Test, Order(4)]
        public void OpportunitiesDeclaredTooEarly_ArePickedUpLater()
        {
            var kept = new BannerAdOpportunity(Placement.Top);
            var withdrawn = new BannerAdOpportunity(Placement.Bottom);
            kept.DeclareOpportunity();
            withdrawn.DeclareOpportunity();
            withdrawn.RescindOpportunity();

            AdsRig rig = CreateRig().Activate();
            Assert.That(rig.Banners.Requests, Is.Empty, "requested before the SDK was ready");
            rig.Manager.SetPrivacy(default);
            rig.Sdk.Succeed();

            Assert.That(rig.Banners.Requests, Is.EqualTo(new[] { Placement.Top }));
        }

        /// <summary>
        /// Tests that a failed banner load is retried while the banner is wanted, and not
        /// after it has been rescinded.
        /// </summary>
        [UnityTest, Order(5)]
        public IEnumerator FailedLoad_IsRetriedOnlyWhileWanted()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            var opportunity = new BannerAdOpportunity(Placement.Top);
            opportunity.DeclareOpportunity();

            rig.Banners.FailLoad(Placement.Top);
            yield return WaitFor(() => rig.Banners.Requests.Count == 2, "the retry");

            rig.Banners.FailLoad(Placement.Top);
            opportunity.RescindOpportunity();
            yield return WaitForThingsToSettle();
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that opening, closing and reopening screens during a retry delay sends no extra
        /// requests, and that the banner is still requested when the delay is over.
        /// </summary>
        [UnityTest, Order(6)]
        public IEnumerator ScreenChangesDuringARetryDelay_WaitForTheSchedule()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            var first = new BannerAdOpportunity(Placement.Top);
            var second = new BannerAdOpportunity(Placement.Top);
            first.DeclareOpportunity();
            rig.Banners.FailLoad(Placement.Top);

            second.DeclareOpportunity();
            second.RescindOpportunity();
            first.RescindOpportunity();
            first.DeclareOpportunity();
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(1));

            yield return WaitFor(() => rig.Banners.Requests.Count == 2, "the scheduled retry");
        }

        /// <summary>
        /// Tests that disabling the banner component, such as when its screen closes, hides the
        /// banner.
        /// </summary>
        [Test, Order(7)]
        public void DisablingTheBannerComponent_HidesTheBanner()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            GameObject screen = Track(new GameObject("Screen"));
            screen.SetActive(false);
            var behaviour = screen.AddComponent<BannerAdOpportunityBehaviour>();
            Fields.Set(behaviour, "placements", new[] { Placement.Bottom });

            screen.SetActive(true);
            rig.Banners.FinishLoad(Placement.Bottom);
            Assert.That(rig.Banners.Visible, Does.Contain(Placement.Bottom));

            screen.SetActive(false);
            Assert.That(rig.Banners.Visible, Is.Empty);
        }

        /// <summary>
        /// Tests that the UI is told exactly when a banner covers part of the screen: when it appears,
        /// is hidden, is thrown away for a new consent choice, and when the ads object is destroyed.
        /// </summary>
        [Test, Order(8)]
        public void VisibilityChanges_AreReportedOnce()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            var reports = new List<string>();
            rig.Banners.VisibilityChanged += (_, __) => throw new InvalidOperationException("bad UI");
            rig.Banners.VisibilityChanged += (placement, visible) =>
                reports.Add($"{placement} {visible} {rig.Banners.GetHeight(placement)}");
            for (int i = 0; i < 6; i++)
            {
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: bad UI");
            }
            var opportunity = new BannerAdOpportunity(Placement.Top);

            opportunity.DeclareOpportunity();
            Assert.That(reports, Is.Empty, "reported before it was visible");
            rig.Banners.FinishLoad(Placement.Top);
            rig.Banners.FinishLoad(Placement.Top); // an automatic refresh
            Assert.That(rig.Banners.IsVisible(Placement.Top), Is.True);
            opportunity.RescindOpportunity();
            opportunity.DeclareOpportunity();
            rig.Manager.SetPrivacy(default);
            Assert.That(rig.Banners.IsVisible(Placement.Top), Is.False);
            rig.Banners.FinishLoad(Placement.Top);
            UnityEngine.Object.DestroyImmediate(rig.Root);

            Assert.That(
                reports,
                Is.EqualTo(
                    new[]
                    {
                        "Top True 100",
                        "Top False 0",
                        "Top True 100",
                        "Top False 0",
                        "Top True 100",
                        "Top False 0",
                    }
                )
            );
        }

        /// <summary>
        /// Tests that a banner without an ad unit ID stays off without repeated requests, while
        /// the other banner keeps working.
        /// </summary>
        [Test, Order(9)]
        public void BannerWithoutAnAdUnit_StaysOffAndTheOtherWorks()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            rig.Banners.WithoutAdUnit.Add(Placement.Top);

            new BannerAdOpportunity(Placement.Top, Placement.Bottom).DeclareOpportunity();
            new BannerAdOpportunity(Placement.Top, Placement.Bottom).DeclareOpportunity();
            rig.Banners.FinishLoad(Placement.Bottom);

            Assert.That(
                rig.Banners.Requests,
                Is.EqualTo(new[] { Placement.Top, Placement.Bottom })
            );
            Assert.That(rig.Banners.Visible, Is.EquivalentTo(new[] { Placement.Bottom }));
        }

        /// <summary>
        /// Tests that the SDK's own automatic refreshes, successful or not, leave a visible banner
        /// alone.
        /// </summary>
        [UnityTest, Order(10)]
        public IEnumerator AutomaticRefreshes_DoNotDisturbTheBanner()
        {
            AdsRig rig = CreateRig().ActivateAndInitialise();
            new BannerAdOpportunity(Placement.Top).DeclareOpportunity();
            rig.Banners.FinishLoad(Placement.Top);

            rig.Banners.FinishLoad(Placement.Top);
            rig.Banners.FailLoad(Placement.Top);
            yield return WaitForThingsToSettle();

            Assert.That(rig.Banners.ShowCalls, Is.EqualTo(1));
            Assert.That(rig.Banners.Requests.Count, Is.EqualTo(1));
            Assert.That(rig.Banners.Visible, Does.Contain(Placement.Top));
        }
    }
}
