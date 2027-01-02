// Claude written tests
// Reading the choices in Google UMP's European message. A failure here means personalised ads for a
// player who didn't allow them, or losing revenue from one who did.
// Tests are listed most important first.

using NUnit.Framework;

namespace GG.Unity.Advertisement.Ump.Tests
{
    public class EuropeanPrivacyTests
    {
        private const string AllPurposes = "11111111111";
        private const string AllPartners = "2~1.35~dv.";

        // Google is number 755.
        private static readonly string AllVendors = new string('1', 800);

        /// <summary>
        /// Tests that a player who refuses everything, or hasn't answered, gets non-personalised ads.
        /// </summary>
        [Order(1)]
        [TestCase("00000000000", "0", "2~~dv.1.35")]
        [TestCase("", "", "")]
        [TestCase(null, null, null)]
        public void NothingAccepted_IsNotPersonalised(string purposes, string vendors, string partners)
        {
            Assert.That(
                EuropeanPrivacy.AllowsPersonalised(1, purposes, vendors, partners),
                Is.False
            );
        }

        /// <summary>
        /// Tests that refusing any one of the three purposes that personalised ads need is enough.
        /// </summary>
        [Order(2)]
        [TestCase("01111111111")] // 1: store and read information on the device
        [TestCase("11011111111")] // 3: create a profile
        [TestCase("11101111111")] // 4: use a profile
        [TestCase("111")] // cut off
        public void MissingPurpose_IsNotPersonalised(string purposes)
        {
            Assert.That(
                EuropeanPrivacy.AllowsPersonalised(1, purposes, AllVendors, AllPartners),
                Is.False
            );
        }

        /// <summary>
        /// Tests that accepting everything allows personalised ads. "dv" and "dv." both mean that no
        /// partner was refused.
        /// </summary>
        [Order(3)]
        [TestCase("2~1.35~dv.")]
        [TestCase("2~1.35~dv")]
        public void EverythingAccepted_IsPersonalised(string partners)
        {
            Assert.That(
                EuropeanPrivacy.AllowsPersonalised(1, AllPurposes, AllVendors, partners),
                Is.True
            );
        }

        /// <summary>
        /// Tests that refusing one partner is enough. LevelPlay takes one yes for all networks, so a
        /// yes would include the refused one.
        /// </summary>
        [Order(4)]
        [TestCase("2~1~dv.35")] // one refused
        [TestCase("2~~dv.")] // none in the message
        [TestCase("1~1.35")] // the old format, which can't say who was refused
        [TestCase("3~1.35~dv.")] // a newer format
        [TestCase("")]
        public void PartnerNotAccepted_IsNotPersonalised(string partners)
        {
            Assert.That(
                EuropeanPrivacy.AllowsPersonalised(1, AllPurposes, AllVendors, partners),
                Is.False
            );
        }

        /// <summary>
        /// Tests that refusing only Google is enough, and that its place in the list is right.
        /// </summary>
        [Test, Order(5)]
        public void GoogleNotAccepted_IsNotPersonalised()
        {
            string allButGoogle = new string('1', 754) + "0" + new string('1', 45);

            Assert.That(
                EuropeanPrivacy.AllowsPersonalised(1, AllPurposes, allButGoogle, AllPartners),
                Is.False
            );
            Assert.That(
                EuropeanPrivacy.AllowsPersonalised(1, AllPurposes, new string('1', 754), AllPartners),
                Is.False
            );
        }

        /// <summary>
        /// Tests that players outside Europe, who are never asked, get personalised ads.
        /// </summary>
        [Test, Order(6)]
        public void OutsideEurope_IsPersonalised()
        {
            Assert.That(EuropeanPrivacy.AllowsPersonalised(0, "", "", ""), Is.True);
        }
    }
}
