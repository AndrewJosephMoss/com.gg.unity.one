namespace GG.Unity.Advertisement.Ump
{
    /// <summary>
    /// Reads the player's choice in UMP's US states message. UMP stores it as an IAB GPP string,
    /// which LevelPlay doesn't read, so it has to be passed on.
    /// </summary>
    public static class UsPrivacy
    {
        public const string StorageKey = "IABGPP_HDR_GppString";

        // The header for "only the US national section follows", the one UMP uses.
        private const string UsNationalHeader = "DBABL";

        private const string Base64Url =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";

        /// <summary>
        /// True if the player opted out of sale, sharing or targeted advertising. False if they didn't,
        /// or if no US law applies. Anything this can't read counts as opted out.
        /// </summary>
        public static bool IsOptedOut(string gppString)
        {
            if (string.IsNullOrEmpty(gppString))
            {
                return false;
            }

            string[] sections = gppString.Split('~');
            if (sections.Length == 1)
            {
                return false; // a header without sections: no US law applies
            }

            if (sections.Length != 2 || sections[0] != UsNationalHeader)
            {
                return true;
            }

            // Field order: https://github.com/InteractiveAdvertisingBureau/Global-Privacy-Platform
            // Six bits of version, six notices of two bits, then the three opt-outs of two bits.
            // 0 = not applicable, 1 = opted out, 2 = didn't opt out.
            string section = sections[1];
            int version = ReadSixBits(section, 0);
            int optOuts = ReadSixBits(section, 3);
            if (version < 1 || version > 2 || optOuts < 0)
            {
                return true;
            }

            return IsOne(optOuts >> 4) || IsOne(optOuts >> 2) || IsOne(optOuts);
        }

        private static bool IsOne(int bits) => (bits & 0b11) == 1;

        /// <summary>Every character holds six bits. -1 if it's missing or invalid.</summary>
        private static int ReadSixBits(string text, int index) =>
            index < text.Length ? Base64Url.IndexOf(text[index]) : -1;
    }
}
