using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace GG.Unity.Persistence
{
    /// <summary>The saved JSON: <c>{ "metadata": { ... }, "data": { ... } }</c></summary>
    [Preserve]
    internal sealed class SaveDocument<T>
    {
        [Preserve, JsonProperty("metadata")]
        public SaveMetadata Metadata;

        [Preserve, JsonProperty("data")]
        public T Data;
    }

    internal static class SaveDocument
    {
        // Create, unlike JsonConvert, ignores global settings that other code may have changed.
        private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            // By default, loaded items are added to those a collection starts with. That would
            // duplicate list items and bring back removed dictionary entries.
            ObjectCreationHandling = ObjectCreationHandling.Replace,

            // In fields of type object, text that looks like a date stays text.
            DateParseHandling = DateParseHandling.None
        });

        public static string ToJson<T>(SaveDocument<T> document)
        {
            using (var writer = new StringWriter(CultureInfo.InvariantCulture))
            {
                Serializer.Serialize(writer, document);
                return writer.ToString();
            }
        }

        public static SaveDocument<T> FromJson<T>(string json)
        {
            SaveDocument<T> document;
            using (var reader = new JsonTextReader(new StringReader(json)))
                document = Serializer.Deserialize<SaveDocument<T>>(reader);

            if (document == null || document.Metadata == null || document.Data == null)
                throw new InvalidDataException("This save was not written by PersistentData.");
            return document;
        }
    }
}
