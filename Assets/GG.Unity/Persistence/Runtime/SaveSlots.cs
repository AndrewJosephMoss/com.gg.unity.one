using System;
using System.IO;

namespace GG.Unity.Persistence
{
    /// <summary>
    /// Numbered saves in one folder, with one slot open at a time.
    ///
    /// Data shared by all slots, such as purchases or the last used slot, belongs in a
    /// separate <see cref="PersistentData{T}"/>.
    /// </summary>
    public sealed class SaveSlots
    {
        private readonly string folder;
        private readonly string secret;

        private IAutoSaved openData;
        private int openSlot;

        /// <param name="folder">Created if it doesn't exist.</param>
        /// <param name="secret">See <see cref="SaveFile"/>. Never change it after release.</param>
        public SaveSlots(string folder, string secret)
        {
            if (string.IsNullOrEmpty(folder))
                throw new ArgumentException("Folder is required", nameof(folder));
            if (string.IsNullOrEmpty(secret))
                throw new ArgumentException("Secret is required", nameof(secret));

            this.folder = folder;
            this.secret = secret;
            Directory.CreateDirectory(folder);
        }

        /// <summary>True if the slot has been saved, even if that save is now unusable.</summary>
        public bool Exists(int slot)
        {
            return FileFor(slot).Exists;
        }

        /// <summary>
        /// Reads what a slot menu needs without opening the slot. Metadata is null if the
        /// result is NotFound (empty slot) or Invalid (damaged slot).
        /// </summary>
        public LoadResult TryLoadMetadata(int slot, out SaveMetadata metadata)
        {
            LoadResult result = FileFor(slot).TryLoad(out string json);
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
            SaveFile file = FileFor(slot);
            Close();

            var data = new PersistentData<T>(file, migrate);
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
            SaveFile file = FileFor(slot);
            if (openData != null && openSlot == slot)
            {
                openData.CloseWithoutSaving();
                openData = null;
            }
            file.Delete();
        }

        private SaveFile FileFor(int slot)
        {
            if (slot < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(slot), "Slots start at 0");
            }
            return new SaveFile(Path.Combine(folder, "slot_" + slot + ".dat"), secret);
        }
    }
}
