// Claude written tests
// Shared fakes and helpers. There are no tests in this file.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;

namespace GG.Unity.Advertisement.Tests
{
    // The fakes use properties, not public fields: Unity serialises public fields and would, for
    // example, turn a null string into an empty one.

    /// <summary>An ad SDK whose init result the test decides.</summary>
    public class FakeInitialisation : AdvertisementInitialisation
    {
        /// <summary>Every call the SDK received, in order: "subscribe", "consent", "init", "dispose".</summary>
        public readonly List<string> Calls = new List<string>();
        public readonly List<AdConsent> ReceivedConsents = new List<AdConsent>();
        public Exception ThrowOnApplyConsent { get; set; }
        public Exception ThrowOnInitialise { get; set; }

        public int InitCalls => Calls.FindAll(call => call == "init").Count;
        public AdConsent LastConsent => ReceivedConsents[ReceivedConsents.Count - 1];

        protected override void ApplyConsent(AdConsent consent)
        {
            if (ThrowOnApplyConsent != null)
            {
                throw ThrowOnApplyConsent;
            }
            Calls.Add("consent");
            ReceivedConsents.Add(consent);
        }

        protected override void InitialiseProvider() => Calls.Add("subscribe");

        protected override void Initialise()
        {
            Calls.Add("init");
            if (ThrowOnInitialise != null)
            {
                throw ThrowOnInitialise;
            }
        }

        protected override void DisposeProvider() => Calls.Add("dispose");

        public void Succeed() => NotifyInitialisationSucceeded();

        public void Fail(bool retry) => NotifyInitialisationFailed(retry);
    }

    public class FakeRewardAds : RewardAds
    {
        public bool Ready { get; set; }
        public bool PlacementCapped { get; set; }
        public int LoadCalls { get; set; }
        public int ShowCalls { get; set; }
        public int DisposeCalls { get; set; }
        public Exception ThrowOnInitialise { get; set; }
        public Exception ThrowOnShow { get; set; }

        public override bool IsReady => Ready;

        public override bool IsPlacementCapped(string placementName) => PlacementCapped;

        protected override bool InitialiseProvider()
        {
            if (ThrowOnInitialise != null)
            {
                throw ThrowOnInitialise;
            }
            return true;
        }

        protected override void LoadAd() => LoadCalls++;

        protected override void ShowAd(string placementName)
        {
            ShowCalls++;
            Ready = false;
            if (ThrowOnShow != null)
            {
                throw ThrowOnShow;
            }
        }

        protected override void DisposeProvider()
        {
            DisposeCalls++;
            Ready = false;
        }

        public void FinishLoad()
        {
            Ready = true;
            NotifyLoadSucceeded();
        }

        public void FailLoad() => NotifyLoadFailed();

        public void FailShow() => NotifyShowFailed();

        public void Reward() => NotifyAdRewarded();

        public void Close() => NotifyAdClosed();
    }

    public class FakeInterstitialAds : InterstitialAds
    {
        public bool Ready { get; set; }
        public int LoadCalls { get; set; }
        public int ShowCalls { get; set; }
        public int DisposeCalls { get; set; }
        public string LastPlacement { get; set; }

        public override bool IsReady => Ready;

        protected override bool InitialiseProvider() => true;

        protected override void LoadAd() => LoadCalls++;

        protected override void ShowAd(string placementName)
        {
            ShowCalls++;
            LastPlacement = placementName;
            Ready = false;
        }

        protected override void DisposeProvider()
        {
            DisposeCalls++;
            Ready = false;
        }

        public void FinishLoad()
        {
            Ready = true;
            NotifyLoadSucceeded();
        }

        public void FailLoad() => NotifyLoadFailed();

        public void Display() => NotifyAdDisplayed();

        public void FailShow() => NotifyShowFailed();

        public void Close() => NotifyAdClosed();
    }

    public class FakeBannerAds : BannerAds
    {
        public readonly List<Placement> Requests = new List<Placement>();
        public readonly HashSet<Placement> Visible = new HashSet<Placement>();
        public readonly HashSet<Placement> WithoutAdUnit = new HashSet<Placement>();
        public readonly List<Placement> Destroyed = new List<Placement>();
        public int ShowCalls { get; set; }

        protected override bool LoadBanner(Placement placement)
        {
            Requests.Add(placement);
            return !WithoutAdUnit.Contains(placement);
        }

        protected override void ShowBanner(Placement placement)
        {
            ShowCalls++;
            Visible.Add(placement);
        }

        protected override void HideBanner(Placement placement) => Visible.Remove(placement);

        protected override void DestroyBanner(Placement placement)
        {
            Destroyed.Add(placement);
            Visible.Remove(placement);
        }

        public void FinishLoad(Placement placement) => NotifyLoadSucceeded(placement);

        public void FailLoad(Placement placement) => NotifyLoadFailed(placement);
    }

    /// <summary>A consent screen that stays open until the test answers it.</summary>
    public class FakeConsentProvider : ConsentProvider
    {
        private TaskCompletionSource<bool?> answer;

        public bool OwnsConsent { get; set; }
        public int TimesAsked { get; set; }
        public Exception ThrowOnRequest { get; set; }

        public override bool ManagesOwnConsent => OwnsConsent;

        public override Task<bool?> RequestConsentAsync(CancellationToken cancellationToken)
        {
            TimesAsked++;
            if (ThrowOnRequest != null)
            {
                throw ThrowOnRequest;
            }
            answer = new TaskCompletionSource<bool?>();
            return answer.Task;
        }

        /// <param name="choice">True = accept, false = decline, null = closed without choosing.</param>
        public void Answer(bool? choice) => answer.SetResult(choice);
    }

    public class FakeRewardAdButton : RewardAdButton
    {
        public bool Online { get; set; } = true;
        public bool ShowsLoading { get; set; }
        public int Granted { get; set; }
        public int GrantedWithoutAd { get; set; }
        public int Failed { get; set; }
        public int OfflineNotices { get; set; }

        public bool IsWaiting => IsWaitingForAd;

        protected override bool IsInternetReachable() => Online;

        protected override void SetAdLoadingState(bool isLoading) => ShowsLoading = isLoading;

        public void CountEvents()
        {
            RewardGranted ??= new UnityEvent();
            RewardGrantedDueToFailedAttempts ??= new UnityEvent();
            AdFailed ??= new UnityEvent();
            InternetAvailabilityNotDetected ??= new UnityEvent();

            RewardGranted.AddListener(() => Granted++);
            RewardGrantedDueToFailedAttempts.AddListener(() => GrantedWithoutAd++);
            AdFailed.AddListener(() => Failed++);
            InternetAvailabilityNotDetected.AddListener(() => OfflineNotices++);
        }
    }

    /// <summary>One fully wired ads object, like the LevelPlayAds prefab but with fakes.</summary>
    public sealed class AdsRig
    {
        public readonly GameObject Root;
        public readonly AdsManager Manager;
        public readonly FakeInitialisation Sdk;
        public readonly FakeRewardAds Rewards;
        public readonly FakeInterstitialAds Interstitials;
        public readonly InterstitialAdsController InterstitialController;
        public readonly FakeBannerAds Banners;
        public readonly FakeConsentProvider ConsentScreen;
        public readonly ConsentFlow Consent;

        /// <summary>The object is still inactive, so a test can configure it before Awake runs.</summary>
        public AdsRig()
        {
            Root = new GameObject("Ads under test");
            Root.SetActive(false);

            Sdk = Root.AddComponent<FakeInitialisation>();
            Rewards = Root.AddComponent<FakeRewardAds>();
            Interstitials = Root.AddComponent<FakeInterstitialAds>();
            InterstitialController = Root.AddComponent<InterstitialAdsController>();
            Banners = Root.AddComponent<FakeBannerAds>();
            ConsentScreen = Root.AddComponent<FakeConsentProvider>();
            Consent = Root.AddComponent<ConsentFlow>();
            Manager = Root.AddComponent<AdsManager>();

            Sdk.InitialisationComplete ??= new UnityEvent<AdvertisementInitialisation>();
            Sdk.InitialisationFailed ??= new UnityEvent<AdvertisementInitialisation>();

            Fields.Set(Manager, "initialisation", Sdk);
            Fields.Set(Manager, "rewardAds", Rewards);
            Fields.Set(Manager, "interstitialAds", Interstitials);
            Fields.Set(Manager, "interstitialAdsController", InterstitialController);
            Fields.Set(Manager, "bannerAds", Banners);
            Fields.Set(InterstitialController, "interstitialAds", Interstitials);
            Fields.Set(Consent, "provider", ConsentScreen);
            Fields.Set(Consent, "resolveOnStart", false);
            Fields.Set(Consent, "requestIosTrackingAuthorisation", false);

            SetRetryDelay(0.05f);
        }

        public void SetRetryDelay(float seconds)
        {
            foreach (var component in new MonoBehaviour[] { Sdk, Rewards, Interstitials, Banners })
            {
                Fields.Set(component, "baseRetryDelaySeconds", seconds);
                Fields.Set(component, "maxRetryDelaySeconds", seconds);
                Fields.Set(component, "jitterFraction", 0f);
            }
        }

        public AdsRig Activate()
        {
            Root.SetActive(true);
            return this;
        }

        /// <summary>Activate, answer consent and let the SDK initialise. The first loads are then pending.</summary>
        public AdsRig ActivateAndInitialise(bool personalised = true)
        {
            Activate();
            Manager.SetConsent(new AdConsent(personalised, false, false));
            Sdk.Succeed();
            return this;
        }
    }

    /// <summary>Sets the package's private [SerializeField] values, as the Inspector would.</summary>
    public static class Fields
    {
        public static void Set(object target, string name, object value)
        {
            for (Type type = target.GetType(); type != null; type = type.BaseType)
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
    }

    /// <summary>
    /// Clean PlayerPrefs before each test, the developer's own values back afterwards, and no
    /// objects left between tests.
    /// </summary>
    public abstract class AdsTestBase
    {
        // Repeated here on purpose: renaming one of these keys would make every existing
        // player lose the stored value, so a rename should make tests fail.
        protected const string ConsentDecisionKey = "gg_ads_consent_personalised";
        protected const string ConsentVersionKey = "gg_ads_consent_policy_version";
        protected const string ConsentDateKey = "gg_ads_consent_decided_utc_ticks";
        protected const string LastInterstitialKey = "interstitial_last_show_time_ticks_utc";

        protected const string TestAttemptsPath = "gg_ads_tests_attempts_";

        private static readonly string[] intKeys = { ConsentDecisionKey, ConsentVersionKey };
        private static readonly string[] stringKeys = { ConsentDateKey, LastInterstitialKey };

        private readonly Dictionary<string, int> savedInts = new Dictionary<string, int>();
        private readonly Dictionary<string, string> savedStrings = new Dictionary<string, string>();
        private readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void PrepareCleanState()
        {
            Assert.That(
                AdsManager.Instance == null,
                "The project already has an AdsManager running (created by a bootstrap script?). Turn that off for test runs."
            );

            savedInts.Clear();
            savedStrings.Clear();
            foreach (string key in intKeys)
            {
                if (PlayerPrefs.HasKey(key))
                {
                    savedInts[key] = PlayerPrefs.GetInt(key);
                }
            }
            foreach (string key in stringKeys)
            {
                if (PlayerPrefs.HasKey(key))
                {
                    savedStrings[key] = PlayerPrefs.GetString(key);
                }
            }
            DeleteTestedKeys();
        }

        [TearDown]
        public void RestoreState()
        {
            foreach (GameObject item in created)
            {
                if (item != null)
                {
                    UnityEngine.Object.DestroyImmediate(item);
                }
            }
            created.Clear();

            DeleteTestedKeys();
            foreach (KeyValuePair<string, int> entry in savedInts)
            {
                PlayerPrefs.SetInt(entry.Key, entry.Value);
            }
            foreach (KeyValuePair<string, string> entry in savedStrings)
            {
                PlayerPrefs.SetString(entry.Key, entry.Value);
            }
            PlayerPrefs.Save();
        }

        private static void DeleteTestedKeys()
        {
            foreach (string key in intKeys)
            {
                PlayerPrefs.DeleteKey(key);
            }
            foreach (string key in stringKeys)
            {
                PlayerPrefs.DeleteKey(key);
            }
            foreach (string suffix in new[] { "count", "free_day", "free_count" })
            {
                PlayerPrefs.DeleteKey(TestAttemptsPath + suffix);
            }
        }

        protected GameObject Track(GameObject item)
        {
            created.Add(item);
            return item;
        }

        protected AdsRig CreateRig()
        {
            var rig = new AdsRig();
            Track(rig.Root);
            return rig;
        }

        protected FakeRewardAdButton CreateButton(
            float maxWaitSeconds = 1000f,
            int attemptsForFreeReward = 3,
            int maxFreeRewardsPerDay = 3,
            bool grantIfUnavailable = true,
            string placement = ""
        )
        {
            GameObject item = Track(new GameObject("Reward button under test"));
            item.SetActive(false);
            var button = item.AddComponent<FakeRewardAdButton>();
            Fields.Set(button, "attemptsBasePath", TestAttemptsPath);
            Fields.Set(button, "maxWaitSeconds", maxWaitSeconds);
            Fields.Set(button, "attemptsRequiredForReward", attemptsForFreeReward);
            Fields.Set(button, "maxFreeRewardsPerDay", maxFreeRewardsPerDay);
            Fields.Set(button, "grantRewardIfAdUnavailable", grantIfUnavailable);
            Fields.Set(button, "placementName", placement);
            button.CountEvents();
            item.SetActive(true);
            return button;
        }

        protected static void StoreConsentDate(DateTime utc) =>
            PlayerPrefs.SetString(ConsentDateKey, utc.Ticks.ToString());

        protected static IEnumerator WaitFor(
            Func<bool> condition,
            string description,
            float timeoutSeconds = 5f
        )
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                {
                    Assert.Fail($"Timed out waiting for: {description}.");
                }
                yield return null;
            }
        }

        /// <summary>Long enough for a queued continuation or a due retry to have run.</summary>
        protected static IEnumerator WaitForThingsToSettle()
        {
            yield return new WaitForSecondsRealtime(0.3f);
        }
    }
}
