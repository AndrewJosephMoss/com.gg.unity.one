# GG Unity Advertisement

Needs GG.Unity.Timers 1.1.0 or later.

## LevelPlay

LevelPlay support is part of the package. It switches on when `com.unity.services.levelplay` 9.5.0 or later is installed, and then also needs GG.Unity.Serialization.

1. Create an ID asset (**Create > GG.Unity > Advertisement > LevelPlay > LevelPlayIdsProvider**) and fill in the IDs from your LevelPlay dashboard.
2. Add `Runtime/LevelPlay/LevelPlayAds.prefab` to your first scene and assign the ID asset to its four LevelPlay components.
3. Set up consent, below. The prefab needs it.

Set the build target to Android or iOS, also in the Editor. On other targets the IDs are empty and ads stay off.

## Consent: Google UMP

Google's User Messaging Platform (UMP) decides who has to be asked, shows the messages and remembers the answers, on Android and iOS. `UmpConsentFlow`, on the prefab, runs it at every launch and starts LevelPlay only once UMP allows ads.

| The player | Ads |
|---|---|
| hasn't answered yet, where an answer is required | none |
| refused, or accepted only a part | non-personalised |
| accepted everything | personalised |
| is somewhere no answer is required | personalised |
| opted out in a US state, or is a child | non-personalised |

**In Unity**

1. Install the Google Mobile Ads plugin, `com.google.ads.mobile` 11.0.0 or later, as a package (OpenUPM). A .unitypackage install isn't detected.
2. Install LevelPlay's AdMob adapter in **Ads Mediation > LevelPlay Network Manager**.
3. In **Assets > Google Mobile Ads > Settings**, enter the AdMob app ID for each platform, and for iOS the text for Apple's tracking prompt.
4. Make sure that the plugin and the adapter use the same version of Google's ad SDK, because both bring it along. Plugin 11.8.0 and adapter 5.39.0.0 both use iOS 13.13.0 and Android Next-Gen 1.7.0. For other versions, compare their change logs.
5. For Android, turn on **Switch Google Mobile Ads Android architecture** in the same settings and choose **Upgrade to the GMA Next-Gen SDK**. Adapters from 5.10.0 on use that SDK; the plugin doesn't by default.

**In AdMob, under Privacy & messaging**

1. Add your game twice, once for Android and once for iOS.
2. Create and publish for both: a European regulations message and a US states message. For iOS also an IDFA explainer: UMP then shows Apple's tracking prompt too.
3. Add every ad network you use in LevelPlay to the ad partners of the European message. Don't forget ironSource and Unity Ads. The package can't tell if one is missing: LevelPlay would pass a player's yes on to a network they were never asked about, or that network may not serve ads.
4. Under **Settings > Account information**, leave **Programmatic limited ads** on. Those are the ads for players who refuse everything.

**In your game**

Show a button in your settings while `NeedsPrivacyButton` is true:

```csharp
ConsentFlow consent = AdsManager.Instance.GetComponent<ConsentFlow>();
privacyButton.visible = consent.NeedsPrivacyButton;      // again after every consent.Updated
privacyButton.clicked += consent.ShowPrivacyOptions;
```

A player who starts the game offline for the first time gets no ads. Call `consent.ResolveConsent()` when your main menu opens to try again. It does nothing if ads are allowed already.

**Testing**

Set Debug Geography on `UmpConsentFlow` to see the messages for a region. On a device, also add the hashed device ID that UMP writes to the device log. Both are ignored in release builds. In the Editor, UMP shows a placeholder that needs a uGUI EventSystem in the scene to be clickable; without a Debug Geography it shows nothing and allows ads. The placeholder doesn't store the player's choices, so test those on a device: the log line that starts with `[ConsentFlow]` shows the result.

**What goes where**

`UmpConsentFlow` reads the player's choices from UMP's storage and tells LevelPlay: personalised or not (`SetGDPRConsent`), and US opt-outs (`SetCCPA`). LevelPlay takes one answer for all networks, so refusing a single partner means non-personalised ads from all of them. LevelPlay also reads the European choices from UMP by itself.

What a network shows when ads are non-personalised, if anything, is up to that network.

To use another certified consent platform, derive from `ConsentFlow`. Ads stay non-personalised unless your `ConsentState` allows more.

## Sample: Ads Showcase (UI Toolkit + LevelPlay)

A portrait scene that covers the whole package: consent, rewarded ads with free rewards, interstitials, banners and revenue. It needs Unity 6000.5, LevelPlay, the Google Mobile Ads plugin, and the GG.Unity.UserInterface (3.2.0 or later), GG.Unity.Persistence and GG.Unity.Serialization packages.

Open `AdsShowcase.unity`, set the build target to Android or iOS and the Game view to a portrait resolution, and press Play. In the Editor, LevelPlay shows mock ads and accepts any ID. For a device, fill in `Settings/ShowcaseLevelPlayIds.asset`, and create the placements `Home` and `Shop` in your dashboard, or clear the placement names in the UXML.

To try it on a device:

1. Do the setup under **Consent: Google UMP**, with app IDs from your own AdMob account. The build stops if the app ID is empty, and without a published message European players get no ads.
2. Fill in `Settings/ShowcaseLevelPlayIds.asset` as described above. It contains made-up IDs that only work in the Editor.
3. Make `AdsShowcase.unity` the first scene in the build, set the default orientation to Portrait, and turn on **Development Build**. "Forget my consent" and the test settings do nothing without it.
4. To see the European message outside Europe, use Debug Geography and the device ID as described under **Testing**.
5. Register the device under **Unity LevelPlay > Settings > Test devices** in the LevelPlay dashboard, so that you don't click on real ads. It needs the advertising ID: with **Is Test** ticked on `LevelPlayInitialisation`, LevelPlay writes it to the log and opens its test suite.

If a build fails, remove the AdMob adapter and try again. The consent flow only needs Google's plugin, so this shows whether the two versions are the problem.

Worth copying into your game: `RewardAdButton` and `BannerSpace`.

## Rewarded ads

`RewardAds` sits next to `AdsManager` (`LevelPlayRewardAds` is already on the LevelPlayAds prefab) and handles one request at a time:

```csharp
RewardAds.Instance.Request(
    onReward: source => wallet.AddCoins(50),   // at most once, for an ad or a free reward
    onEnded: end => spinner.Hide(),            // the player is back in the game
    placementName: "shop");
```

It returns null if a request is already running. Give the reward to something that outlives the screen, because it can arrive after the screen has closed. For a ready-made button, use `RewardAdButton` from the Ads Showcase (UI Toolkit) or the "Reward button (uGUI)" sample.

## Free reward after n failed attempts

Off by default. To turn it on, add the state to your save data and set a policy once that data has loaded. With GG.Unity.Persistence:

```csharp
public class SharedData
{
    public FreeRewardState freeRewards = new FreeRewardState();
}

RewardAds.Instance.FreeRewards = new FreeRewardPolicy(
    attemptsRequired: 3,
    maxPerDay: 3,
    updateState: change => shared.Update(data => change(data.freeRewards)));
```

Keep it in data shared by all slots. Per slot, every slot has its own daily limit, and deleting a slot resets it.

Days are UTC and use the device clock, so setting the clock forward starts a new day. Pass `utcNow` with your server's time to prevent that.

## Banners

Say where a screen has room for a banner, and take it back when it doesn't any more:

```csharp
var banner = new BannerAdOpportunity(BannerAds.Placement.Bottom);
banner.DeclareOpportunity();
banner.RescindOpportunity();
```

Banners are drawn over your UI. To make room, listen to `BannerAds.VisibilityChanged` and use `BannerAds.GetHeight`, in screen pixels from the edge of the safe area. In UI Toolkit, `BannerSpace` from the Ads Showcase does this for you.

## Interstitials

```csharp
if (!InterstitialAdsController.Instance.TryShowInterstitialAd())
{
    LoadNextLevel();   // nothing to wait for
}
// Otherwise continue on InterstitialAds.AdClosed or InterstitialAds.ShowFailed.
```

## Assemblies

Each ad format has its own assembly and namespace. If your code is in an assembly definition, reference the ones you use.

| Assembly and namespace | Contains |
|---|---|
| `GG.Unity.Advertisement` | `AdsManager`, SDK start, consent, revenue, `IAdFormat` |
| `GG.Unity.Advertisement.Rewards` | `RewardAds`, free rewards |
| `GG.Unity.Advertisement.Banners` | `BannerAds`, `BannerAdOpportunity` |
| `GG.Unity.Advertisement.Interstitials` | `InterstitialAds`, `InterstitialAdsController`, `InterstitialAdOpportunity` |
| `GG.Unity.Advertisement.LevelPlay` | LevelPlay's version of each of them |

To add a format, implement `IAdFormat` on a component and put it on the same GameObject as `AdsManager`, which finds it there.

## Upgrading from 3.1

- `RewardAdFlow` is now part of `RewardAds`: use `RewardAds.Instance` instead of `RewardAdFlow.Instance`, with the same `Request` and `FreeRewards`. Remove the `RewardAdFlow` component from your ads object and set **Max Wait Seconds** on the rewarded ads component. The prefab is already updated.
- `RewardAds.ShowRewardAd()` and the events of `RewardAds` are gone. Use the callbacks of `Request`.
- `AdsManager` no longer has properties for the ad formats. Use `RewardAds.Instance`, `BannerAds.Instance`, `InterstitialAds.Instance` and `InterstitialAdsController.Instance`. All of them must be on the same GameObject as `AdsManager`.
- Add `using` lines and assembly references for the formats you use; see **Assemblies**.

## Upgrading from 3.0

LevelPlay is now always told whether ads may be personalised. If you wrote your own `ConsentFlow`, pass `allowsPersonalised` to `ConsentState`; without it, ads are non-personalised.

## Upgrading from 2.1

Google UMP replaces the package's own consent system.

- On your ads object, replace `ConsentFlow` with `UmpConsentFlow`. The prefab already has it.
- `ConsentProvider`, `ConsentStore`, `AdConsent` and `TrackingAuthorisation` are gone. Consent that was already stored isn't carried over; UMP asks again.
- `ConsentFlow.ChangeConsent()` is now `ShowPrivacyOptions()`, and `AdsManager.SetConsent()` is now `SetPrivacy()`.
- `com.unity.ads.ios-support` is no longer needed.

## Upgrading from 2.0

LevelPlay moved from a sample into the package, with the same file IDs, so references keep working.

## Upgrading from 1.0

- `RewardAdButton` is no longer in the main assembly. Import the "Reward button (uGUI)" sample and use `GG.Unity.Advertisement.Samples.RewardAdButton`. Its events, `ShowRewardAd()` and `SetAdLoadingState(bool)` are unchanged; the attempt and daily-limit settings moved to `FreeRewardPolicy`. Other methods you could override are gone, apart from `OnDisable`.
- Failed attempts and free rewards already counted in PlayerPrefs are not carried over.
- After a failed load, a banner is now only requested again when its retry delay is over.
