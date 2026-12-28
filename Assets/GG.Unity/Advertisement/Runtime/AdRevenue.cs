namespace GG.Unity.Advertisement
{
    /// <summary>One paid ad impression, for forwarding to analytics or attribution.</summary>
    public readonly struct AdRevenue
    {
        /// <summary>The ad format as the SDK names it, e.g. "REWARDED".</summary>
        public string Format { get; }

        /// <summary>The network that filled the impression.</summary>
        public string Network { get; }

        public string AdUnitId { get; }
        public string Placement { get; }

        /// <summary>Estimated revenue in US dollars, or null if the network didn't report it.</summary>
        public double? RevenueUsd { get; }

        public AdRevenue(
            string format,
            string network,
            string adUnitId,
            string placement,
            double? revenueUsd
        )
        {
            Format = format;
            Network = network;
            AdUnitId = adUnitId;
            Placement = placement;
            RevenueUsd = revenueUsd;
        }

        public override string ToString() =>
            $"AdRevenue({Format}, {Network}, placement:{Placement}, usd:{RevenueUsd})";
    }
}
