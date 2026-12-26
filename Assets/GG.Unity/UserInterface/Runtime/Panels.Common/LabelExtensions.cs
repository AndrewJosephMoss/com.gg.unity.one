using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    internal static class LabelExtensions
    {
        /// <summary>Set the text, or hide the label if there is none. Does nothing if the UXML has no such label.</summary>
        public static void SetTextOrHide(this Label label, string text)
        {
            if (label == null)
            {
                return;
            }

            bool hasText = !string.IsNullOrEmpty(text);
            label.text = hasText ? text : string.Empty;
            label.style.display = hasText ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }
}
