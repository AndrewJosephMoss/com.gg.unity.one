using System;

namespace GG.Unity.Advertisement.Banners
{
    /// <summary>Whoever declares this must also rescind it, or the banner stays up.</summary>
    public class BannerAdOpportunity
    {
        public BannerAds.Placement[] Placements { get; }

        public BannerAdOpportunity(params BannerAds.Placement[] placements)
        {
            Placements = placements ?? Array.Empty<BannerAds.Placement>();
        }

        public void DeclareOpportunity() => BannerAds.Declare(this);
        public void RescindOpportunity() => BannerAds.Rescind(this);
    }
}
