using UnityEngine;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    /// <summary>
    /// Shows that something is busy by turning. DefaultPanels.uss gives it its look; add the class
    /// <c>gg-spinner--small</c> for one that fits in a line of text.
    /// </summary>
    [UxmlElement]
    public partial class Spinner : VisualElement
    {
        public const string UssClass = "gg-spinner";
        public const string SmallUssClass = "gg-spinner--small";

        private const float DegreesPerSecond = 360f;

        public Spinner()
        {
            AddToClassList(UssClass);
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform; // cheap to rotate every frame
            Turn(this);
        }

        /// <summary>Keep an element turning while it's on screen.</summary>
        internal static void Turn(VisualElement element) =>
            element
                .schedule.Execute(() =>
                {
                    // Real time, so it keeps turning while the game is paused.
                    float degrees = Time.realtimeSinceStartup * DegreesPerSecond % 360f;
                    element.style.rotate = new Rotate(Angle.Degrees(degrees));
                })
                .Every(16);
    }
}
