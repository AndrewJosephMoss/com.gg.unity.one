using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.Advertisement.Showcase
{
    [CreateAssetMenu(menuName = "GG.Unity/Advertisement/Samples/Hud")]
    public sealed class AdsHudDefinition : PanelDefinition<ShowcaseGame>
    {
        protected override PanelKind DefaultKind => PanelKind.Hud;

        protected override PanelController<ShowcaseGame, object> CreatePanelController() =>
            new AdsHudController();
    }
}
