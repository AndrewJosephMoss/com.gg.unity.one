using System;
using System.IO;

namespace GG.Unity.Persistence
{
    /// <summary>
    /// Numbered saves, with one slot open at a time.
    ///
    /// Data shared by all slots, such as purchases or the last used slot, belongs in a
    /// separate <see cref="PersistentData{T}"/>.
    /// </summary>
    public sealed class SaveSlots
    {
        private readonly Func<int, ISlotStore> storeFor;

        private IAutoSaved openData;
        private int openSlot;

        /// <summary>Keeps every slot in its own file in one folder.</summary>
        /// <param name="folder">Created if it doesn't exist.</param>
        /// <param name="secret">See <see cref="SaveFile"/>. Never change it after release.</param>
        public SaveSlots(string folder, string secret)
        {
            if (string.IsNullOrEmpty(folder))
                throw new ArgumentException("Folder is required", nameof(folder));
            if (string.IsNullOrEmpty(secret))
                throw new ArgumentException("Secret is required", nameof(secret));

            Directory.CreateDirectory(folder);
            storeFor = slot => new SaveFile(Path.Combine(folder, "slot_" + slot + ".dat"), secret);
        }

        /// <summary>Keeps slots wherever you like, e.g. in a store that also uploads them.</summary>
        /// <param name="storeFor">Returns the storage for a slot number. Called whenever a slot is
        /// needed, so it must be quick and always lead to the same save.</param>
        public SaveSlots(Func<int, ISlotStore> storeFor)
        {
            this.storeFor = storeFor ?? throw new ArgumentNullException(nameof(storeFor));
        }

        /// <summary>True if the slot has been saved, even if that save is now unusable.</summary>
        public bool Exists(int slot)
        {
            return StoreFor(slot).Exists;
        }

        /// <summary>
        /// Reads what a slot menu needs without opening the slot. Metadata is null if the
        /// result is NotFound (empty slot) or Invalid (damaged slot).
        /// </summary>
        public LoadResult TryLoadMetadata(int slot, out SaveMetadata metadata)
        {
            LoadResult result = StoreFor(slot).TryLoad(out string json);
            metadata = json == null ? null : SaveDocument.FromJson<object>(json).Metadata;
            return result;
        }

        /// <summary>
        /// Opens a slot, or starts a new save if it's empty. First saves and closes the slot
        /// that was open before, so its data can't be used any more.
        /// </summary>
        /// <param name="migrate">See <see cref="PersistentData{T}"/>.</param>
        public PersistentData<T> Open<T>(int slot, Action<T> migrate = null) where T : class, new()
        {
            ISlotStore store = StoreFor(slot);
            Close();

            var data = new PersistentData<T>(store, migrate);
            openData = data;
            openSlot = slot;
            return data;
        }

        /// <summary>Saves and closes the open slot, if there is one.</summary>
        public void Close()
        {
            if (openData == null)
            {
                return;
            }
            openData.SaveAutomatically();
            openData.CloseWithoutSaving();
            openData = null;
        }

        /// <summary>Deletes a slot for good. If it's open, closes it without saving, so it
        /// can't come back.</summary>
        public void Delete(int slot)
        {
            ISlotStore store = StoreFor(slot);
            if (openData != null && openSlot == slot)
            {
                openData.CloseWithoutSaving();
                openData = null;
            }
            store.Delete();
        }

        private ISlotStore StoreFor(int slot)
        {
            if (slot < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), "Slots start at 0");
            }
            return storeFor(slot);
        }
    }
}
