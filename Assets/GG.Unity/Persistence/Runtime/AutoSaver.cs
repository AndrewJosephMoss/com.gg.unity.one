using System.Collections.Generic;
using UnityEngine;

namespace GG.Unity.Persistence
{
    internal interface IAutoSaved
    {
        void SaveAutomatically();
        void CloseWithoutSaving();
    }

    /// <summary>
    /// Saves all open data when the app pauses or quits. Creates itself when the game starts.
    ///
    /// Doesn't react to focus loss, because opening the keyboard on Android causes that too.
    /// </summary>
    [AddComponentMenu("")]
    internal sealed class AutoSaver : MonoBehaviour
    {
        private static readonly List<IAutoSaved> Open = new List<IAutoSaved>();

        public static void Add(IAutoSaved data)
        {
            Open.Add(data);
        }

        public static void Remove(IAutoSaved data)
        {
            Open.Remove(data);
        }

        public static void SaveAll()
        {
            foreach (IAutoSaved data in Open.ToArray())
            {
                data.SaveAutomatically();
            }
        }

        // Static fields survive between play sessions if domain reload is turned off in the
        // Editor. Without this, data from the last session would overwrite newer saves.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ForgetAll()
        {
            Open.Clear();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Create()
        {
            var gameObject = new GameObject("GG.Unity.Persistence.AutoSaver");
            gameObject.hideFlags = HideFlags.HideInHierarchy;
            DontDestroyOnLoad(gameObject);
            gameObject.AddComponent<AutoSaver>();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                SaveAll();
            }
        }

        private void OnApplicationQuit()
        {
            SaveAll();
        }
    }
}
