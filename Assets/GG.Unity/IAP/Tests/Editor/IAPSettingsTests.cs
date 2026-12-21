// ***Claude created tests***
using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Serialization;

namespace GG.Unity.IAP.Tests
{
    /// <summary>Edit Mode tests for <see cref="IAPSettings"/>. Ordered most important first.</summary>
    public sealed class IAPSettingsTests
    {
        // Why: the TimeSpan properties are what IAPService passes to the store, so the seconds-to-TimeSpan
        // conversion must use the configured values. Non-default values avoid passing by coincidence.
        [Test]
        public void TimeoutProperties_UseConfiguredSeconds()
        {
            IAPSettings settings = FromJson("{\"connectTimeoutSeconds\":7.5,\"fetchTimeoutSeconds\":42}");

            Assert.That(settings.ConnectTimeout, Is.EqualTo(TimeSpan.FromSeconds(7.5)));
            Assert.That(settings.FetchTimeout, Is.EqualTo(TimeSpan.FromSeconds(42)));
        }

        // Why: projects that never touched the inspector get these defaults. A changed default silently
        // changes retry and timeout behaviour in every such project.
        [Test]
        public void Defaults_MatchDocumentedValues()
        {
            var settings = new IAPSettings();

            Assert.That(settings.BaseRetryDelaySeconds, Is.EqualTo(2f));
            Assert.That(settings.MaxRetryDelaySeconds, Is.EqualTo(60f));
            Assert.That(settings.JitterFraction, Is.EqualTo(0.2f));
            Assert.That(settings.ConnectTimeoutSeconds, Is.EqualTo(15f));
            Assert.That(settings.FetchTimeoutSeconds, Is.EqualTo(20f));
            Assert.That(settings.ConnectTimeout, Is.EqualTo(TimeSpan.FromSeconds(15)));
            Assert.That(settings.FetchTimeout, Is.EqualTo(TimeSpan.FromSeconds(20)));
        }

        // Why: the rename attribute keeps timeouts saved under the old field name. Removing it would silently
        // reset them to the default in existing scenes and prefabs.
        [Test]
        public void FetchTimeout_KeepsFormerSerializedName()
        {
            FieldInfo field = typeof(IAPSettings).GetField(
                "fetchTimeoutSeconds",
                BindingFlags.Instance | BindingFlags.NonPublic
            );
            Assert.That(field, Is.Not.Null, "fetchTimeoutSeconds was renamed.");

            var attribute = field.GetCustomAttribute<FormerlySerializedAsAttribute>();

            Assert.That(attribute, Is.Not.Null);
            Assert.That(attribute.oldName, Is.EqualTo("productFetchTimeoutSeconds"));
        }

        // Why: catches a field accidentally losing [SerializeField], which would drop the inspector value.
        [Test]
        public void AllValues_SurviveSerialisationRoundTrip()
        {
            IAPSettings original = FromJson(
                "{\"baseRetryDelaySeconds\":3,\"maxRetryDelaySeconds\":90,\"jitterFraction\":0.1,"
                    + "\"connectTimeoutSeconds\":11,\"fetchTimeoutSeconds\":12}"
            );

            IAPSettings copy = JsonUtility.FromJson<IAPSettings>(JsonUtility.ToJson(original));

            Assert.That(copy.BaseRetryDelaySeconds, Is.EqualTo(3f));
            Assert.That(copy.MaxRetryDelaySeconds, Is.EqualTo(90f));
            Assert.That(copy.JitterFraction, Is.EqualTo(0.1f));
            Assert.That(copy.ConnectTimeoutSeconds, Is.EqualTo(11f));
            Assert.That(copy.FetchTimeoutSeconds, Is.EqualTo(12f));
        }

        private static IAPSettings FromJson(string json)
        {
            var settings = new IAPSettings();
            JsonUtility.FromJsonOverwrite(json, settings);
            return settings;
        }
    }
}
