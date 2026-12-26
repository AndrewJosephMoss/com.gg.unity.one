using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.UserInterface.Samples
{
    [CreateAssetMenu(menuName = "GG.Unity/UserInterface/Samples/Hud")]
    public sealed class HudDefinition : PanelDefinition<ShowcaseState>
    {
        protected override PanelKind DefaultKind => PanelKind.Hud;

        protected override PanelController<ShowcaseState, object> CreatePanelController() =>
            new HudController();
    }
}
