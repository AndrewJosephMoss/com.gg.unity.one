// ***Claude created tests***
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace GG.Unity.IAP.Tests
{
    /// <summary>
    /// Edit Mode tests for <see cref="IAPCatalogConfig"/>. OnValidate is editor-only, so these must run in Edit Mode.
    /// Tests are ordered most important first.
    /// </summary>
    public sealed class IAPCatalogConfigTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private IAPCatalogConfig catalog;

        [SetUp]
        public void SetUp()
        {
            catalog = ScriptableObject.CreateInstance<IAPCatalogConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(catalog);
        }

        // Why: two entries with one id map to a single store product, so one of them silently gets the wrong
        // type (for example a non-consumable treated as consumable). The warning is the only guard.
        [Test]
        public void Validate_DuplicateId_Warns()
        {
            SetEntries("gems", "premium", "gems");

            LogAssert.Expect(LogType.Warning, new Regex("Duplicate catalog id 'gems'"));
            Validate();
        }

        // Why: an entry without an id is silently dropped from the store catalog, so the designer must be told.
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Validate_MissingId_Warns(string id)
        {
            SetEntries("gems", id);

            LogAssert.Expect(LogType.Warning, new Regex("empty id will be ignored"));
            Validate();
        }

        // Why: warnings on a valid catalog would train people to ignore the real ones.
        [Test]
        public void Validate_ValidCatalog_LogsNothing()
        {
            SetEntries("gems", "premium", "vip");

            Validate();

            LogAssert.NoUnexpectedReceived();
        }

        // Why: blank entries are reported as missing ids, not as a confusing duplicate of an empty id.
        [Test]
        public void Validate_SeveralEmptyIds_AreNotReportedAsDuplicates()
        {
            SetEntries("", "");

            LogAssert.Expect(LogType.Warning, new Regex("empty id will be ignored"));
            LogAssert.Expect(LogType.Warning, new Regex("empty id will be ignored"));
            Validate();

            LogAssert.NoUnexpectedReceived();
        }

        // Why: every extra copy is a separate mistake to fix, so each one is reported.
        [Test]
        public void Validate_ThreeCopiesOfAnId_WarnsTwice()
        {
            SetEntries("gems", "gems", "gems");

            LogAssert.Expect(LogType.Warning, new Regex("Duplicate catalog id 'gems'"));
            LogAssert.Expect(LogType.Warning, new Regex("Duplicate catalog id 'gems'"));
            Validate();

            LogAssert.NoUnexpectedReceived();
        }

        // Why: service factories iterate Products straight away, so a new catalog must give an empty list, not null.
        [Test]
        public void Products_OnNewCatalog_IsEmptyNotNull()
        {
            Assert.That(catalog.Products, Is.Not.Null);
            Assert.That(catalog.Products, Is.Empty);
        }

        // Why: checks that the per-store id overrides survive and the order is kept, since factories read both.
        [Test]
        public void Products_ExposesEntriesInOrderWithStoreOverrides()
        {
            List<IAPCatalogConfig.Product> list = ProductList();
            list.Add(
                new IAPCatalogConfig.Product
                {
                    id = "gems",
                    type = IAPProductType.Consumable,
                    googlePlayId = "gems_android",
                    appleAppStoreId = "com.example.gems",
                }
            );
            list.Add(new IAPCatalogConfig.Product { id = "premium", type = IAPProductType.NonConsumable });

            Assert.That(catalog.Products, Has.Count.EqualTo(2));
            Assert.That(catalog.Products[0].id, Is.EqualTo("gems"));
            Assert.That(catalog.Products[0].type, Is.EqualTo(IAPProductType.Consumable));
            Assert.That(catalog.Products[0].googlePlayId, Is.EqualTo("gems_android"));
            Assert.That(catalog.Products[0].appleAppStoreId, Is.EqualTo("com.example.gems"));
            Assert.That(catalog.Products[1].id, Is.EqualTo("premium"));
        }

        private List<IAPCatalogConfig.Product> ProductList()
        {
            FieldInfo field = typeof(IAPCatalogConfig).GetField("products", PrivateInstance);
            Assert.That(field, Is.Not.Null, "IAPCatalogConfig.products field was renamed.");
            return (List<IAPCatalogConfig.Product>)field.GetValue(catalog);
        }

        private void SetEntries(params string[] ids)
        {
            List<IAPCatalogConfig.Product> list = ProductList();
            list.Clear();
            foreach (string id in ids)
            {
                list.Add(new IAPCatalogConfig.Product { id = id, type = IAPProductType.NonConsumable });
            }
        }

        private void Validate()
        {
            MethodInfo onValidate = typeof(IAPCatalogConfig).GetMethod("OnValidate", PrivateInstance);
            Assert.That(onValidate, Is.Not.Null, "IAPCatalogConfig.OnValidate was renamed or removed.");
            onValidate.Invoke(catalog, null);
        }
    }
}
