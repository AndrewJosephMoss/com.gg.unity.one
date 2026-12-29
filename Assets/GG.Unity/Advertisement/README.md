# GG Unity Advertisement

Needs GG.Unity.Timers 1.1.0 or later. The LevelPlay sample also needs GG.Unity.Serialization and LevelPlay 9.5.0 or later.

## Rewarded ads

`RewardAdFlow` sits next to `AdsManager` (it's already on the LevelPlayAds prefab) and handles one request at a time:

```csharp
RewardAdFlow.Instance.Request(
    onReward: source => wallet.AddCoins(50),   // at most once, for an ad or a free reward
    onEnded: end => spinner.Hide(),            // the player is back in the game
    placementName: "shop");
```

It returns null if a request is already running. Give the reward to something that outlives the screen, because it can arrive after the screen has closed. For a ready-made button, import the "Reward button" sample.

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

## Interstitials

```csharp
if (!AdsManager.Instance.InterstitialAdsController.TryShowInterstitialAd())
{
    LoadNextLevel();   // nothing to wait for
}
// Otherwise continue on InterstitialAds.AdClosed or InterstitialAds.ShowFailed.
```

## Upgrading from 1.0

- `RewardAdButton` is no longer in the main assembly. Import the "Reward button" sample and use `GG.Unity.Advertisement.Samples.RewardAdButton`. Its events, `ShowRewardAd()` and `SetAdLoadingState(bool)` are unchanged; the attempt and daily-limit settings moved to `FreeRewardPolicy`. Other methods you could override are gone, apart from `OnDisable`.
- If you don't use the LevelPlayAds prefab, add `RewardAdFlow` to your AdsManager object.
- Failed attempts and free rewards already counted in PlayerPrefs are not carried over.
- After a failed load, a banner is now only requested again when its retry delay is over.
