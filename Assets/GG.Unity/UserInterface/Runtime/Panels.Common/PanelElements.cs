using System;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels
{
    internal static class PanelElements
    {
        /// <summary>
        /// Find an element the panel can't work without. Throwing makes the service close the panel, instead of
        /// leaving a modal on screen that may be impossible to leave.
        /// </summary>
        public static T Require<T>(this VisualElement root, string name, PanelDefinition definition)
            where T : VisualElement =>
            root.Q<T>(name)
            ?? throw new InvalidOperationException(
                $"'{definition.name}': the UXML has no {typeof(T).Name} named '{name}'."
            );
    }
}
