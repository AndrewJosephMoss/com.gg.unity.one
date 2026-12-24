using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace GG.Unity.Persistence
{
    [Preserve]
    public sealed class SaveMetadata
    {
        [Preserve, JsonProperty("name")]
        public string Name { get; set; }

        [Preserve, JsonProperty("savedAtUtc")]
        public DateTime? SavedAtUtc { get; internal set; }

        [Preserve, JsonProperty("extra")]
        public Dictionary<string, string> Extra { get; private set; } = new Dictionary<string, string>();
    }
}
