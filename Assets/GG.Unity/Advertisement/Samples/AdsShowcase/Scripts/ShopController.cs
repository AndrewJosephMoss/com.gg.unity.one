using UnityEngine.UIElements;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// A second rewarded button, with its own placement. Things to try: tap it and leave before the
    /// ad has loaded, which cancels the wait. Its Back button needs no code; see Shop.uxml.
    /// </summary>
    public sealed class ShopController : ShowcaseController
    {
        public ShopController(ShopDefinition panels)
            : base(panels.Toast) { }

        protected override void Bind()
        {
            BindRewardButton("reward", coins: 200);
            Refresh();
        }

        protected override void OnOpened() => Args.Changed += Refresh;

        protected override void OnClosed() => Args.Changed -= Refresh;

        private void Refresh() => Root.Q<Label>("coins").text = $"You have {Args.Coins} coins.";
    }
}
