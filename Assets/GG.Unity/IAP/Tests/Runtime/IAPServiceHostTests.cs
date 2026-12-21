// ***Claude created tests***
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.IAP.Tests
{
    /// <summary>
    /// Play Mode tests for <see cref="IAPServiceHost"/>. Play Mode is required because Awake calls DontDestroyOnLoad.
    /// Tests are ordered most important first. The Test Runner window lists them alphabetically.
    /// </summary>
    public sealed class IAPServiceHostTests
    {
        private const string MissingReferencesPattern = "IAPServiceHost needs";

        private readonly List<Object> createdObjects = new List<Object>();

        private sealed class HostRig
        {
            public GameObject GameObject;
            public IAPServiceHost Host;
            public FakeServiceFactoryBehaviour Factory;
            public FakeGrantHandlerBehaviour GrantHandler;
            public IAPCatalogConfig Catalog;
            public IAPSettings Settings;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object obj in createdObjects)
            {
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }

            createdObjects.Clear();

            // Stops a failed test from leaking the static instance into the next test.
            typeof(IAPServiceHost).GetProperty(nameof(IAPServiceHost.Instance)).SetValue(null, null);
        }

        // Why: the main contract. The game gets a service built from the inspector references, and it starts connecting.
        [Test]
        public void Awake_WithAllReferences_CreatesAndInitialisesService()
        {
            HostRig rig = CreateHost();

            Assert.That(rig.Factory.CreateCount, Is.EqualTo(1));
            Assert.That(rig.Factory.LastCatalog, Is.SameAs(rig.Catalog));
            Assert.That(rig.Factory.LastGrantHandler, Is.SameAs(rig.GrantHandler));
            Assert.That(rig.Factory.LastSettings, Is.SameAs(rig.Settings));
            Assert.That(rig.Host.Service, Is.SameAs(rig.Factory.LastService));
            Assert.That(rig.Factory.LastService.InitialiseCount, Is.EqualTo(1));
        }

        // Why: destroying the host must release the store connection and clear the static instance,
        // so a later host (for example after a domain reload or a restart flow) can take over.
        [Test]
        public void Destroy_DisposesServiceAndClearsInstance()
        {
            HostRig rig = CreateHost();
            FakeIAPService service = rig.Factory.LastService;

            Object.DestroyImmediate(rig.GameObject);

            Assert.That(service.DisposeCount, Is.EqualTo(1));
            Assert.That(IAPServiceHost.Instance, Is.Null);
        }

        // Why: game code finds the service through Instance, and it must survive scene loads.
        [Test]
        public void Awake_RegistersInstanceAndPersistsAcrossScenes()
        {
            HostRig rig = CreateHost();

            Assert.That(IAPServiceHost.Instance, Is.SameAs(rig.Host));
            Assert.That(rig.GameObject.scene.name, Is.EqualTo("DontDestroyOnLoad"));
        }

        // Why: reloading the bootstrap scene creates a second host. It must remove itself without creating a
        // second store connection or disposing the first one.
        [UnityTest]
        public IEnumerator SecondHost_DestroysItselfAndKeepsFirstService()
        {
            HostRig first = CreateHost();
            HostRig second = CreateHost();

            yield return null; // Destroy() takes effect at the end of the frame.

            Assert.IsTrue(second.GameObject == null, "The duplicate host should destroy its GameObject.");
            Assert.That(second.Factory.CreateCount, Is.Zero);
            Assert.That(IAPServiceHost.Instance, Is.SameAs(first.Host));
            Assert.That(first.Factory.LastService.DisposeCount, Is.Zero);
        }

        // Why: purchases can complete while the app is in the background (Ask to Buy approvals, pending
        // payments), so returning to the app must refresh them. Pausing must not.
        [Test]
        public void ApplicationResume_RefreshesPurchases_PauseDoesNot()
        {
            HostRig rig = CreateHost();

            rig.GameObject.SendMessage("OnApplicationPause", true);
            Assert.That(rig.Factory.LastService.RefreshPurchasesCount, Is.Zero);

            rig.GameObject.SendMessage("OnApplicationPause", false);
            Assert.That(rig.Factory.LastService.RefreshPurchasesCount, Is.EqualTo(1));
        }

        // Why: a missing catalog must give one clear error, not a NullReferenceException somewhere in the factory.
        [Test]
        public void Awake_WithoutCatalog_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex(MissingReferencesPattern));

            HostRig rig = CreateHost(withCatalog: false);

            AssertDisabledWithoutService(rig);
        }

        // Why: the same as above, for the grant handler. Without one, paid orders can never be granted.
        // The check must look at the referenced object, not the InterfaceRef wrapper, which is always set.
        [Test]
        public void Awake_WithoutGrantHandler_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex(MissingReferencesPattern));

            HostRig rig = CreateHost(withGrantHandler: false);

            AssertDisabledWithoutService(rig);
        }

        // Why: the same as above, for the service factory. Without this check Awake would throw a
        // NullReferenceException after Instance had already been set to a host with no service.
        [Test]
        public void Awake_WithoutServiceFactory_LogsErrorAndDisables()
        {
            LogAssert.Expect(LogType.Error, new Regex(MissingReferencesPattern));

            HostRig rig = CreateHost(withFactory: false);

            AssertDisabledWithoutService(rig);
        }

        // Why: a misconfigured host still receives OnApplicationPause, and must not throw every time the app resumes.
        [Test]
        public void ApplicationResume_OnMisconfiguredHost_DoesNotThrow()
        {
            LogAssert.Expect(LogType.Error, new Regex(MissingReferencesPattern));
            HostRig rig = CreateHost(withCatalog: false);

            Assert.DoesNotThrow(() => rig.GameObject.SendMessage("OnApplicationPause", false));
        }

        // Why: other scripts read IAPServiceHost.Instance.Service in their Awake. That only works if the host's
        // Awake runs first, which is what the negative execution order guarantees.
        [Test]
        public void Host_RunsBeforeDefaultExecutionOrder()
        {
            var attribute = typeof(IAPServiceHost).GetCustomAttribute<DefaultExecutionOrder>();

            Assert.That(attribute, Is.Not.Null);
            Assert.That(attribute.order, Is.LessThan(0));
        }

        // ==================================================================================
        // Helpers
        // ==================================================================================

        // The GameObject starts inactive so the inspector fields can be set before Awake runs.
        private HostRig CreateHost(
            bool withCatalog = true,
            bool withFactory = true,
            bool withGrantHandler = true
        )
        {
            var gameObject = new GameObject("IAPServiceHost (test)");
            gameObject.SetActive(false);
            createdObjects.Add(gameObject);

            var rig = new HostRig
            {
                GameObject = gameObject,
                Host = gameObject.AddComponent<IAPServiceHost>(),
                Factory = gameObject.AddComponent<FakeServiceFactoryBehaviour>(),
                GrantHandler = gameObject.AddComponent<FakeGrantHandlerBehaviour>(),
                Catalog = ScriptableObject.CreateInstance<IAPCatalogConfig>(),
            };
            createdObjects.Add(rig.Catalog);

            if (withCatalog)
            {
                TestReflection.SetField(rig.Host, "catalog", rig.Catalog);
            }

            if (withFactory)
            {
                TestReflection.AssignInterfaceRef(rig.Host, "serviceFactory", rig.Factory);
            }

            if (withGrantHandler)
            {
                TestReflection.AssignInterfaceRef(rig.Host, "grantHandler", rig.GrantHandler);
            }

            rig.Settings = (IAPSettings)TestReflection.GetField(rig.Host, "settings");

            gameObject.SetActive(true); // Runs Awake.
            return rig;
        }

        private static void AssertDisabledWithoutService(HostRig rig)
        {
            Assert.That(rig.Host.enabled, Is.False);
            Assert.That(rig.Factory.CreateCount, Is.Zero);
            Assert.That(rig.Host.Service, Is.Null);
            Assert.That(IAPServiceHost.Instance, Is.Null);
        }
    }
}
