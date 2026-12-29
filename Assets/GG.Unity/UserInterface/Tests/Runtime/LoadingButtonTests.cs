// Claude written tests
// Tests are listed most important first.

using System;
using System.Collections;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GG.Unity.UserInterface.Panels.Tests
{
    /// <summary>Play Mode tests for LoadingButton, on a real panel.</summary>
    public class LoadingButtonTests : PanelTestBase
    {
        private LoadingButton button;
        private TaskCompletionSource<bool> work;
        private int runs;

        /// <summary>
        /// Tests that pressing again while the work is running doesn't start it twice, and that the
        /// button works again afterwards. Paying or saving twice is what this button is there to prevent.
        /// </summary>
        [UnityTest, Order(1)]
        public IEnumerator PressingAgainWhileLoading_DoesNothing()
        {
            yield return OpenWithButton();

            Press();
            Press();
            Assert.That(button.IsLoading, Is.True);
            Assert.That(runs, Is.EqualTo(1));

            work.SetResult(true);
            yield return Frames();
            Assert.That(button.IsLoading, Is.False);

            Press();
            Assert.That(runs, Is.EqualTo(2));
        }

        /// <summary>
        /// Tests that an error in the work is logged and doesn't leave the button loading for good.
        /// </summary>
        [UnityTest, Order(2)]
        public IEnumerator FailedWork_IsLoggedAndFreesTheButton()
        {
            yield return OpenWithButton();
            LogAssert.Expect(LogType.Exception, "InvalidOperationException: disk full");

            Press();
            work.SetException(new InvalidOperationException("disk full"));
            yield return Frames();

            Assert.That(button.IsLoading, Is.False);
        }

        /// <summary>
        /// Tests that cancelled work, for example because the scene unloaded, ends without an error.
        /// </summary>
        [UnityTest, Order(3)]
        public IEnumerator CancelledWork_FreesTheButtonQuietly()
        {
            yield return OpenWithButton();

            Press();
            work.SetCanceled();
            yield return Frames();

            Assert.That(button.IsLoading, Is.False);
        }

        /// <summary>
        /// Tests that IsLoading also blocks presses when it's set from code, so that plain clicked
        /// handlers don't run either.
        /// </summary>
        [UnityTest, Order(4)]
        public IEnumerator IsLoadingSetFromCode_BlocksClicked()
        {
            yield return OpenWithButton();
            int clicks = 0;
            button.clicked += () => clicks++;

            button.IsLoading = true;
            Press();
            Assert.That(clicks, Is.Zero);
            Assert.That(runs, Is.Zero);

            button.IsLoading = false;
            Press();
            Assert.That(clicks, Is.EqualTo(1));
        }

        /// <summary>
        /// Tests what the player sees: a spinner only while loading, with the text and the enabled state
        /// left alone, so the button keeps its size and its focus.
        /// </summary>
        [UnityTest, Order(5)]
        public IEnumerator Loading_ShowsASpinnerAndKeepsTheRest()
        {
            yield return OpenWithButton();
            Assert.That(button.Q<Spinner>(), Is.Null);

            button.IsLoading = true;
            Assert.That(button.Q<Spinner>(), Is.Not.Null);
            Assert.That(button.ClassListContains(LoadingButton.LoadingUssClass), Is.True);
            Assert.That(button.text, Is.EqualTo("Save"));
            Assert.That(button.enabledSelf, Is.True);

            button.IsLoading = false;
            Assert.That(button.Q<Spinner>(), Is.Null);
            Assert.That(button.ClassListContains(LoadingButton.LoadingUssClass), Is.False);
        }

        /// <summary>
        /// Tests that work which finishes after a UI reload doesn't touch the button Unity has released.
        /// </summary>
        [UnityTest, Order(6)]
        public IEnumerator WorkThatEndsAfterAReload_IsHarmless()
        {
            yield return OpenWithButton();
            Press();

            renderer.visualTreeAsset = ScriptableObject.CreateInstance<VisualTreeAsset>();
            yield return Frames();
            work.SetResult(true);
            yield return Frames();

            Assert.That(button.IsLoading, Is.False);
        }

        private IEnumerator OpenWithButton()
        {
            runs = 0;
            var definition = Configure(ScriptableObject.CreateInstance<PanelDefinition>());
            button = new LoadingButton { text = "Save" };
            button.OnClickAsync(() =>
            {
                runs++;
                work = new TaskCompletionSource<bool>();
                return work.Task;
            });
            service.Open(definition).Root.Add(button);
            yield return Frames();
        }

        /// <summary>Presses the button the way the keyboard or a gamepad does.</summary>
        private void Press()
        {
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }
    }
}
