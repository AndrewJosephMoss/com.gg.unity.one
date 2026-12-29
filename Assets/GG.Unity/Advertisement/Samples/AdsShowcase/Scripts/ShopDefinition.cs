using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.Advertisement.Showcase
{
    [CreateAssetMenu(menuName = "GG.Unity/Advertisement/Samples/Shop")]
    public sealed class ShopDefinition : PanelDefinition<ShowcaseGame>
    {
        [SerializeField]
        private ToastPanelDefinition toast;

        public ToastPanelDefinition Toast => toast;

        protected override PanelController<ShowcaseGame, object> CreatePanelController() =>
            new ShopController(this);
    }
}
