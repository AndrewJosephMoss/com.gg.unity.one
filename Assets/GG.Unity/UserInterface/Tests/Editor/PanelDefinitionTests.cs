using NUnit.Framework;
using UnityEngine;

namespace GG.Unity.UserInterface.Panels.Editor.Tests
{
    /// <summary>
    /// Edit Mode tests. Unity only calls Reset on new objects in Edit Mode, so these can't run in Play Mode.
    /// </summary>
    public class PanelDefinitionTests
    {
        [Test]
        public void NewDefinitions_StartWithAFittingKind()
        {
            Assert.That(KindOfNew<PanelDefinition>(), Is.EqualTo(PanelKind.Screen));
            Assert.That(KindOfNew<ConfirmPanelDefinition>(), Is.EqualTo(PanelKind.Dialog));
            Assert.That(KindOfNew<MessagePanelDefinition>(), Is.EqualTo(PanelKind.Dialog));
        }

        private static PanelKind KindOfNew<T>()
            where T : PanelDefinition
        {
            var definition = ScriptableObject.CreateInstance<T>();
            var kind = definition.Kind;
            Object.DestroyImmediate(definition);
            return kind;
        }
    }
}
