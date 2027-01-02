// Claude written tests
// Reading the US opt-out that Google UMP stores. A failure here means selling the data of a player
// who said no, or losing revenue from one who didn't.
// Tests are listed most important first.

using NUnit.Framework;

namespace GG.Unity.Advertisement.Ump.Tests
{
    public class UsPrivacyTests
    {
        /// <summary>
        /// Tests the values that UMP is known to write for each choice in its US states message.
        /// </summary>
        [Order(1)]
        [TestCase("DBABL~BVQVAAAAAg", true)] // opted out
        [TestCase("DBABL~BVQqAAAAAg", false)] // didn't opt out
        [TestCase("DBABL~BAAAAAAAAg", false)] // no choice yet
        [TestCase("", false)] // not in a US state with a privacy law
        [TestCase(null, false)]
        public void KnownValues_AreReadCorrectly(string gpp, bool optedOut)
        {
            Assert.That(UsPrivacy.IsOptedOut(gpp), Is.EqualTo(optedOut));
        }

        /// <summary>
        /// Tests that opting out of just one of sale, sharing and targeted advertising is enough.
        /// </summary>
        [Order(2)]
        [TestCase("DBABL~BVQaAAAAAg")] // sale: 01 10 10
        [TestCase("DBABL~BVQmAAAAAg")] // sharing: 10 01 10
        [TestCase("DBABL~BVQpAAAAAg")] // targeted advertising: 10 10 01
        public void EachOptOut_CountsByItself(string gpp)
        {
            Assert.That(UsPrivacy.IsOptedOut(gpp), Is.True);
        }

        /// <summary>
        /// Tests that a value this code can't read counts as opted out, the safe side if Google ever
        /// changes the format.
        /// </summary>
        [Order(3)]
        [TestCase("DBABBg~BVoYYYQg~BVQqAAAAAg")] // several sections
        [TestCase("DBABL~BVQqAAAAAg~BVQqAAAAAg")] // more than the header promises
        [TestCase("DBABBg~BVoYYYQg")] // a single state's section
        [TestCase("DBABL~DVQqAAAAAg")] // a newer version
        [TestCase("DBABL~BV")] // cut off
        [TestCase("DBABL~BVQ!AAAAAg")] // not valid
        public void UnknownFormats_CountAsOptedOut(string gpp)
        {
            Assert.That(UsPrivacy.IsOptedOut(gpp), Is.True);
        }
    }
}
