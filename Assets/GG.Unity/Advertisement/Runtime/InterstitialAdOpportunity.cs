using UnityEngine;

namespace GG.Unity.Advertisement
{
    public class InterstitialAdOpportunity : MonoBehaviour
    {
        [SerializeField]
        private bool declareOnAwake;

        [SerializeField]
        private bool overrideMinWaitTime;

        [SerializeField, Tooltip("Optional placement name, exactly as in the ad SDK's dashboard.")]
        private string placementName;

        private void Awake()
        {
            if (declareOnAwake)
            {
                DeclareInterstitialAdOpportunity();
            }
        }

        public void DeclareInterstitialAdOpportunity()
        {
            AdsManager manager = AdsManager.Instance;
            if (manager == null || manager.InterstitialAdsController == null)
            {
                return; // interstitials are optional
            }

            manager.InterstitialAdsController.DeclareInterstitialAdOpportunity(
                overrideMinWaitTime,
                placementName
            );
        }
    }
}
