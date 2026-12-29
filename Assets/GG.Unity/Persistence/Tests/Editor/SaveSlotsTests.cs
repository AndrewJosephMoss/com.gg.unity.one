/*Claude written tests*/

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace GG.Unity.Persistence.Tests
{
    // Ordered by importance: what would hurt players most comes first.
    public class SaveSlotsTests
    {
        private class GameData
        {
            public int level = 1;
        }

        private const string Secret = "test-secret";

        private string folder;
        private SaveSlots slots;

        [SetUp]
        public void SetUp()
        {
            AutoSaver.ForgetAll();
            folder = Path.Combine(Path.GetTempPath(), "SaveSlotsTests-" + Guid.NewGuid());
            slots = new SaveSlots(folder, Secret); // Also checks that the folder gets created.
        }

        [TearDown]
        public void TearDown()
        {
            AutoSaver.ForgetAll();
            Directory.Delete(folder, true);
        }

        /// <summary>
        /// Why: this is the whole purpose of the class. Playing in one slot must never change
        /// another one.
        /// </summary>
        [Test]
        public void Slots_AreSeparateAfterRestart()
        {
            slots.Open<GameData>(1).Update(d => d.level = 10);
            slots.Open<GameData>(2).Update(d => d.level = 20);
            slots.Close();

            var restarted = new SaveSlots(folder, Secret);
            Assert.AreEqual(10, restarted.Open<GameData>(1).Data.level);
            Assert.AreEqual(20, restarted.Open<GameData>(2).Data.level);
        }

        /// <summary>
        /// Why: switching slots must not lose the last changes. The old slot must also stop
        /// saving, or stale data could later overwrite newer progress.
        /// </summary>
        [Test]
        public void OpeningAnotherSlot_SavesAndClosesTheFirst()
        {
            PersistentData<GameData> first = slots.Open<GameData>(1);
            first.Update(d => d.level = 10, autoSave: false);

            slots.Open<GameData>(2);

            Assert.Throws<ObjectDisposedException>(() => first.Update(d => d.level = 99));
            first.Data.level = 99;
            AutoSaver.SaveAll();
            Assert.AreEqual(10, slots.Open<GameData>(1).Data.level);
        }

        /// <summary>
        /// Why: a player who deletes the slot they're in expects it to be gone. Changes still
        /// waiting to be saved must not bring it back on the next pause.
        /// </summary>
        [Test]
        public void DeletingTheOpenSlot_DoesNotBringItBackOnPause()
        {
            PersistentData<GameData> data = slots.Open<GameData>(1);
            data.Update(d => d.level = 10);
            data.Update(d => d.level = 11, autoSave: false);

            slots.Delete(1);
            AutoSaver.SaveAll();
            slots.Close();

            Assert.IsFalse(slots.Exists(1));
        }

        /// <summary>
        /// Why: deleting one slot while playing in another must not close the one being played.
        /// </summary>
        [Test]
        public void DeletingAnotherSlot_KeepsTheOpenOne()
        {
            slots.Open<GameData>(1).Update(d => d.level = 10);
            PersistentData<GameData> open = slots.Open<GameData>(2);

            slots.Delete(1);
            open.Update(d => d.level = 20);

            Assert.IsFalse(slots.Exists(1));
            Assert.AreEqual(20, slots.Open<GameData>(2).Data.level);
        }

        /// <summary>
        /// Why: slot menus show names and dates for slots that aren't open. Looking must not
        /// change anything.
        /// </summary>
        [Test]
        public void Metadata_LoadsWithoutOpeningTheSlot()
        {
            PersistentData<GameData> data = slots.Open<GameData>(1);
            data.Metadata.Name = "Anna's game";
            data.Metadata.Extra["avatar"] = "fox";
            data.Save();

            SaveMetadata metadata;
            Assert.AreEqual(LoadResult.Ok, slots.TryLoadMetadata(1, out metadata));
            Assert.AreEqual("Anna's game", metadata.Name);
            Assert.AreEqual("fox", metadata.Extra["avatar"]);
            Assert.IsNotNull(metadata.SavedAtUtc);
            Assert.DoesNotThrow(() => data.Update(d => d.level = 2));
        }

        /// <summary>
        /// Why: the menu has to tell an empty slot from a damaged one, or the player might start
        /// a new game over a save that support could still look at.
        /// </summary>
        [Test]
        public void EmptyAndDamagedSlots_AreToldApart()
        {
            File.WriteAllBytes(Path.Combine(folder, "slot_2.dat"), new byte[] { 1, 2, 3 });

            SaveMetadata metadata;
            Assert.AreEqual(LoadResult.NotFound, slots.TryLoadMetadata(1, out metadata));
            Assert.IsNull(metadata);
            Assert.IsFalse(slots.Exists(1));

            Assert.AreEqual(LoadResult.Invalid, slots.TryLoadMetadata(2, out metadata));
            Assert.IsNull(metadata);
            Assert.IsTrue(slots.Exists(2));
        }

        /// <summary>
        /// Why: slots that live elsewhere, e.g. with an upload added, must work exactly like local
        /// ones: kept apart, loaded again after a restart, listed in menus and deletable.
        /// </summary>
        [Test]
        public void CustomStores_WorkLikeFiles()
        {
            var stores = new Dictionary<int, MemorySlot>();
            Func<int, ISlotStore> storeFor = slot =>
            {
                if (!stores.TryGetValue(slot, out MemorySlot store))
                {
                    stores[slot] = store = new MemorySlot();
                }
                return store;
            };

            var custom = new SaveSlots(storeFor);
            custom.Open<GameData>(1).Update(d => d.level = 10);
            custom.Open<GameData>(2).Update(d => d.level = 20);
            custom.Close();

            var restarted = new SaveSlots(storeFor);
            Assert.AreEqual(10, restarted.Open<GameData>(1).Data.level);
            Assert.AreEqual(LoadResult.Ok, restarted.TryLoadMetadata(2, out SaveMetadata metadata));
            Assert.IsNotNull(metadata.SavedAtUtc);

            restarted.Delete(2);
            Assert.IsFalse(restarted.Exists(2));
            Assert.IsTrue(restarted.Exists(1));
            Assert.IsEmpty(Directory.GetFiles(folder), "Nothing should be written to local files.");
            Assert.Throws<ArgumentOutOfRangeException>(() => restarted.Exists(-1));
        }

        private sealed class MemorySlot : ISlotStore
        {
            private string text;

            public bool Exists { get { return text != null; } }

            public void Save(string value)
            {
                text = value;
            }

            public LoadResult TryLoad(out string value)
            {
                value = text;
                return text == null ? LoadResult.NotFound : LoadResult.Ok;
            }

            public void Delete()
            {
                text = null;
            }
        }

        /// <summary>
        /// Why: a negative slot is a bug in the calling code, e.g. "nothing selected". It must
        /// not quietly create a save the player can never find.
        /// </summary>
        [Test]
        public void NegativeSlot_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => slots.Open<GameData>(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => slots.Delete(-1));
        }
    }
}
