using UnityEngine;

namespace GG.Unity.Advertisement.Banners
{
    public class BannerAdOpportunityBehaviour : MonoBehaviour
    {
        [SerializeField]
        private bool declareOnEnable = true;

        [SerializeField]
        private BannerAds.Placement[] placements;

        private BannerAdOpportunity opportunity;
        public BannerAdOpportunity Opportunity =>
            opportunity ??= new BannerAdOpportunity(placements);

        private void OnEnable()
        {
            if (declareOnEnable)
            {
                DeclareOpportunity();
            }
        }

        private void OnDisable() => RescindOpportunity();

        public void DeclareOpportunity() => Opportunity.DeclareOpportunity();
        public void RescindOpportunity() => Opportunity.RescindOpportunity();
    }
}
