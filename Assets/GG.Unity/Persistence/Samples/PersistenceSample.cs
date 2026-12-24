using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GG.Unity.Persistence.Samples
{
    /// <summary>Everything that uses the package. The UI is in PersistenceSampleUI.</summary>
    public sealed class PersistenceSample : MonoBehaviour
    {
        public const int SlotCount = 3;
        public const int BoosterPrice = 30;

        private const string Secret = "use-your-own-long-random-string";

        private readonly List<string> messages = new List<string>();

        private string folder;
        private SaveSlots slots;
        private IDisposable coinWatch;

        public event Action Refreshed;

        public PersistentData<SharedData> Shared { get; private set; }

        /// <summary>Null while no slot is open.</summary>
        public PersistentData<GameData> Game { get; private set; }

        public IList<string> Messages { get { return messages; } }

        public bool CanContinue
        {
            get { return Shared.Data.lastSlot > 0 && slots.Exists(Shared.Data.lastSlot); }
        }

        private void Awake()
        {
            folder = Path.Combine(Application.persistentDataPath, "PersistenceSample");
            slots = new SaveSlots(folder, Secret);
            Shared = new PersistentData<SharedData>(new SaveFile(Path.Combine(folder, "shared.dat"), Secret));
            Log("Shared data: " + Shared.LoadResult);
        }

        private void OnDestroy()
        {
            if (coinWatch != null) coinWatch.Dispose();
            slots.Close();
            Shared.Dispose();
        }

        // ---- Slot menu ----

        public string DescribeSlot(int slot)
        {
            LoadResult result = slots.TryLoadMetadata(slot, out SaveMetadata metadata);
            if (result == LoadResult.NotFound) return "Empty";
            if (result == LoadResult.Invalid) return "Damaged, no backup";

            metadata.Extra.TryGetValue("avatar", out string avatar);
            string description = metadata.Name + " (" + avatar + "), "
                + metadata.SavedAtUtc.Value.ToLocalTime().ToString("g");
            return result == LoadResult.Recovered ? description + "\nDamaged, but has a backup" : description;
        }

        public void OpenSlot(int slot)
        {
            Game = slots.Open<GameData>(slot, Migrate);
            Log("Opened slot " + slot + ": " + Game.LoadResult);

            if (Game.Metadata.Name == null)
            {
                Game.Metadata.Name = "Player " + slot;
                Game.Metadata.Extra["avatar"] = "fox";
            }

            Game.Changed += Refresh;
            coinWatch = Game.Watch(d => d.coins, coins => Log("Watch: coins are now " + coins));

            Shared.Update(d => d.lastSlot = slot);
            Refresh();
        }

        public void CloseSlot()
        {
            coinWatch.Dispose();
            slots.Close();
            Game = null;
            Log("Saved and closed the slot");
        }

        public void DeleteSlot(int slot)
        {
            slots.Delete(slot);
            Log("Deleted slot " + slot);
        }

        public void BuyRemoveAds()
        {
            Shared.Update(d => d.adsRemoved = true);
            Log("Ads removed in every slot");
        }

        // ---- Playing ----

        public void EarnCoins()
        {
            Game.Update(d => d.coins += 50);
        }

        public void BuyBooster()
        {
            if (Game.Data.coins < BoosterPrice) return;

            // One Update, so a save never contains the payment without the booster.
            Game.Update(d =>
            {
                d.coins -= BoosterPrice;
                d.boosters.TryGetValue("bomb", out int bombs);
                d.boosters["bomb"] = bombs + 1;
            });
        }

        public void EarnCoinWithoutSaving()
        {
            Game.Update(d => d.coins++, autoSave: false);
        }

        public void StartLevel()
        {
            Game.AutoSave = false;
            Log("Level started: automatic saving is off");
        }

        public void FinishLevel()
        {
            Game.Update(d =>
            {
                d.achievements.Add("Finished level " + d.level);
                d.level++;
            });
            Game.AutoSave = true;
            Log("Level finished: everything saved at once");
        }

        public void Rename(string newName)
        {
            // The text field also reports when it's hidden, which can be after closing the slot.
            if (Game == null || newName == Game.Metadata.Name) return;

            if (string.IsNullOrEmpty(newName))
            {
                Refresh();
                return;
            }

            Game.Metadata.Name = newName;
            SaveNow();
        }

        public void SaveNow()
        {
            try
            {
                Game.Save();
                Log("Saved");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Log("Saving failed: " + e.Message);
            }
        }

        public void ResetProgress()
        {
            Game.Reset();
            Log("Progress reset, name kept");
        }

        // ---- Things that normally only go wrong by themselves ----

        public void DamageSlot(int slot)
        {
            string path = Path.Combine(folder, "slot_" + slot + ".dat");
            if (!File.Exists(path))
            {
                Log("Slot " + slot + " has no file to damage");
                return;
            }

            File.WriteAllText(path, "damaged");
            Log("Damaged slot " + slot + ". Open it to see what happens");
        }

        public void CreateVersion1Save(int slot)
        {
            slots.Delete(slot);
            PersistentData<GameDataVersion1> old = slots.Open<GameDataVersion1>(slot);
            old.Metadata.Name = "Old save";
            old.Metadata.Extra["avatar"] = "owl";
            slots.Close();
            Log("Slot " + slot + " now holds a version 1 save with " + old.Data.coins + " coins");
        }

        private void Migrate(GameData data)
        {
            if (data.version >= 2) return;

            data.coins *= 10;
            data.version = 2;
            Log("Migrated from version 1: coins are now " + data.coins);
        }

        private void Log(string message)
        {
            messages.Add(message);
            Refresh();
        }

        private void Refresh()
        {
            if (Refreshed != null) Refreshed();
        }
    }
}
