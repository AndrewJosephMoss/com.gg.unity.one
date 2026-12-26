using System;
using System.Collections;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GG.Unity.UserInterface.Panels.Tests
{
    /// <summary>Play Mode tests for opening, closing, stacking, focus and reloads.</summary>
    public class PanelManagingServiceTests : PanelTestBase
    {
        private sealed class TestDefinition : PanelDefinition
        {
            public Func<IPanelController> Factory;

            public override IPanelController CreateController() => Factory?.Invoke();
        }

        /// <summary>Adds buttons to an empty panel and records what the service calls.</summary>
        private class TestController : IPanelController
        {
            public int Buttons = 1;
            public Action<Panel> Opened;
            public Action<Panel> Closed;
            public int OpenCount;
            public int CloseCount;

            public void OnOpen(Panel panel)
            {
                OpenCount++;
                AddButtons(panel);
                Opened?.Invoke(panel);
            }

            public void OnClose(Panel panel)
            {
                CloseCount++;
                Closed?.Invoke(panel);
            }

            protected void AddButtons(Panel panel)
            {
                for (int i = 0; i < Buttons; i++)
                {
                    panel.Root.Add(new Button { name = $"button-{i}" });
                }
            }
        }

        private sealed class ReloadableController : TestController, IPanelReloadHandler
        {
            public int ReloadCount;

            public void OnReload(Panel panel)
            {
                ReloadCount++;
                AddButtons(panel);
            }
        }

        private sealed class TypedDefinition : PanelDefinition<string, int>
        {
            public TypedController Controller;

            protected override PanelController<string, int> CreatePanelController() => Controller;
        }

        private sealed class TypedController : PanelController<string, int>
        {
            public bool FailToBind;
            public int BindCount;
            public int OpenedCount;
            public int ClosedCount;

            public string ReceivedArgs => Args;

            public void Answer(int result) => Close(result);

            public void Leave() => Dismiss();

            protected override void Bind()
            {
                BindCount++;
                Root.Add(new Button { name = "button-0" });
                if (FailToBind)
                {
                    throw new InvalidOperationException("broken bind");
                }
            }

            protected override void OnOpened() => OpenedCount++;

            protected override void OnClosed() => ClosedCount++;
        }

        // ---- Typed panels ----------------------------------------------------------------------

        [UnityTest]
        public IEnumerator TypedPanel_GetsItsArgsAndReturnsItsAnswer()
        {
            var definition = DefineTyped();

            Task<int> task = service.OpenAsync(definition, "How many?");
            yield return Frames();
            Assert.That(definition.Controller.ReceivedArgs, Is.EqualTo("How many?"));

            definition.Controller.Answer(3);
            yield return Frames();
            Assert.That(ResultOf(task), Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator TypedPanel_Dismissed_ReturnsNullForANullableType()
        {
            var definition = DefineTyped();

            var task = service.OpenAsync<int?>(definition, "How many?");
            yield return Frames();
            definition.Controller.Leave();
            yield return Frames();

            Assert.That(ResultOf(task), Is.Null);
        }

        [UnityTest]
        public IEnumerator TypedPanel_OpenedWithTheWrongArgs_IsClosedWithAClearError()
        {
            LogAssert.Expect(LogType.Exception, new Regex("takes String, but was opened with Int32"));

            var panel = service.Open(DefineTyped(), 42);
            yield return Frames();

            Assert.That(panel, Is.Null);
            Assert.That(service.Top, Is.Null);
        }

        [UnityTest]
        public IEnumerator TypedPanel_AfterAReload_BindsAgainButOpensAndClosesOnce()
        {
            var controller = new TypedController();
            var panel = service.Open(DefineTyped(controller));
            yield return Frames();

            renderer.visualTreeAsset = ScriptableObject.CreateInstance<VisualTreeAsset>();
            yield return Frames();

            Assert.That(panel.IsOpen, Is.True);
            Assert.That(ButtonOf(panel), Is.Not.Null);
            Assert.That(controller.BindCount, Is.EqualTo(2));
            Assert.That(controller.OpenedCount, Is.EqualTo(1));

            panel.Close();
            Assert.That(controller.ClosedCount, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator TypedPanel_ThatFailsToBind_NeverRunsOnOpenedOrOnClosed()
        {
            var controller = new TypedController { FailToBind = true };

            LogAssert.Expect(LogType.Exception, new Regex("broken bind"));
            service.Open(DefineTyped(controller));
            yield return Frames();

            Assert.That(service.Top, Is.Null);
            Assert.That(controller.OpenedCount, Is.EqualTo(0));
            Assert.That(controller.ClosedCount, Is.EqualTo(0));
        }

        // ---- Panel kinds -----------------------------------------------------------------------

        [Test]
        public void Kind_DecidesBehaviour_WhateverTheCustomSettingsSay()
        {
            foreach (bool custom in new[] { true, false })
            {
                AssertKind(PanelKind.Screen, custom, PanelLayer.Window, true, true);
                AssertKind(PanelKind.Dialog, custom, PanelLayer.Popup, true, true);
                AssertKind(PanelKind.Toast, custom, PanelLayer.Overlay, false, false);
                AssertKind(PanelKind.Hud, custom, PanelLayer.Hud, false, false);
                AssertKind(PanelKind.Loading, custom, PanelLayer.Overlay, true, false);
            }
        }

        private static void AssertKind(
            PanelKind kind,
            bool customSetting,
            PanelLayer layer,
            bool modal,
            bool interactive
        )
        {
            var definition = Define(
                modal: customSetting,
                singleton: customSetting,
                focusOnOpen: customSetting,
                closeOnBack: customSetting
            );
            Set(definition, "kind", kind);

            Assert.That(definition.Layer, Is.EqualTo(layer));
            Assert.That(definition.Singleton, Is.True);
            Assert.That(definition.Modal, Is.EqualTo(modal));
            Assert.That(definition.CloseOnBack, Is.EqualTo(interactive));
            Assert.That(definition.FocusOnOpen, Is.EqualTo(interactive));
        }

        [UnityTest]
        public IEnumerator Toast_LeavesFocusAndBackToTheDialogBeneath()
        {
            var dialog = service.Open(DefineKind(PanelKind.Dialog));
            yield return Frames();
            var toast = service.Open(DefineKind(PanelKind.Toast));
            yield return Frames();

            Assert.That(service.Top, Is.EqualTo(toast));
            Assert.That(Focused(dialog), Is.EqualTo(ButtonOf(dialog)));

            Assert.That(service.CloseTopPanel(), Is.True);
            Assert.That(dialog.IsOpen, Is.False);
            Assert.That(toast.IsOpen, Is.True);
        }

        // ---- PanelManager ----------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Manager_InspectorMethods_OpenAndClosePanels()
        {
            var first = Define();
            var second = Define();
            manager.OpenPanel(first);
            manager.OpenPanel(second);
            yield return Frames();
            Assert.That(service.OpenPanels.Count, Is.EqualTo(2));

            manager.CloseTopPanel();
            Assert.That(service.IsOpen(second), Is.False);
            Assert.That(service.IsOpen(first), Is.True);

            manager.CloseAllPanels();
            Assert.That(service.Top, Is.Null);
        }

        // ---- Singletons ------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator OpenAsync_OnOpenSingleton_WaitsAndGetsItsOwnAnswer()
        {
            var dialog = Define(singleton: true);

            var quit = service.OpenAsync<bool>(dialog, "Quit?");
            var delete = service.OpenAsync<bool>(dialog, "Delete save?");
            yield return Frames();

            Assert.That(service.OpenPanels.Count, Is.EqualTo(1));
            Assert.That(service.Top.Args, Is.EqualTo("Quit?"));

            service.Top.Close(true);
            yield return Frames();

            Assert.That(ResultOf(quit), Is.True);
            Assert.That(delete.IsCompleted, Is.False);
            Assert.That(service.Top.Args, Is.EqualTo("Delete save?"));

            service.Top.Close(false);
            yield return Frames();

            Assert.That(ResultOf(delete), Is.False);
        }

        [UnityTest]
        public IEnumerator OpenAsync_CancellingAWaitingCall_LeavesTheOpenPanelAlone()
        {
            var dialog = Define(singleton: true);
            using var cts = new CancellationTokenSource();

            var first = service.OpenAsync<bool>(dialog, "first");
            var second = service.OpenAsync<bool>(dialog, "second", cts.Token);
            yield return Frames();

            cts.Cancel();
            yield return Frames();

            Assert.That(second.IsCanceled, Is.True);
            Assert.That(first.IsCompleted, Is.False);

            service.Top.Close(true);
            yield return Frames();

            Assert.That(ResultOf(first), Is.True);
            Assert.That(service.Top, Is.Null);
        }

        [UnityTest]
        public IEnumerator OpenAsync_Cancelled_ClosesThePanelAndThrows()
        {
            using var cts = new CancellationTokenSource();
            var task = service.OpenAsync<bool>(Define(), null, cts.Token);
            yield return Frames();

            cts.Cancel();
            yield return Frames();

            Assert.That(task.IsCanceled, Is.True);
            Assert.That(service.Top, Is.Null);
        }

        [UnityTest]
        public IEnumerator OpenAsync_AnsweredBeforeCancellation_KeepsTheAnswer()
        {
            using var cts = new CancellationTokenSource();
            var task = service.OpenAsync<bool>(Define(), null, cts.Token);
            yield return Frames();

            service.Top.Close(true);
            cts.Cancel();
            yield return Frames();

            Assert.That(task.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(ResultOf(task), Is.True);
        }

        [UnityTest]
        public IEnumerator CloseAll_DropsWaitingCalls()
        {
            var dialog = Define(singleton: true);
            var first = service.OpenAsync<bool>(dialog, "first");
            var second = service.OpenAsync<bool>(dialog, "second");
            yield return Frames();

            service.CloseAll();
            yield return Frames();

            Assert.That(service.Top, Is.Null);
            Assert.That(ResultOf(first), Is.False);
            Assert.That(ResultOf(second), Is.False);
        }

        // ---- Layout and transitions ------------------------------------------------------------

        [UnityTest]
        public IEnumerator ModalHost_FillsTheScreen_WithoutAStylesheet()
        {
            var hud = service.Open(Define(PanelLayer.Hud, modal: false, focusOnOpen: false));
            var modal = service.Open(Define());
            yield return Frames();

            var screen = modal.Root.panel.visualTree.layout;
            Assert.That(screen.height, Is.GreaterThan(0f));
            Assert.That(modal.Root.layout.height, Is.EqualTo(screen.height).Within(1f));
            Assert.That(modal.Root.layout.width, Is.EqualTo(screen.width).Within(1f));
            Assert.That(hud.Root.layout.height, Is.EqualTo(screen.height).Within(1f));
        }

        [UnityTest]
        public IEnumerator VisibleClass_IsAddedOnlyAfterTheFirstLayout()
        {
            // Styles are resolved by the first layout. If the class is already there, USS transitions
            // have no starting point and are skipped.
            bool? visibleAtFirstLayout = null;
            var controller = new TestController
            {
                Opened = p =>
                    p.Root.RegisterCallback<GeometryChangedEvent>(_ =>
                        visibleAtFirstLayout ??= p.Root.ClassListContains(Panel.VisibleClass)
                    ),
            };

            var panel = service.Open(Define(controller: controller));
            yield return Frames();

            Assert.That(visibleAtFirstLayout, Is.False);
            Assert.That(panel.State, Is.EqualTo(PanelState.Open));
            Assert.That(panel.Root.ClassListContains(Panel.VisibleClass), Is.True);
        }

        // ---- Focus -----------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator ModalWithNothingToFocus_TakesFocusAwayAndGivesItBack()
        {
            var menu = service.Open(Define(modal: false));
            yield return Frames();
            Assert.That(Focused(menu), Is.EqualTo(ButtonOf(menu)));

            var loading = service.Open(
                Define(PanelLayer.Overlay, controller: new TestController { Buttons = 0 })
            );
            yield return Frames();
            Assert.That(Focused(menu), Is.Null, "The button under the modal must lose focus.");

            loading.Close();
            yield return Frames();
            Assert.That(Focused(menu), Is.EqualTo(ButtonOf(menu)));
        }

        [UnityTest]
        public IEnumerator FocusMovedBeneathAModal_IsSentBackToTheModal()
        {
            var menu = service.Open(Define(modal: false));
            var modal = service.Open(Define(PanelLayer.Popup, focusOnOpen: false));
            yield return Frames();

            ButtonOf(menu).Focus();
            yield return Frames();

            Assert.That(Focused(modal), Is.EqualTo(ButtonOf(modal)));
        }

        [UnityTest]
        public IEnumerator ClosingAToast_DoesNotMoveFocus()
        {
            var menu = service.Open(Define(modal: false));
            yield return Frames();
            ButtonOf(menu).Blur(); // e.g. the player clicked an empty area

            var toast = service.Open(
                Define(PanelLayer.Overlay, modal: false, focusOnOpen: false)
            );
            yield return Frames();
            toast.Close();
            yield return Frames();

            Assert.That(Focused(menu), Is.Null);
        }

        [UnityTest]
        public IEnumerator ClosingPanel_IgnoresClicksWithoutLookingDisabled()
        {
            int clicks = 0;
            var panel = service.Open(Define(closeDuration: 5f));
            yield return Frames();
            var button = ButtonOf(panel);
            button.RegisterCallback<ClickEvent>(_ => clicks++);

            Click(button);
            Assert.That(clicks, Is.EqualTo(1));

            panel.Close();
            Click(button);

            Assert.That(panel.State, Is.EqualTo(PanelState.Closing));
            Assert.That(clicks, Is.EqualTo(1));
            Assert.That(button.enabledInHierarchy, Is.True);
        }

        // ---- Failures and disposal -------------------------------------------------------------

        [UnityTest]
        public IEnumerator ControllerThatThrowsOnOpen_IsClosedAndDoesNotBlock()
        {
            int opened = 0;
            int closed = 0;
            service.PanelOpened += _ => opened++;
            service.PanelClosed += _ => closed++;
            var broken = Define(
                controller: new TestController
                {
                    Opened = _ => throw new InvalidOperationException("broken panel"),
                }
            );

            LogAssert.Expect(LogType.Exception, new Regex("broken panel"));
            var task = service.OpenAsync<bool>(broken);
            yield return Frames();

            Assert.That(task.Status, Is.EqualTo(TaskStatus.RanToCompletion));
            Assert.That(ResultOf(task), Is.False);
            Assert.That(service.Top, Is.Null);
            Assert.That(opened, Is.EqualTo(0));
            Assert.That(closed, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator ConfirmPanel_WithoutAConfirmButton_IsClosed()
        {
            var confirm = Configure(ScriptableObject.CreateInstance<ConfirmPanelDefinition>());

            LogAssert.Expect(LogType.Exception, new Regex("no Button named 'confirm'"));
            var task = service.OpenAsync(confirm);
            yield return Frames();

            Assert.That(ResultOf(task), Is.False);
            Assert.That(service.Top, Is.Null);
        }

        [UnityTest]
        public IEnumerator Destroy_CancelsEveryPendingCall()
        {
            var next = Define();
            var dialog = Define(
                singleton: true,
                controller: new TestController { Closed = p => p.Service.Open(next) }
            );
            var open = service.OpenAsync<bool>(dialog, "open");
            var waiting = service.OpenAsync<bool>(dialog, "waiting");
            Task<bool> openedWhileClosing = null;
            service.PanelClosed += _ => openedWhileClosing = service.OpenAsync<bool>(next);
            yield return Frames();

            Object.Destroy(host);
            yield return Frames();

            Assert.That(open.IsCanceled, Is.True);
            Assert.That(waiting.IsCanceled, Is.True);
            Assert.That(openedWhileClosing.IsCanceled, Is.True);
        }

        // ---- UI reload -------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Reload_RestoresPanelsThatSupportIt()
        {
            var controller = new ReloadableController();
            var panel = service.Open(Define(controller: controller));
            var task = panel.Completion;
            yield return Frames();
            var oldRoot = panel.Root;

            renderer.visualTreeAsset = ScriptableObject.CreateInstance<VisualTreeAsset>();
            yield return Frames();

            Assert.That(service.IsAttached, Is.True);
            Assert.That(service.Top, Is.EqualTo(panel));
            Assert.That(panel.Root, Is.Not.EqualTo(oldRoot));
            Assert.That(panel.Root.panel, Is.Not.Null);
            Assert.That(panel.Root.ClassListContains(Panel.VisibleClass), Is.True);
            Assert.That(controller.OpenCount, Is.EqualTo(1));
            Assert.That(controller.ReloadCount, Is.EqualTo(1));
            Assert.That(Focused(panel), Is.EqualTo(ButtonOf(panel)));

            panel.Close("done");
            yield return Frames();
            Assert.That(ResultOf(task), Is.EqualTo("done"));
        }

        [UnityTest]
        public IEnumerator Reload_ClosesPanelsThatDoNotSupportIt_AndTheServiceStillWorks()
        {
            var controller = new TestController();
            var definition = Define(controller: controller);
            var task = service.OpenAsync<bool>(definition);
            yield return Frames();

            renderer.visualTreeAsset = ScriptableObject.CreateInstance<VisualTreeAsset>();
            yield return Frames();

            Assert.That(task.IsCanceled, Is.True);
            Assert.That(controller.CloseCount, Is.EqualTo(1));

            var reopened = service.Open(definition);
            yield return Frames();
            Assert.That(reopened.State, Is.EqualTo(PanelState.Open));
            Assert.That(reopened.Root.panel, Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator DisableAndEnable_KeepsPanelsOpen()
        {
            var controller = new TestController();
            var panel = service.Open(Define(controller: controller));
            yield return Frames();
            var root = panel.Root;

            host.SetActive(false);
            yield return Frames();
            host.SetActive(true);
            yield return Frames();

            Assert.That(service.IsAttached, Is.True);
            Assert.That(panel.IsOpen, Is.True);
            Assert.That(panel.Root, Is.EqualTo(root));
            Assert.That(controller.CloseCount, Is.EqualTo(0));
        }

        // ---- Stack -----------------------------------------------------------------------------

        [UnityTest]
        public IEnumerator Back_ClosesTheTopPanel_AndIsBlockedByModals()
        {
            var window = service.Open(Define(modal: false));
            var popup = service.Open(Define(PanelLayer.Popup, closeOnBack: false));
            yield return Frames();

            Assert.That(service.CloseTopPanel(), Is.True);
            Assert.That(popup.IsOpen, Is.True);
            Assert.That(window.IsOpen, Is.True);

            popup.Close();
            Assert.That(service.CloseTopPanel(), Is.True);
            Assert.That(window.IsOpen, Is.False);
            Assert.That(service.CloseTopPanel(), Is.False);
        }

        [UnityTest]
        public IEnumerator Panels_AreStackedByLayerThenOpenOrder()
        {
            var popup = service.Open(Define(PanelLayer.Popup));
            var first = service.Open(Define(PanelLayer.Window));
            var second = service.Open(Define(PanelLayer.Window));
            yield return Frames();

            Assert.That(service.OpenPanels.ToArray(), Is.EqualTo(new[] { first, second, popup }));
        }

        // ---- Helpers ---------------------------------------------------------------------------

        private static Button ButtonOf(Panel panel) => panel.Root.Q<Button>("button-0");

        private static VisualElement Focused(Panel panel) =>
            panel.Root.panel.focusController.focusedElement as VisualElement;

        private static void Click(VisualElement element)
        {
            using var evt = ClickEvent.GetPooled();
            evt.target = element;
            element.SendEvent(evt);
        }

        private static TestDefinition Define(
            PanelLayer layer = PanelLayer.Window,
            bool modal = true,
            bool singleton = false,
            bool focusOnOpen = true,
            bool closeOnBack = true,
            float closeDuration = 0f,
            TestController controller = null
        )
        {
            var definition = ScriptableObject.CreateInstance<TestDefinition>();
            definition.Factory = () => controller ?? new TestController();
            return Configure(
                definition,
                layer,
                modal,
                singleton,
                focusOnOpen,
                closeOnBack,
                closeDuration
            );
        }

        private static TestDefinition DefineKind(PanelKind kind)
        {
            var definition = Define();
            Set(definition, "kind", kind);
            return definition;
        }

        private static TypedDefinition DefineTyped(TypedController controller = null)
        {
            var definition = Configure(ScriptableObject.CreateInstance<TypedDefinition>());
            definition.Controller = controller ?? new TypedController();
            return definition;
        }

    }
}
