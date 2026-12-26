using System.Linq;
using UnityEditor;

namespace GG.Unity.UserInterface.Panels.Editor
{
    /// <summary>Shows the individual behaviour settings only for Custom definitions, and a summary for the rest.</summary>
    [CustomEditor(typeof(PanelDefinition), true)]
    [CanEditMultipleObjects]
    public class PanelDefinitionEditor : UnityEditor.Editor
    {
        private static readonly string[] AlwaysDrawnFirst = { "m_Script", "tree", "kind" };

        private static readonly string[] CustomFields =
        {
            "layer",
            "singleton",
            "modal",
            "closeOnBack",
            "focusOnOpen",
        };

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("tree"));

            var kind = serializedObject.FindProperty("kind");
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(kind);
            if (EditorGUI.EndChangeCheck())
            {
                ApplyKind((PanelKind)kind.intValue);
            }

            if (!kind.hasMultipleDifferentValues)
            {
                if (kind.intValue == (int)PanelKind.Custom)
                {
                    foreach (string field in CustomFields)
                    {
                        EditorGUILayout.PropertyField(serializedObject.FindProperty(field));
                    }
                }
                else
                {
                    EditorGUILayout.HelpBox(Describe((PanelDefinition)target), MessageType.None);
                }
            }

            DrawPropertiesExcluding(
                serializedObject,
                AlwaysDrawnFirst.Concat(CustomFields).ToArray()
            );
            serializedObject.ApplyModifiedProperties();
        }

        /// <summary>When switching to Custom, start from what the panel did before, not from old hidden values.</summary>
        private void ApplyKind(PanelKind newKind)
        {
            if (newKind == PanelKind.Custom)
            {
                foreach (var definition in targets.Cast<PanelDefinition>())
                {
                    if (definition.Kind == PanelKind.Custom)
                    {
                        continue;
                    }

                    // The definition still has its old kind here, so its properties give the old behaviour.
                    using var changes = new SerializedObject(definition);
                    changes.FindProperty("layer").intValue = (int)definition.Layer;
                    changes.FindProperty("singleton").boolValue = definition.Singleton;
                    changes.FindProperty("modal").boolValue = definition.Modal;
                    changes.FindProperty("closeOnBack").boolValue = definition.CloseOnBack;
                    changes.FindProperty("focusOnOpen").boolValue = definition.FocusOnOpen;
                    changes.ApplyModifiedProperties();
                }
            }

            serializedObject.ApplyModifiedProperties(); // writes the changed kind only
            serializedObject.Update();
        }

        private static string Describe(PanelDefinition definition) =>
            string.Join(
                "\n",
                $"{definition.Layer} layer",
                definition.Modal ? "Blocks input to everything beneath" : "Doesn't block input",
                definition.Singleton ? "One open at a time" : "Several can be open at once",
                definition.CloseOnBack ? "Closes on Back" : "Ignores Back",
                definition.FocusOnOpen ? "Takes focus when it opens" : "Never takes focus"
            );
    }
}
