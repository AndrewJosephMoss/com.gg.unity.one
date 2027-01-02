namespace GG.Unity.Advertisement
{
    /// <summary>
    /// The privacy settings that the ad SDK has to be told. Ads are non-personalised unless every
    /// permission for personalised ones is there.
    /// </summary>
    public readonly struct AdPrivacy
    {
        /// <summary>
        /// Ads may be personalised. Never true for a child or after a sale opt-out.
        /// </summary>
        public bool IsPersonalised { get; }

        /// <summary>The player must be treated as a child (COPPA / Google Play Families).</summary>
        public bool IsChildDirected { get; }

        /// <summary>The player opted out of the sale or sharing of their data (US state laws).</summary>
        public bool SaleOptOut { get; }

        public AdPrivacy(bool isChildDirected, bool saleOptOut, bool allowsPersonalised = false)
        {
            IsPersonalised = allowsPersonalised && !isChildDirected && !saleOptOut;
            IsChildDirected = isChildDirected;
            SaleOptOut = saleOptOut;
        }

        public override string ToString() =>
            $"AdPrivacy(personalised:{IsPersonalised}, child:{IsChildDirected}, sale opt-out:{SaleOptOut})";
    }
}
