using System.IO;
using GG.Unity.Advertisement.Interstitials;
using GG.Unity.Advertisement.Rewards;
using GG.Unity.Persistence;
using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// Starts the sample: loads the save, connects it to the ads, and opens the first panels.
    /// The Ads object in the scene starts by itself: its UmpConsentFlow lets Google UMP ask the
    /// player if necessary, then starts LevelPlay.
    /// </summary>
    public sealed class AdsShowcase : MonoBehaviour
    {
        // Use your own, and never change it after release: existing saves would stop loading.
        private const string Secret = "use-your-own-long-random-string";

        [SerializeField]
        private PanelManager panelManager;

        [Header("Panels")]
        [SerializeField]
        private AdsHudDefinition hud;

        [SerializeField]
        private AdsHomeDefinition home;

        private AdsManager ads;
        private ShowcaseGame game;

        private void Start()
        {
            string folder = Path.Combine(Application.persistentDataPath, "AdsShowcase");
            Directory.CreateDirectory(folder);
            game = new ShowcaseGame(new SaveFile(Path.Combine(folder, "save.dat"), Secret));

            ads = AdsManager.Instance;
            ads.RevenueReported += game.RecordRevenue;
            InterstitialAds.Instance.AdDisplayed += PauseSound;
            InterstitialAds.Instance.AdClosed += ResumeSound;

            // Without this line, a failed attempt never leads to a free reward.
            RewardAds.Instance.FreeRewards = game.CreateFreeRewardPolicy();

            panelManager.Service.Open(hud, game);
            panelManager.Service.Open(home, game);
        }

        private void OnDestroy()
        {
            // The ads object outlives the scene, so let go of it.
            if (ads != null)
            {
                ads.RevenueReported -= game.RecordRevenue;
                InterstitialAds.Instance.AdDisplayed -= PauseSound;
                InterstitialAds.Instance.AdClosed -= ResumeSound;
                RewardAds.Instance.FreeRewards = null;
            }

            ResumeSound();
            game?.Dispose();
        }

        private static void PauseSound() => AudioListener.pause = true;

        private static void ResumeSound() => AudioListener.pause = false;
    }
}
