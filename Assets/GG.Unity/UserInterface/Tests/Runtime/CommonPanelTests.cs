#if UNITY_EDITOR // loads the panels' UXML through the AssetDatabase
using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels.Tests
{
    /// <summary>Play Mode tests for the ready-made panels, using the UXML that ships with them.</summary>
    public class CommonPanelTests : PanelTestBase
    {
        // GUIDs from the .meta files, so the tests don't depend on where the package is installed.
        private const string ConfirmTree = "162270348ad142cab9d46fef9ce510b3";
        private const string MessageTree = "fe6f47b8f9f645fdb5d3c7678ec64ca9";
        private const string PromptTree = "00897c8ad3364813ba4567350280e356";
        private const string ToastTree = "6825b36e7b184c119f4fca9a6c60d4c9";
        private const string LoadingTree = "dd8f39f706e64c72a5b50e8d553e6b61";

        [UnityTest]
        public IEnumerator Confirm_ReturnsTheButtonThatWasPressed()
        {
            var definition = Define<ConfirmPanelDefinition>(ConfirmTree, PanelKind.Dialog);

            var yes = service.OpenAsync(definition, new ConfirmArgs { Title = "Sure?" });
            yield return Frames();
            Assert.That(Text("title"), Is.EqualTo("Sure?"));
            Press("confirm");
            yield return Frames();
            Assert.That(ResultOf(yes), Is.True);

            var no = service.OpenAsync(definition);
            yield return Frames();
            Press("cancel");
            yield return Frames();
            Assert.That(ResultOf(no), Is.False);
        }

        [UnityTest]
        public IEnumerator Message_ShowsItsTextAndHidesAnEmptyTitle()
        {
            var definition = Define<MessagePanelDefinition>(MessageTree, PanelKind.Dialog);

            service.Open(definition, new MessageArgs("Saved"));
            yield return Frames();

            Assert.That(Text("body"), Is.EqualTo("Saved"));
            Assert.That(
                Element<Label>("title").style.display.value,
                Is.EqualTo(DisplayStyle.None)
            );
        }

        [UnityTest]
        public IEnumerator Prompt_ReturnsTheTextOnceItIsValid()
        {
            var definition = Define<PromptPanelDefinition>(PromptTree, PanelKind.Dialog);
            var args = new PromptArgs
            {
                Validate = text => text.Length < 3 ? "Too short" : null,
            };

            var task = service.OpenAsync(definition, args);
            yield return Frames();
            Assert.That(Element<Button>("confirm").enabledSelf, Is.False, "Nothing typed yet.");

            Element<TextField>("input").value = "Al";
            yield return Frames();
            Assert.That(Element<Button>("confirm").enabledSelf, Is.True);
            Press("confirm");
            yield return Frames();
            Assert.That(task.IsCompleted, Is.False);
            Assert.That(Text("error"), Is.EqualTo("Too short"));

            Element<TextField>("input").value = "Alex";
            yield return Frames();
            Press("confirm");
            yield return Frames();
            Assert.That(ResultOf(task), Is.EqualTo("Alex"));
        }

        [UnityTest]
        public IEnumerator Prompt_KeepsTheTypedTextAfterAReload_AndReturnsNullWhenCancelled()
        {
            var definition = Define<PromptPanelDefinition>(PromptTree, PanelKind.Dialog);
            var task = service.OpenAsync(definition, new PromptArgs { Value = "start" });
            yield return Frames();
            Element<TextField>("input").value = "typed";
            yield return Frames();

            renderer.visualTreeAsset = ScriptableObject.CreateInstance<VisualTreeAsset>();
            yield return Frames();
            Assert.That(Element<TextField>("input").value, Is.EqualTo("typed"));

            Press("cancel");
            yield return Frames();
            Assert.That(ResultOf(task), Is.Null);
        }

        [UnityTest]
        public IEnumerator Toasts_CloseByThemselves_OneAfterAnother()
        {
            var definition = Define<ToastPanelDefinition>(ToastTree, PanelKind.Toast);

            service.ShowToast(definition, "first", 1f);
            service.ShowToast(definition, "second", 0.5f);
            yield return Frames();
            Assert.That(service.OpenPanels.Count, Is.EqualTo(1));
            Assert.That(Text("message"), Is.EqualTo("first"));

            yield return Until(
                () => service.Top != null && Text("message") == "second",
                "the second toast"
            );
            yield return Until(() => service.Top == null, "the second toast to close");
        }

        [UnityTest]
        public IEnumerator Loading_StaysUntilTheLastWorkIsDone_AndIgnoresBack()
        {
            var definition = Define<LoadingPanelDefinition>(LoadingTree, PanelKind.Loading);

            var first = service.ShowLoading(definition, "first");
            var second = service.ShowLoading(definition, "second");
            yield return Frames();
            Assert.That(service.OpenPanels.Count, Is.EqualTo(1));
            Assert.That(Text("message"), Is.EqualTo("second"));

            Assert.That(service.CloseTopPanel(), Is.True, "Back is used up, not passed on.");
            Assert.That(service.IsOpen(definition), Is.True);

            second.Dispose();
            Assert.That(Text("message"), Is.EqualTo("first"));

            first.Dispose();
            first.Dispose(); // harmless
            Assert.That(service.IsOpen(definition), Is.False);

            using (service.ShowLoading(definition))
            {
                Assert.That(service.IsOpen(definition), Is.True, "It can be shown again.");
            }
            Assert.That(service.IsOpen(definition), Is.False);
        }

        [UnityTest]
        public IEnumerator Loading_ShowsProgressOnlyWhenItIsReported()
        {
            var definition = Define<LoadingPanelDefinition>(LoadingTree, PanelKind.Loading);

            using var loading = service.ShowLoading(definition);
            yield return Frames();
            var bar = Element<ProgressBar>("progress");
            Assert.That(bar.style.display.value, Is.EqualTo(DisplayStyle.None));

            loading.Report(0.5f);
            Assert.That(bar.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(bar.value, Is.EqualTo(0.5f).Within(0.001f));
        }

        // ---- Helpers ---------------------------------------------------------------------------

        private T Element<T>(string name)
            where T : VisualElement => service.Top.Root.Q<T>(name);

        private string Text(string label) => Element<Label>(label).text;

        /// <summary>Presses a button the way the keyboard or a gamepad does.</summary>
        private void Press(string buttonName)
        {
            var button = Element<Button>(buttonName);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        private static T Define<T>(string treeGuid, PanelKind kind)
            where T : PanelDefinition
        {
            var tree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(
                AssetDatabase.GUIDToAssetPath(treeGuid)
            );
            Assert.That(tree, Is.Not.Null, "The panel's UXML is missing.");

            var definition = Configure(ScriptableObject.CreateInstance<T>());
            Set(definition, "kind", kind);
            Set(definition, "tree", tree);
            return definition;
        }
    }
}
#endif
