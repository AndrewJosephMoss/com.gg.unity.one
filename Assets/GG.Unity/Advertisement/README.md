# GG Unity Advertisement

Needs GG.Unity.Timers 1.1.0 or later.

## LevelPlay

LevelPlay support is part of the package. It switches on when `com.unity.services.levelplay` 9.5.0 or later is installed, and then also needs GG.Unity.Serialization.

1. Create an ID asset (**Create > GG.Unity > Advertisement > LevelPlay > LevelPlayIdsProvider**) and fill in the IDs from your LevelPlay dashboard.
2. Add `Runtime/LevelPlay/LevelPlayAds.prefab` to your first scene and assign the ID asset to its four LevelPlay components.
3. Assign a `ConsentProvider` to its ConsentFlow. Without one, nobody is asked and all ads are non-personalised.

Set the build target to Android or iOS, also in the Editor. On other targets the IDs are empty and ads stay off.

## Sample: Ads Showcase (UI Toolkit + LevelPlay)

A portrait scene that covers the whole package: consent, rewarded ads with free rewards, interstitials, banners and revenue. It needs Unity 6000.5, LevelPlay, and the GG.Unity.UserInterface (3.2.0 or later), GG.Unity.Persistence and GG.Unity.Serialization packages.

Open `AdsShowcase.unity`, set the build target to Android or iOS and the Game view to a portrait resolution, and press Play. In the Editor, LevelPlay shows mock ads and accepts any ID. For a device, fill in `Settings/ShowcaseLevelPlayIds.asset`, and create the placements `Home` and `Shop` in your dashboard, or clear the placement names in the UXML.

Worth copying into your game: `RewardAdButton`, `BannerSpace` and `PanelConsentProvider`. The consent popup is only an example: in the EEA, the UK and Switzerland, Google requires a consent platform it has certified for personalised ads.

## Rewarded ads

`RewardAdFlow` sits next to `AdsManager` (it's already on the LevelPlayAds prefab) and handles one request at a time:

```csharp
RewardAdFlow.Instance.Request(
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

RewardAdFlow.Instance.FreeRewards = new FreeRewardPolicy(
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
if (!AdsManager.Instance.InterstitialAdsController.TryShowInterstitialAd())
{
    LoadNextLevel();   // nothing to wait for
}
// Otherwise continue on InterstitialAds.AdClosed or InterstitialAds.ShowFailed.
```

## Upgrading from 2.0

LevelPlay moved from a sample into the package, with the same file IDs, so references keep working.

## Upgrading from 1.0

- `RewardAdButton` is no longer in the main assembly. Import the "Reward button (uGUI)" sample and use `GG.Unity.Advertisement.Samples.RewardAdButton`. Its events, `ShowRewardAd()` and `SetAdLoadingState(bool)` are unchanged; the attempt and daily-limit settings moved to `FreeRewardPolicy`. Other methods you could override are gone, apart from `OnDisable`.
- If you don't use the LevelPlayAds prefab, add `RewardAdFlow` to your AdsManager object.
- Failed attempts and free rewards already counted in PlayerPrefs are not carried over.
- After a failed load, a banner is now only requested again when its retry delay is over.
