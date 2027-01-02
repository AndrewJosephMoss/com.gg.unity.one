namespace GG.Unity.Advertisement.Ump
{
    /// <summary>
    /// Reads the player's choices in UMP's European message, which UMP stores as IAB TCF values.
    /// </summary>
    public static class EuropeanPrivacy
    {
        public const string AppliesKey = "IABTCF_gdprApplies";
        public const string PurposesKey = "IABTCF_PurposeConsents";
        public const string VendorsKey = "IABTCF_VendorConsents";
        public const string PartnersKey = "IABTCF_AddtlConsent";

        // Google's number in https://iabeurope.eu/vendor-list-tcf/
        private const int Google = 755;

        /// <summary>
        /// True if the player accepted everything that personalised ads need, or if European law
        /// doesn't apply. A partial yes, and anything this can't read, counts as no.
        /// </summary>
        /// <param name="gdprApplies">1 if European law applies.</param>
        /// <param name="purposes">A 1 or 0 for each purpose, starting with purpose 1.</param>
        /// <param name="vendors">A 1 or 0 for each vendor on the IAB's list, starting with 1.</param>
        /// <param name="partners">
        /// Partners that aren't on that list, such as ironSource and Unity Ads. "2~1.35~dv.9" means
        /// 1 and 35 were accepted, and 9 wasn't.
        /// </param>
        public static bool AllowsPersonalised(
            int gdprApplies,
            string purposes,
            string vendors,
            string partners
        )
        {
            if (gdprApplies != 1)
            {
                return true;
            }

            // https://developers.google.com/admob/unity/privacy/ad-serving-modes
            // Other purposes can also rest on legitimate interest; ad networks check those themselves.
            return IsAccepted(purposes, 1) // store and read information on the device
                && IsAccepted(purposes, 3) // create a profile for personalised ads
                && IsAccepted(purposes, 4) // use that profile
                && IsAccepted(vendors, Google)
                && AcceptedEveryPartner(partners);
        }

        private static bool IsAccepted(string choices, int number) =>
            choices != null && choices.Length >= number && choices[number - 1] == '1';

        // https://support.google.com/admob/answer/9681920
        private static bool AcceptedEveryPartner(string partners)
        {
            string[] parts = (partners ?? "").Split('~');
            return parts.Length == 3
                && parts[0] == "2"
                && parts[1].Length > 0
                && (parts[2] == "dv" || parts[2] == "dv.");
        }
    }
}
