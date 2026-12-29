// Claude written tests
// Priority 2 of 7: the stored consent decision. A failure here can mean relying on consent that
// is missing, outdated or given for another privacy policy.
// Tests are listed most important first.

using System;
using NUnit.Framework;
using UnityEngine;

namespace GG.Unity.Advertisement.Tests
{
    public class P2_ConsentStoreTests : AdsTestBase
    {
        /// <summary>
        /// Tests that both answers are read back exactly as given.
        /// </summary>
        [Order(1)]
        [TestCase(true)]
        [TestCase(false)]
        public void SavedDecision_IsReadBack(bool decision)
        {
            ConsentStore.Save(3, decision);

            Assert.That(ConsentStore.TryLoad(3, 365, out bool stored), Is.True);
            Assert.That(stored, Is.EqualTo(decision));
        }

        /// <summary>
        /// Tests that consent given for another policy version is not reused, and that the out
        /// value never says "accepted" when loading fails.
        /// </summary>
        [Order(2)]
        [TestCase(1)]
        [TestCase(3)]
        public void DecisionForAnotherPolicyVersion_IsRejected(int askedVersion)
        {
            ConsentStore.Save(2, true);

            Assert.That(ConsentStore.TryLoad(askedVersion, 365, out bool stored), Is.False);
            Assert.That(stored, Is.False);
        }

        /// <summary>
        /// Tests both sides of the expiry limit: just inside is accepted, just outside is not.
        /// </summary>
        [Order(3)]
        [TestCase(29.9, true)]
        [TestCase(30.1, false)]
        public void DecisionExpires_AfterTheConfiguredNumberOfDays(double ageInDays, bool valid)
        {
            ConsentStore.Save(1, true);
            StoreConsentDate(DateTime.UtcNow.AddDays(-ageInDays));

            Assert.That(ConsentStore.TryLoad(1, 30, out _), Is.EqualTo(valid));
        }

        /// <summary>
        /// Tests that a new player, with nothing stored, has no decision.
        /// </summary>
        [Test, Order(4)]
        public void NothingStored_IsNotADecision()
        {
            Assert.That(ConsentStore.TryLoad(1, 0, out bool stored), Is.False);
            Assert.That(stored, Is.False);
            Assert.That(ConsentStore.DecidedAtUtc, Is.Null);
        }

        /// <summary>
        /// Tests that a decision dated in the future is rejected, so moving the device clock can't
        /// keep a decision alive.
        /// </summary>
        [Test, Order(5)]
        public void DecisionFromTheFuture_IsRejected()
        {
            ConsentStore.Save(1, true);
            StoreConsentDate(DateTime.UtcNow.AddDays(2));

            Assert.That(ConsentStore.TryLoad(1, 30, out _), Is.False);
        }

        /// <summary>
        /// Tests that Clear removes the decision and its date, so the player is asked again.
        /// </summary>
        [Test, Order(6)]
        public void Clear_RemovesTheDecision()
        {
            ConsentStore.Save(1, true);

            ConsentStore.Clear();

            Assert.That(ConsentStore.TryLoad(1, 0, out _), Is.False);
            Assert.That(ConsentStore.DecidedAtUtc, Is.Null);
        }

        /// <summary>
        /// Tests that a missing, unreadable or impossible date counts as expired when decisions can
        /// expire. An impossible one used to throw, so the player was never asked again.
        /// </summary>
        [Order(7)]
        [TestCase("")]
        [TestCase("not a number")]
        [TestCase("-1")]
        [TestCase("9000000000000000000")]
        public void DecisionWithoutAReadableDate_IsRejected(string storedDate)
        {
            ConsentStore.Save(1, true);
            PlayerPrefs.SetString(ConsentDateKey, storedDate);

            Assert.That(ConsentStore.TryLoad(1, 365, out _), Is.False);
        }

        /// <summary>
        /// Tests that 0 days means a decision never expires.
        /// </summary>
        [Test, Order(8)]
        public void ZeroDays_MeansNeverExpires()
        {
            ConsentStore.Save(1, true);
            StoreConsentDate(DateTime.UtcNow.AddYears(-20));

            Assert.That(ConsentStore.TryLoad(1, 0, out bool stored) && stored, Is.True);
        }
    }
}
