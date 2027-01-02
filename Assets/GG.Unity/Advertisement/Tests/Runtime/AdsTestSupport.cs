// Claude written tests
// Shared fakes and helpers. There are no tests in this file.

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using GG.Unity.Advertisement.Rewards;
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
        /// <summary>Every call the SDK received, in order: "subscribe", "privacy", "init", "dispose".</summary>
        public readonly List<string> Calls = new List<string>();
        public readonly List<AdPrivacy> ReceivedPrivacy = new List<AdPrivacy>();
        public Exception ThrowOnApplyPrivacy { get; set; }
        public Exception ThrowOnInitialise { get; set; }

        public int InitCalls => Calls.FindAll(call => call == "init").Count;
        public AdPrivacy LastPrivacy => ReceivedPrivacy[ReceivedPrivacy.Count - 1];

        protected override void ApplyPrivacy(AdPrivacy privacy)
        {
            if (ThrowOnApplyPrivacy != null)
            {
                throw ThrowOnApplyPrivacy;
            }
            Calls.Add("privacy");
            ReceivedPrivacy.Add(privacy);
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
        public string LastPlacement { get; set; }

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
            LastPlacement = placementName;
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

        protected override float MeasureHeight(Placement placement) => 100f;

        public void FinishLoad(Placement placement) => NotifyLoadSucceeded(placement);

        public void FailLoad(Placement placement) => NotifyLoadFailed(placement);
    }

    /// <summary>A consent platform that takes its time until the test answers for the player.</summary>
    public class FakeConsentFlow : ConsentFlow
    {
        private TaskCompletionSource<ConsentState> answer;

        public int TimesAsked { get; private set; }
        public int TimesOptionsShown { get; private set; }
        public bool AskedAsChild { get; private set; }
        public Exception ThrowOnAsk { get; set; }

        protected override Task<ConsentState> AskIfRequiredAsync(bool childDirected)
        {
            TimesAsked++;
            AskedAsChild = childDirected;
            if (ThrowOnAsk != null)
            {
                throw ThrowOnAsk;
            }
            answer = new TaskCompletionSource<ConsentState>();
            return answer.Task;
        }

        protected override Task<ConsentState> ShowPrivacyOptionsAsync()
        {
            TimesOptionsShown++;
            answer = new TaskCompletionSource<ConsentState>();
            return answer.Task;
        }

        public void Answer(
            bool canRequestAds,
            bool needsButton = false,
            bool saleOptOut = false,
            bool allowsPersonalised = false
        ) =>
            answer.SetResult(
                new ConsentState(canRequestAds, needsButton, saleOptOut, allowsPersonalised)
            );
    }

    public class FakeRewardAdFlow : RewardAdFlow
    {
        public bool Online { get; set; } = true;

        protected override bool IsInternetReachable() => Online;
    }

    /// <summary>Records what one or more reward requests reported.</summary>
    public class RewardLog
    {
        public readonly List<RewardAdEnd> Ends = new List<RewardAdEnd>();

        public int FromAds { get; private set; }
        public int Free { get; private set; }

        public void OnReward(RewardSource source)
        {
            if (source == RewardSource.Ad)
            {
                FromAds++;
            }
            else
            {
                Free++;
            }
        }

        public void OnEnded(RewardAdEnd end) => Ends.Add(end);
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
        public readonly FakeConsentFlow Consent;
        public readonly FakeRewardAdFlow RewardFlow;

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
            Consent = Root.AddComponent<FakeConsentFlow>();
            Manager = Root.AddComponent<AdsManager>();
            RewardFlow = Root.AddComponent<FakeRewardAdFlow>();

            Sdk.InitialisationComplete ??= new UnityEvent<AdvertisementInitialisation>();
            Sdk.InitialisationFailed ??= new UnityEvent<AdvertisementInitialisation>();

            Fields.Set(Manager, "initialisation", Sdk);
            Fields.Set(Manager, "rewardAds", Rewards);
            Fields.Set(Manager, "interstitialAds", Interstitials);
            Fields.Set(Manager, "interstitialAdsController", InterstitialController);
            Fields.Set(Manager, "bannerAds", Banners);
            Fields.Set(InterstitialController, "interstitialAds", Interstitials);
            Fields.Set(Consent, "resolveOnStart", false);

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

        /// <summary>Activate, allow ads and let the SDK initialise. The first loads are then pending.</summary>
        public AdsRig ActivateAndInitialise()
        {
            Activate();
            Manager.SetPrivacy(default);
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
        // Repeated here on purpose: renaming the key would make every existing player lose the
        // stored value, so a rename should make tests fail.
        protected const string LastInterstitialKey = "interstitial_last_show_time_ticks_utc";

        private readonly List<GameObject> created = new List<GameObject>();
        private string savedInterstitialTime;

        [SetUp]
        public void PrepareCleanState()
        {
            Assert.That(
                AdsManager.Instance == null,
                "The project already has an AdsManager running (created by a bootstrap script?). Turn that off for test runs."
            );

            savedInterstitialTime = PlayerPrefs.HasKey(LastInterstitialKey)
                ? PlayerPrefs.GetString(LastInterstitialKey)
                : null;
            PlayerPrefs.DeleteKey(LastInterstitialKey);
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

            PlayerPrefs.DeleteKey(LastInterstitialKey);
            if (savedInterstitialTime != null)
            {
                PlayerPrefs.SetString(LastInterstitialKey, savedInterstitialTime);
            }
            PlayerPrefs.Save();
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

        /// <summary>
        /// Long enough for a queued continuation or a due retry to have run. BackOffTimer never
        /// waits less than 0.5 seconds, so a shorter wait would miss an unwanted retry.
        /// </summary>
        protected static IEnumerator WaitForThingsToSettle()
        {
            yield return new WaitForSecondsRealtime(0.8f);
        }
    }
}
