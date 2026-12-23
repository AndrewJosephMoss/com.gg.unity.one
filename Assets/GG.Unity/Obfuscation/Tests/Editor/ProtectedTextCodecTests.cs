/* Claude created tests */
using System;
using NUnit.Framework;

namespace GG.Unity.Obfuscation.Tests
{
    public class ProtectedTextCodecTests
    {
        private const string Secret = "test-secret";
        private const string Json = "{\"coins\":100,\"name\":\"J\u00fcrgen\"}";

        // Json encoded with Secret in format version 1. If Format_HasNotChanged fails,
        // existing players' data would stop loading. Don't just update this value.
        private const string EncodedV1 =
            "ARWwTVLJqVtMTrG62+mWfFn6IwDS8u2m7l0SU/web5R1NkKu5mIvvb3UOtkcvdkB42q4psz67T2dJo9RFl42";

        private readonly ProtectedTextCodec codec = new ProtectedTextCodec(Secret);

        [TestCase("")]
        [TestCase("a")]
        [TestCase(Json)]
        [TestCase("\u65e5\u672c\u8a9e \ud83d\ude80")]
        public void RoundTrip(string text)
        {
            string decoded;
            Assert.IsTrue(codec.TryDecode(codec.Encode(text), out decoded));
            Assert.AreEqual(text, decoded);
        }

        [Test]
        public void Format_HasNotChanged()
        {
            Assert.AreEqual(EncodedV1, Convert.ToBase64String(codec.Encode(Json)));

            string decoded;
            Assert.IsTrue(codec.TryDecode(Convert.FromBase64String(EncodedV1), out decoded));
            Assert.AreEqual(Json, decoded);
        }

        [Test]
        public void EditingAnyByte_IsRejected()
        {
            byte[] original = codec.Encode(Json);
            for (int i = 0; i < original.Length; i++)
            {
                byte[] edited = (byte[])original.Clone();
                edited[i] ^= 1;
                AssertRejected(edited);
            }
        }

        [Test]
        public void Truncating_IsRejected()
        {
            byte[] original = codec.Encode(Json);
            for (int length = 0; length < original.Length; length++)
            {
                byte[] truncated = new byte[length];
                Array.Copy(original, truncated, length);
                AssertRejected(truncated);
            }
        }

        [Test]
        public void NullData_IsRejected()
        {
            AssertRejected(null);
        }

        [Test]
        public void DifferentSecret_IsRejected()
        {
            AssertRejected(new ProtectedTextCodec("another-secret").Encode(Json));
        }

        [Test]
        public void TryDecode_DoesNotModifyInput()
        {
            byte[] data = codec.Encode(Json);
            byte[] copy = (byte[])data.Clone();
            string decoded;
            codec.TryDecode(data, out decoded);
            CollectionAssert.AreEqual(copy, data);
        }

        [Test]
        public void InvalidArguments_Throw()
        {
            Assert.Throws<ArgumentException>(() => new ProtectedTextCodec(null));
            Assert.Throws<ArgumentException>(() => new ProtectedTextCodec(""));
            Assert.Throws<ArgumentNullException>(() => codec.Encode(null));
        }

        private void AssertRejected(byte[] data)
        {
            string decoded;
            Assert.IsFalse(codec.TryDecode(data, out decoded));
            Assert.IsNull(decoded);
        }
    }
}
