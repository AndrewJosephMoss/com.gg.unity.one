using System;
using System.Security.Cryptography;
using System.Text;

namespace GG.Unity.Obfuscation
{
    /// <summary>
    /// Turns text into bytes that aren't readable in a text editor and are rejected
    /// if they have been edited or corrupted.
    ///
    /// Layout: [1 byte version][32 byte HMAC-SHA256 of payload][scrambled UTF-8 payload]
    /// </summary>
    public sealed class ProtectedTextCodec
    {
        private const byte FormatVersion = 1;
        private const int TagOffset = 1;
        private const int TagLength = 32;
        private const int PayloadOffset = TagOffset + TagLength;

        private readonly byte[] macKey;
        private readonly byte[] scrambleKey;

        /// <param name="secret">Any long random string. Never change it after release:
        /// data encoded with the old secret would no longer decode.</param>
        public ProtectedTextCodec(string secret)
        {
            if (string.IsNullOrEmpty(secret))
            {
                throw new ArgumentException("Secret is required", nameof(secret));
            }

            using (SHA256 sha = SHA256.Create())
            {
                macKey = sha.ComputeHash(Encoding.UTF8.GetBytes("mac:" + secret));
                scrambleKey = sha.ComputeHash(Encoding.UTF8.GetBytes("scramble:" + secret));
            }
        }

        /// <summary>Encodes text. An empty string is valid; null is not.</summary>
        public byte[] Encode(string text)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            byte[] payload = Encoding.UTF8.GetBytes(text);
            byte[] data = new byte[PayloadOffset + payload.Length];

            data[0] = FormatVersion;
            for (int i = 0; i < payload.Length; i++)
            {
                data[PayloadOffset + i] = Scramble(payload[i], i);
            }

            Buffer.BlockCopy(ComputeTag(data), 0, data, TagOffset, TagLength);
            return data;
        }

        /// <summary>
        /// Returns false, with text set to null, if the data is null, truncated, edited,
        /// corrupted, or was encoded with another secret or format version.
        /// Never throws for bad data and never modifies the input array.
        /// </summary>
        public bool TryDecode(byte[] data, out string text)
        {
            text = null;
            if (data == null || data.Length < PayloadOffset || data[0] != FormatVersion)
            {
                return false;
            }

            byte[] expected = ComputeTag(data);
            for (int i = 0; i < TagLength; i++)
            {
                if (data[TagOffset + i] != expected[i]) return false;
            }

            byte[] payload = new byte[data.Length - PayloadOffset];
            for (int i = 0; i < payload.Length; i++)
            {
                payload[i] = Scramble(data[PayloadOffset + i], i);
            }

            text = Encoding.UTF8.GetString(payload);
            return true;
        }

        private byte[] ComputeTag(byte[] data)
        {
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                return hmac.ComputeHash(data, PayloadOffset, data.Length - PayloadOffset);
            }
        }

        // XOR undoes itself, so this both scrambles and unscrambles. It only hides the text;
        // the HMAC is what rejects edits.
        private byte Scramble(byte value, int index)
        {
            return (byte)(value ^ scrambleKey[index % scrambleKey.Length]);
        }
    }
}
