using System;
using GG.Unity.Advertisement.Rewards;
using GG.Unity.UserInterface.Panels;
using UnityEngine.UIElements;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>What the home screen and the shop have in common.</summary>
    public abstract class ShowcaseController : PanelController<ShowcaseGame>
    {
        private readonly ToastPanelDefinition toast;

        protected ShowcaseController(ToastPanelDefinition toast) => this.toast = toast;

        protected void OnClick(string buttonName, Action action) =>
            Root.Q<Button>(buttonName).clicked += action;

        protected void ShowToast(string message) => Service.ShowToast(toast, message);

        /// <summary>
        /// Pays coins for watching an ad. The coins go to the game, not to the panel, so they arrive
        /// even if the panel has closed by then.
        /// </summary>
        protected void BindRewardButton(string buttonName, int coins)
        {
            var button = Root.Q<RewardAdButton>(buttonName);
            bool gotFreeReward = false;

            button.Rewarded += source =>
            {
                Args.AddCoins(coins);
                gotFreeReward = source == RewardSource.Free;
                ShowToast(
                    gotFreeReward ? $"No ad today, so {coins} coins for free" : $"+{coins} coins"
                );
            };

            button.Ended += end =>
            {
                string message = end switch
                {
                    RewardAdEnd.Offline => "You are offline",
                    RewardAdEnd.Capped => "No more ads for now",
                    RewardAdEnd.Unavailable when !gotFreeReward => "No ad available, try again",
                    _ => null, // closed: the reward, if there is one, has its own message
                };
                gotFreeReward = false;

                if (message != null)
                {
                    ShowToast(message);
                }
            };
        }
    }
}
