using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine.Scripting;

namespace GG.Unity.Persistence
{
    /// <summary>
    /// Describes a save, e.g. for a slot menu. Stored in the same file as the game data, so
    /// the two always match.
    /// </summary>
    [Preserve]
    public sealed class SaveMetadata
    {
        /// <summary>A name for the save, e.g. chosen by the player. Null until set.</summary>
        [Preserve, JsonProperty("name")]
        public string Name { get; set; }

        /// <summary>When this was last saved, by the device's clock (which players can change).
        /// Set automatically. Null until the first save.</summary>
        [Preserve, JsonProperty("savedAtUtc")]
        public DateTime? SavedAtUtc { get; internal set; }

        /// <summary>Anything else the project wants to attach. Values are strings, so they load
        /// back exactly as they were saved.</summary>
        [Preserve, JsonProperty("extra")]
        public Dictionary<string, string> Extra { get; private set; } = new Dictionary<string, string>();
    }
}
