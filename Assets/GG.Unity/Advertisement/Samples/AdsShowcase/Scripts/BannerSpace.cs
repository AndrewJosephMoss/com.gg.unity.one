using GG.Unity.Advertisement.Banners;
using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.Advertisement.Showcase
{
    /// <summary>
    /// Keeps the room that a banner needs free, for as long as it's visible. Banners are drawn over
    /// the UI, so without this they cover what is there. Put one at the top or bottom of a SafeArea.
    /// </summary>
    [UxmlElement]
    public partial class BannerSpace : VisualElement
    {
        private BannerAds banners;

        public BannerSpace()
        {
            pickingMode = PickingMode.Ignore;
            style.flexShrink = 0f;
            RegisterCallback<AttachToPanelEvent>(_ => Subscribe());
            RegisterCallback<DetachFromPanelEvent>(_ => Unsubscribe());
            RegisterCallback<GeometryChangedEvent>(_ => Apply()); // first layout and rotation
        }

        [UxmlAttribute]
        public BannerAds.Placement Placement { get; set; }

        private void Subscribe()
        {
            Unsubscribe();
            banners = BannerAds.Instance;
            if (banners != null)
            {
                banners.VisibilityChanged += OnVisibilityChanged;
            }
        }

        private void Unsubscribe()
        {
            // Compare the reference, not Unity's "destroyed" null: the C# event still exists.
            if (!ReferenceEquals(banners, null))
            {
                banners.VisibilityChanged -= OnVisibilityChanged;
                banners = null;
            }
        }

        private void OnVisibilityChanged(BannerAds.Placement placement, bool visible)
        {
            if (placement == Placement)
            {
                Apply();
            }
        }

        private void Apply()
        {
            float screenWidth = UnityEngine.Device.Screen.width;
            float panelWidth = panel?.visualTree.layout.width ?? 0f;
            if (screenWidth <= 0f || !(panelWidth > 0f)) // also catches NaN, before the first layout
            {
                return;
            }

            float pixels = banners != null ? banners.GetHeight(Placement) : 0f;
            style.height = pixels * panelWidth / screenWidth;
        }
    }
}
