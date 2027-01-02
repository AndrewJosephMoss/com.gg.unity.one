using System;
using UnityEngine;

namespace GG.Unity.Advertisement.Interstitials
{
    /// <summary>A UTC time in PlayerPrefs. Anything unreadable counts as not stored.</summary>
    internal static class StoredTime
    {
        public static DateTime? Load(string key)
        {
            string stored = PlayerPrefs.GetString(key, null);
            if (
                string.IsNullOrEmpty(stored)
                || !long.TryParse(stored, out long ticks)
                || ticks < DateTime.MinValue.Ticks
                || ticks > DateTime.MaxValue.Ticks
            )
            {
                return null;
            }

            return new DateTime(ticks, DateTimeKind.Utc);
        }

        public static void Set(string key, DateTime utc) =>
            PlayerPrefs.SetString(key, utc.Ticks.ToString());
    }
}
