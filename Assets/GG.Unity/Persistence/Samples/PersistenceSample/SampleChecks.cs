/*Claude written tests*/

using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GG.Unity.Persistence.Samples
{
    /// <summary>
    /// Checks the package on the device it runs on. The package's own tests only run in the
    /// Editor, so they can't find problems with code stripping, IL2CPP or a phone's storage.
    ///
    /// Ordered by importance: what would hurt players most comes first.
    /// </summary>
    internal sealed class SampleChecks
    {
        private const string Secret = "check-secret";

        private class Item
        {
            public string id;
            public int count;
        }

        private class OldData
        {
            public int version = 1;
            public int coins;
        }

        private class Data
        {
            public int version = 2;
            public int coins;
            public float volume = 0.5f;
            public List<string> levels = new List<string> { "intro" };
            public Dictionary<string, int> boosters = new Dictionary<string, int> { { "bomb", 1 } };
            public Dictionary<int, List<Item>> chests = new Dictionary<int, List<Item>>();
            public HashSet<int> achievements = new HashSet<int>();
            public string Nickname { get; set; }
        }

        private class RestartData
        {
            public string value;
        }

        private readonly string folder;
        private readonly string restartPath;
        private readonly string expectedPath;

        private SaveSlots slots;
        private PersistentData<RestartData> waitingForRestart;

        public SampleChecks(string folder)
        {
            this.folder = folder;
            restartPath = Path.Combine(folder, "restart.dat");
            expectedPath = Path.Combine(folder, "restart-expected.txt");
        }

        /// <summary>Runs one check per step and returns a line about each.</summary>
        public IEnumerable<string> Run()
        {
            var checks = new List<KeyValuePair<string, Action>>();
            Action<string, Action> add = (name, check) => checks.Add(new KeyValuePair<string, Action>(name, check));

            add("All data types load as saved", AllDataTypes);
            add("Pausing saves waiting changes", Pausing);
            add("Interrupted save keeps progress", InterruptedSave);
            add("Damaged save uses its backup", DamagedSave);
            add("Edited save is rejected", EditedSave);
            add("Old save is migrated", Migration);
            add("Slots stay separate", SeparateSlots);
            add("Deleted slot stays deleted", DeletedSlot);
            add("Suppressed changes are saved later", SuppressedSaving);
            add("Metadata loads without opening", Metadata);
            add("Watch reports only its value", Watching);

            int failed = 0;
            foreach (KeyValuePair<string, Action> check in checks)
            {
                string error = RunOne(check.Value);
                if (error != null) failed++;
                yield return Describe(check.Key, error);
            }

            yield return failed == 0
                ? "\nAll " + checks.Count + " checks passed."
                : "\n" + failed + " of " + checks.Count + " checks failed.";

            string restartError = Try(StartRestartCheck);
            yield return restartError == null
                ? "\nOne left: close the app from the app switcher and open it again "
                    + "(in the Editor, stop and start Play mode)."
                : Describe("Prepare restart check", restartError);
        }

        /// <summary>
        /// Why: only a real restart proves that the system tells the app about pausing in time.
        /// The change is never saved directly, so it can only survive if that worked.
        /// </summary>
        private void StartRestartCheck()
        {
            string expected = Guid.NewGuid().ToString();
            waitingForRestart = new PersistentData<RestartData>(new SaveFile(restartPath, Secret));
            waitingForRestart.Update(d => d.value = expected, autoSave: false);
            File.WriteAllText(expectedPath, expected);
        }

        /// <summary>Returns a line about the restart check, or null if none was started.</summary>
        public string FinishRestartCheck()
        {
            if (!File.Exists(expectedPath)) return null;

            string error = Try(() =>
            {
                new SaveFile(restartPath, Secret).TryLoad(out string json);
                Expect(json != null && json.Contains(File.ReadAllText(expectedPath)),
                    "the change was lost when the app closed");
            });
            File.Delete(expectedPath);
            return Describe("Closing the app saves waiting changes", error);
        }

        /// <summary>
        /// Why: IL2CPP can remove or fail to run code that JSON needs, for some types only.
        /// Starting items must also not come back or be added twice.
        /// </summary>
        private void AllDataTypes()
        {
            slots.Open<Data>(1).Update(d =>
            {
                d.coins = 100;
                d.volume = 0.1f;
                d.levels.Add("cave");
                d.boosters.Remove("bomb");
                d.boosters["swap"] = 3;
                d.chests[7] = new List<Item> { new Item { id = "hat", count = 2 } };
                d.achievements.Add(4);
                d.Nickname = "J\u00fcrgen";
            });

            Data loaded = slots.Open<Data>(1).Data;
            Expect(loaded.coins == 100, "int");
            Expect(loaded.volume == 0.1f, "float");
            Expect(string.Join(",", loaded.levels.ToArray()) == "intro,cave", "list");
            Expect(loaded.boosters.Count == 1 && loaded.boosters["swap"] == 3, "dictionary");
            Expect(loaded.chests[7][0].id == "hat" && loaded.chests[7][0].count == 2, "nested collections");
            Expect(loaded.achievements.Contains(4), "hash set");
            Expect(loaded.Nickname == "J\u00fcrgen", "property");
        }

        /// <summary>
        /// Why: phones often kill paused apps. This checks that the package's hidden object was
        /// created in this build and saves when told about a pause.
        /// </summary>
        private void Pausing()
        {
            slots.Open<Data>(1).Update(d => d.coins = 100, autoSave: false);

            GameObject autoSaver = GameObject.Find("GG.Unity.Persistence.AutoSaver");
            Expect(autoSaver != null, "the automatic saver doesn't exist");
            autoSaver.SendMessage("OnApplicationPause", true);

            Expect(File.Exists(SlotPath(1)), "nothing was saved");
        }

        /// <summary>
        /// Why: if the app is killed in the last step of a save, only the temporary file has the
        /// newest progress.
        /// </summary>
        private void InterruptedSave()
        {
            SaveCoins(1, 10);
            SaveCoins(1, 20);
            File.Move(SlotPath(1), SlotPath(1) + ".tmp");

            ExpectLoads(LoadResult.Recovered, 20);
        }

        /// <summary>
        /// Why: a damaged file must cost the player one save, not all progress.
        /// </summary>
        private void DamagedSave()
        {
            SaveCoins(1, 10);
            SaveCoins(1, 20);
            File.WriteAllText(SlotPath(1), "damaged");

            ExpectLoads(LoadResult.Recovered, 10);
        }

        /// <summary>
        /// Why: this is what the obfuscation package is for, and it relies on cryptography code
        /// that differs between platforms.
        /// </summary>
        private void EditedSave()
        {
            SaveCoins(1, 10);
            byte[] bytes = File.ReadAllBytes(SlotPath(1));
            bytes[bytes.Length - 1] ^= 1;
            File.WriteAllBytes(SlotPath(1), bytes);

            ExpectLoads(LoadResult.Invalid, 0);
        }

        /// <summary>
        /// Why: every app update meets old saves. They must keep their values, be converted once,
        /// and get starting values for new fields.
        /// </summary>
        private void Migration()
        {
            slots.Open<OldData>(1).Update(d => d.coins = 5);
            Action<Data> migrate = d =>
            {
                if (d.version < 2) { d.coins *= 10; d.version = 2; }
            };

            slots.Open(1, migrate);
            Data loaded = slots.Open(1, migrate).Data;

            Expect(loaded.coins == 50, "expected 50 coins, got " + loaded.coins);
            Expect(loaded.volume == 0.5f, "new field has no starting value");
        }

        /// <summary>
        /// Why: playing in one slot must never change another, even if old code still holds the
        /// slot that was open before.
        /// </summary>
        private void SeparateSlots()
        {
            PersistentData<Data> first = slots.Open<Data>(1);
            first.Update(d => d.coins = 10);
            slots.Open<Data>(2).Update(d => d.coins = 20);

            bool refused = false;
            try { first.Update(d => d.coins = 99); }
            catch (ObjectDisposedException) { refused = true; }

            Expect(refused, "a closed slot could still be changed");
            ExpectLoads(LoadResult.Ok, 10);
        }

        /// <summary>
        /// Why: a slot has up to three files, and unsaved changes. Any of them could bring back
        /// what the player deleted.
        /// </summary>
        private void DeletedSlot()
        {
            SaveCoins(1, 10);
            SaveCoins(1, 20);
            slots.Open<Data>(1).Update(d => d.coins = 30, autoSave: false);
            slots.Delete(1);
            slots.Close();

            Expect(!slots.Exists(1), "the slot came back");
        }

        /// <summary>
        /// Why: suppressing a save should avoid a stutter, not lose the change.
        /// </summary>
        private void SuppressedSaving()
        {
            PersistentData<Data> data = slots.Open<Data>(1);
            data.AutoSave = false;
            data.Update(d => d.coins = 10);
            Expect(!slots.Exists(1), "saved although saving was off");

            data.AutoSave = true;
            Expect(slots.Exists(1), "not saved after turning saving on");
        }

        /// <summary>
        /// Why: slot menus depend on it, and it's a class the game never creates itself, which
        /// makes it easier for code stripping to break.
        /// </summary>
        private void Metadata()
        {
            PersistentData<Data> data = slots.Open<Data>(1);
            data.Metadata.Name = "Anna";
            data.Metadata.Extra["avatar"] = "fox";
            slots.Close();

            LoadResult result = slots.TryLoadMetadata(1, out SaveMetadata metadata);
            Expect(result == LoadResult.Ok, "result was " + result);
            Expect(metadata.Name == "Anna", "name");
            Expect(metadata.Extra["avatar"] == "fox", "extra");
            Expect(metadata.SavedAtUtc != null, "save time");
        }

        /// <summary>
        /// Why: UI relies on it. A mistake here is visible but doesn't cost any progress.
        /// </summary>
        private void Watching()
        {
            PersistentData<Data> data = slots.Open<Data>(1);
            int calls = 0;
            using (data.Watch(d => d.coins, coins => calls++))
            {
                data.Update(d => d.coins = 10);
                data.Update(d => d.volume = 1f);
            }
            data.Update(d => d.coins = 20);

            Expect(calls == 1, "expected 1 call, got " + calls);
        }

        // Every check starts with an empty folder, so a failure can't affect the next one.
        private string RunOne(Action check)
        {
            return Try(() =>
            {
                if (waitingForRestart != null) waitingForRestart.Dispose();
                waitingForRestart = null;

                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                slots = new SaveSlots(folder, Secret);
                try { check(); }
                finally { slots.Close(); }
            });
        }

        private static string Try(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                return e.Message;
            }
        }

        private static string Describe(string name, string error)
        {
            string line = error == null
                ? "<color=#80E080>PASS</color>  " + name
                : "<color=#FF8080>FAIL</color>  " + name + ": " + error;
            Debug.Log("[Persistence check] " + (error == null ? "PASS " : "FAIL ") + name);
            return line;
        }

        private static void Expect(bool condition, string problem)
        {
            if (!condition) throw new InvalidOperationException(problem);
        }

        private void ExpectLoads(LoadResult result, int coins)
        {
            PersistentData<Data> data = slots.Open<Data>(1);
            Expect(data.LoadResult == result, "expected " + result + ", got " + data.LoadResult);
            Expect(data.Data.coins == coins, "expected " + coins + " coins, got " + data.Data.coins);
        }

        private void SaveCoins(int slot, int coins)
        {
            slots.Open<Data>(slot).Update(d => d.coins = coins);
            slots.Close();
        }

        private string SlotPath(int slot)
        {
            return Path.Combine(folder, "slot_" + slot + ".dat");
        }
    }
}
