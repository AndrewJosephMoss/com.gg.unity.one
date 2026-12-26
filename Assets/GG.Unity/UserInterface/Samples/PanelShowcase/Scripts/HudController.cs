using GG.Unity.UserInterface.Panels;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Samples
{
    /// <summary>
    /// Shows live game data. OnOpened and OnClosed run once each, so they are the place to subscribe to things
    /// outside the UI. Bind can run again after a UI reload, which would subscribe twice.
    /// </summary>
    public sealed class HudController : PanelController<ShowcaseState>
    {
        protected override void Bind() => Refresh();

        protected override void OnOpened()
        {
            Args.Changed += Refresh;
            Service.PanelOpened += OnPanelsChanged;
            Service.PanelClosed += OnPanelsChanged;
        }

        protected override void OnClosed()
        {
            Args.Changed -= Refresh;
            Service.PanelOpened -= OnPanelsChanged;
            Service.PanelClosed -= OnPanelsChanged;
        }

        private void OnPanelsChanged(Panel panel) => Refresh();

        private void Refresh()
        {
            Root.Q<Label>("player").text = $"{Args.PlayerName} ({Args.Difficulty})";
            Root.Q<Label>("coins").text = $"{Args.Coins} coins";
            Root.Q<Label>("panels").text = $"Open panels: {Service.OpenPanels.Count}";
        }
    }
}
