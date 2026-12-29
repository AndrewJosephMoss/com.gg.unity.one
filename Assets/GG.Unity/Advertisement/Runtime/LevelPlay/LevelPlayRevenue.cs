using Unity.Services.LevelPlay;

namespace GG.Unity.Advertisement.LevelPlay
{
    internal static class LevelPlayRevenue
    {
        /// <summary>LevelPlay calls this on a background thread: no Unity API in here.</summary>
        public static void Report(LevelPlayImpressionData data)
        {
            if (data == null)
            {
                return;
            }

            AdsManager.ReportRevenue(
                new AdRevenue(
                    data.AdFormat,
                    data.AdNetwork,
                    data.MediationAdUnitId,
                    data.Placement,
                    data.Revenue
                )
            );
        }
    }
}
