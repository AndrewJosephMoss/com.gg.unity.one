using UnityEngine;

namespace GG.Unity.Advertisement.LevelPlay
{
    [CreateAssetMenu(
        fileName = "LevelPlayIdsProvider",
        menuName = "GG.Unity/Advertisement/LevelPlay/LevelPlayIdsProvider"
    )]
    public class LevelPlayIdsProvider
        : ScriptableObject,
            ILevelPlayAppIdProvider,
            ILevelPlayBannerAdUnitIdProvider,
            ILevelPlayInterstitialAdUnitIdProvider,
            ILevelPlayRewardedAdUnitIdProvider
    {
        // Every field exists on every platform. Behind an #if, Unity drops the other platform's
        // values whenever the asset is saved.
        [Header("Android")]
        [SerializeField]
        private string androidAppId = "";

        [SerializeField]
        private string androidTopBannerId = "";

        [SerializeField]
        private string androidBottomBannerId = "";

        [SerializeField]
        private string androidInterstitialAdId = "";

        [SerializeField]
        private string androidRewardAdId = "";

        [Header("iOS")]
        [SerializeField]
        private string appleAppId = "";

        [SerializeField]
        private string iosTopBannerId = "";

        [SerializeField]
        private string iosBottomBannerId = "";

        [SerializeField]
        private string iosInterstitialAdId = "";

        [SerializeField]
        private string iosRewardAdId = "";

        public string AppId => ForPlatform(androidAppId, appleAppId);
        public string TopBannerAdUnitId => ForPlatform(androidTopBannerId, iosTopBannerId);
        public string BottomBannerAdUnitId => ForPlatform(androidBottomBannerId, iosBottomBannerId);
        public string InterstitialAdUnitId =>
            ForPlatform(androidInterstitialAdId, iosInterstitialAdId);
        public string RewardedAdUnitId => ForPlatform(androidRewardAdId, iosRewardAdId);

        /// <summary>Empty on platforms LevelPlay doesn't support. The caller reports missing IDs.</summary>
        private static string ForPlatform(string android, string ios)
        {
#if UNITY_ANDROID
            return android;
#elif UNITY_IOS
            return ios;
#else
            return "";
#endif
        }
    }

    public interface ILevelPlayAppIdProvider
    {
        string AppId { get; }
    }

    public interface ILevelPlayBannerAdUnitIdProvider
    {
        string TopBannerAdUnitId { get; }
        string BottomBannerAdUnitId { get; }
    }

    public interface ILevelPlayInterstitialAdUnitIdProvider
    {
        string InterstitialAdUnitId { get; }
    }

    public interface ILevelPlayRewardedAdUnitIdProvider
    {
        string RewardedAdUnitId { get; }
    }
}
