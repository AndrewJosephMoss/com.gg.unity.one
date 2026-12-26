using System;
using System.Collections;
using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GG.Unity.UserInterface.Panels.Tests
{
    /// <summary>Sets up a real PanelManager and PanelRenderer for each test.</summary>
    public abstract class PanelTestBase
    {
        protected GameObject host;
        protected PanelRenderer renderer;
        protected PanelSettings settings;
        protected ThemeStyleSheet theme;
        protected PanelManager manager;
        protected IPanelService service;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            // An empty theme avoids Unity's "No Theme Style Sheet" warning in every test.
            theme = ScriptableObject.CreateInstance<ThemeStyleSheet>();
            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = theme;

            host = new GameObject("PanelManager");
            host.SetActive(false);
            renderer = host.AddComponent<PanelRenderer>();
            renderer.panelSettings = settings;
            renderer.visualTreeAsset = ScriptableObject.CreateInstance<VisualTreeAsset>();
            // Unity's default theme makes the renderer's root fill the screen. The empty one doesn't.
            renderer.RegisterUIReloadCallback((_, root, _) => root.style.flexGrow = 1f);
            manager = host.AddComponent<PanelManager>();
            host.SetActive(true);
            service = manager.Service;

            yield return Frames();
            Assert.That(service.IsAttached, Is.True);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (host != null)
            {
                Object.Destroy(host);
            }
            yield return null;
            Object.Destroy(settings);
            Object.Destroy(theme);
        }

        protected static IEnumerator Frames(int count = 4)
        {
            for (int i = 0; i < count; i++)
            {
                yield return null;
            }
        }

        /// <summary>Fails instead of freezing the Editor when the task hasn't finished.</summary>
        protected static T ResultOf<T>(Task<T> task)
        {
            Assert.That(task.IsCompleted, Is.True, "The task should have completed.");
            return task.Result;
        }

        /// <summary>Waits in real time, for things that take a while. Fails if it takes too long.</summary>
        protected static IEnumerator Until(Func<bool> condition, string what, float seconds = 5f)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                Assert.That(Time.realtimeSinceStartup < end, Is.True, $"Timed out waiting: {what}.");
                yield return null;
            }
        }

        protected static T Configure<T>(
            T definition,
            PanelLayer layer = PanelLayer.Window,
            bool modal = true,
            bool singleton = false,
            bool focusOnOpen = true,
            bool closeOnBack = true,
            float closeDuration = 0f
        )
            where T : PanelDefinition
        {
            Set(definition, "tree", ScriptableObject.CreateInstance<VisualTreeAsset>());
            Set(definition, "kind", PanelKind.Custom);
            Set(definition, "layer", layer);
            Set(definition, "modal", modal);
            Set(definition, "singleton", singleton);
            Set(definition, "focusOnOpen", focusOnOpen);
            Set(definition, "closeOnBack", closeOnBack);
            Set(definition, "closeDuration", closeDuration);
            return definition;
        }

        protected static void Set(PanelDefinition definition, string field, object value) =>
            typeof(PanelDefinition)
                .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(definition, value);
    }
}
