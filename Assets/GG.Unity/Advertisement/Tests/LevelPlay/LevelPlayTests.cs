// Claude written tests
// The LevelPlay provider: only the parts that need no ad from the SDK. The shared behaviour of all
// ad formats is covered by the package's own tests.
// Tests are listed most important first.

using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.TestTools;

namespace GG.Unity.Advertisement.LevelPlay.Tests
{
    public class LevelPlayTests
    {
        private GameObject item;

        [SetUp]
        public void CreateObject() => item = new GameObject("LevelPlay under test");

        [TearDown]
        public void DestroyObject() => Object.DestroyImmediate(item);

        private static void SetField(object target, string name, object value)
        {
            for (var type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(
                    name,
                    BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly
                );
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
            }
            Assert.Fail($"{target.GetType().Name} no longer has a field called '{name}'. Update the test.");
        }

        /// <summary>
        /// Tests that a missing app key is reported as one failure and not retried forever.
        /// </summary>
        [UnityTest, Order(1)]
        public IEnumerator MissingAppKey_FailsOnceWithoutRetrying()
        {
            LogAssert.ignoreFailingMessages = true; // missing IDs are logged as errors on purpose
            var initialisation = item.AddComponent<LevelPlayInitialisation>();
            SetField(initialisation, "baseRetryDelaySeconds", 0.05f);
            SetField(initialisation, "maxRetryDelaySeconds", 0.05f);
            initialisation.InitialisationFailed ??= new UnityEvent<AdvertisementInitialisation>();
            int failures = 0;
            initialisation.InitialisationFailed.AddListener(_ => failures++);

            initialisation.BeginInitialisation(default);
            yield return new WaitForSecondsRealtime(0.8f); // BackOffTimer waits at least 0.5

            Assert.That(failures, Is.EqualTo(1));
            Assert.That(initialisation.IsInitialised, Is.False);
        }

        /// <summary>
        /// Tests that rewarded ads and interstitials without an ad unit ID stay off quietly:
        /// showing one does nothing and throws nothing.
        /// </summary>
        [Test, Order(2)]
        public void MissingAdUnitIds_LeaveTheFormatsOff()
        {
            LogAssert.ignoreFailingMessages = true; // missing IDs are logged as errors on purpose
            var rewards = item.AddComponent<LevelPlayRewardAds>();
            var interstitials = item.AddComponent<LevelPlayInterstitialAds>();

            ((IAdFormat)rewards).Initialise();
            ((IAdFormat)interstitials).Initialise();

            Assert.That(rewards.IsReady, Is.False);
            Assert.DoesNotThrow(() => rewards.Request(_ => { }));
            Assert.That(rewards.IsShowing, Is.False);
            Assert.That(interstitials.IsReady, Is.False);
            Assert.DoesNotThrow(() => interstitials.ShowInterstitialAd());
            Assert.That(interstitials.IsShowing, Is.False);
        }

        /// <summary>
        /// Tests that every ID comes from its own field for the current platform, so no two are
        /// swapped. On platforms LevelPlay doesn't support, every ID must be empty.
        /// </summary>
        [Test, Order(3)]
        public void Ids_ComeFromTheRightFieldForThisPlatform()
        {
            var ids = ScriptableObject.CreateInstance<LevelPlayIdsProvider>();
            string[] fields =
            {
                "androidAppId",
                "androidTopBannerId",
                "androidBottomBannerId",
                "androidInterstitialAdId",
                "androidRewardAdId",
                "appleAppId",
                "iosTopBannerId",
                "iosBottomBannerId",
                "iosInterstitialAdId",
                "iosRewardAdId",
            };
            foreach (string field in fields)
            {
                SetField(ids, field, field);
            }

            string[] actual =
            {
                ids.AppId,
                ids.TopBannerAdUnitId,
                ids.BottomBannerAdUnitId,
                ids.InterstitialAdUnitId,
                ids.RewardedAdUnitId,
            };
            Object.DestroyImmediate(ids);

#if UNITY_ANDROID
            string[] expected =
            {
                "androidAppId",
                "androidTopBannerId",
                "androidBottomBannerId",
                "androidInterstitialAdId",
                "androidRewardAdId",
            };
#elif UNITY_IOS
            string[] expected =
            {
                "appleAppId",
                "iosTopBannerId",
                "iosBottomBannerId",
                "iosInterstitialAdId",
                "iosRewardAdId",
            };
#else
            string[] expected = { "", "", "", "", "" };
#endif
            Assert.That(actual, Is.EqualTo(expected));
        }

        /// <summary>
        /// Tests the conversion from LevelPlay's banner sizes to pixels, with the density of real
        /// screens. Too small, and the banner covers part of the game's UI.
        /// </summary>
        [Order(4)]
#if UNITY_IOS
        [TestCase(326f, 2f)] // iPhone 11, 2x
        [TestCase(460f, 3f)] // iPhone 15, 3x
        [TestCase(476f, 3f)] // iPhone 13 mini, 3x
        [TestCase(264f, 2f)] // iPad Pro, 2x
#else
        [TestCase(160f, 1f)]
        [TestCase(420f, 2.625f)] // Pixel 8
        [TestCase(480f, 3f)]
#endif
        [TestCase(0f, 1f)] // unknown
        public void BannerSizes_AreConvertedToPixels(float dpi, float expected)
        {
            MethodInfo convert = typeof(LevelPlayBannerAds).GetMethod(
                "PixelsPerUnit",
                BindingFlags.Static | BindingFlags.NonPublic
            );
            Assert.That(convert, Is.Not.Null, "PixelsPerUnit was renamed. Update the test.");

            Assert.That(convert.Invoke(null, new object[] { dpi }), Is.EqualTo(expected));
        }

        /// <summary>
        /// Tests which init errors the package retries: not the ones LevelPlay retries by itself,
        /// not the ones a retry can't fix, but anything else.
        /// </summary>
        [Order(5)]
        [TestCase(520, false)] // LevelPlay retries: no internet
        [TestCase(2070, false)] // LevelPlay retries: request failed
        [TestCase(2080, false)] // LevelPlay retries: invalid response
        [TestCase(2090, false)] // LevelPlay retries: decryption failed
        [TestCase(2100, false)] // LevelPlay retries: no response key
        [TestCase(2010, false)] // pointless: invalid app key
        [TestCase(2110, false)] // pointless: request rejected
        [TestCase(510, true)] // internal SDK error
        [TestCase(99999, true)] // unknown error
        public void InitErrors_AreRetriedOnlyWhenItHelps(int errorCode, bool expected)
        {
            MethodInfo shouldRetry = typeof(LevelPlayInitialisation).GetMethod(
                "ShouldRetry",
                BindingFlags.Static | BindingFlags.NonPublic
            );
            Assert.That(shouldRetry, Is.Not.Null, "ShouldRetry was renamed. Update the test.");

            Assert.That(shouldRetry.Invoke(null, new object[] { errorCode }), Is.EqualTo(expected));
        }
    }
}
