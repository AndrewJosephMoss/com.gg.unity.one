using GG.Unity.UserInterface.Panels;
using UnityEngine;

namespace GG.Unity.Advertisement.Showcase
{
    [CreateAssetMenu(menuName = "GG.Unity/Advertisement/Samples/Home")]
    public sealed class AdsHomeDefinition : PanelDefinition<ShowcaseGame>
    {
        [Header("Panels opened from here")]
        [SerializeField]
        private ShopDefinition shop;

        [SerializeField]
        private ToastPanelDefinition toast;

        public ShopDefinition Shop => shop;
        public ToastPanelDefinition Toast => toast;

        protected override PanelController<ShowcaseGame, object> CreatePanelController() =>
            new AdsHomeController(this);
    }
}
