using UnityEngine;

namespace GG.Unity.Advertisement.Interstitials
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
            InterstitialAdsController controller = InterstitialAdsController.Instance;
            if (controller == null)
            {
                return; // interstitials are optional
            }

            controller.DeclareInterstitialAdOpportunity(overrideMinWaitTime, placementName);
        }
    }
}
