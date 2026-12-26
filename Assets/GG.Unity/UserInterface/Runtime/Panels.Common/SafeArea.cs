using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Keeps its content clear of notches, rounded corners and the home indicator. It pads only the edges that
    /// reach into the unsafe part of the screen, so it works for a full screen, a bar at the top or a sheet at
    /// the bottom. Put backgrounds that should reach the screen's edge outside it.
    /// </summary>
    [UxmlElement]
    public partial class SafeArea : VisualElement
    {
        public SafeArea()
        {
            pickingMode = PickingMode.Ignore; // only its content takes input
            style.flexGrow = 1f;
            RegisterCallback<GeometryChangedEvent>(_ => Apply()); // first layout, rotation and resizing
        }

        private void Apply()
        {
            // Device.Screen is the same as Screen on a phone, and also works in the Editor's Device Simulator.
            float screenWidth = UnityEngine.Device.Screen.width;
            float screenHeight = UnityEngine.Device.Screen.height;
            float panelWidth = panel?.visualTree.layout.width ?? 0f;
            if (screenWidth <= 0f || !(panelWidth > 0f)) // also catches NaN, before the first layout
            {
                return;
            }

            Rect safe = UnityEngine.Device.Screen.safeArea; // pixels, from the bottom left
            float unitsPerPixel = panelWidth / screenWidth;
            float left = safe.xMin * unitsPerPixel;
            float right = (screenWidth - safe.xMax) * unitsPerPixel;
            float top = (screenHeight - safe.yMax) * unitsPerPixel;
            float bottom = safe.yMin * unitsPerPixel;

            Rect own = worldBound; // panel units, from the top left
            float panelHeight = screenHeight * unitsPerPixel;
            style.paddingLeft = Mathf.Clamp(left - own.xMin, 0f, left);
            style.paddingRight = Mathf.Clamp(own.xMax - (panelWidth - right), 0f, right);
            style.paddingTop = Mathf.Clamp(top - own.yMin, 0f, top);
            style.paddingBottom = Mathf.Clamp(own.yMax - (panelHeight - bottom), 0f, bottom);
        }
    }
}
