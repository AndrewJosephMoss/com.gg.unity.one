/*Claude written tests*/

using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace GG.Unity.Persistence.Tests
{
    // Ordered by importance: what would hurt players most comes first.
    public class PersistentDataTests
    {
        private class Item
        {
            public string id;
            public int count;
        }

        private class GameData
        {
            public int version = 1;
            public int coins;
            public float volume = 0.5f;
            public Dictionary<string, object> mixed = new Dictionary<string, object>();
            public List<string> levels = new List<string> { "intro" };
            public Dictionary<string, int> boosters = new Dictionary<string, int> { { "bomb", 1 } };
            public Dictionary<int, List<Item>> chests = new Dictionary<int, List<Item>>();
            public HashSet<int> achievements = new HashSet<int>();
            public string Nickname { get; set; }
        }

        private class OldGameData
        {
            public int coins = 0;
        }

        private class IncompatibleGameData
        {
            public List<int> coins = new List<int>();
        }

        private FakeStore store;

        [SetUp]
        public void SetUp()
        {
            AutoSaver.ForgetAll();
            store = new FakeStore();
        }

        [TearDown]
        public void TearDown()
        {
            AutoSaver.ForgetAll();
        }

        /// <summary>
        /// Why: this is the whole purpose of the class. It covers every kind of member the
        /// class promises to support, because an unsupported one would be lost silently.
        /// </summary>
        [Test]
        public void AllData_LoadsAfterRestart()
        {
            Open().Update(d =>
            {
                d.coins = 100;
                d.volume = 0.1f;
                d.mixed["event"] = "2026-12-23T10:00:00Z"; // Looks like a date, but is text.
                d.levels.Add("cave");
                d.boosters["swap"] = 3;
                d.chests[7] = new List<Item> { new Item { id = "hat", count = 2 } };
                d.achievements.Add(4);
                d.Nickname = "J\u00fcrgen";
            });

            GameData loaded = Open().Data;

            Assert.AreEqual(100, loaded.coins);
            Assert.AreEqual(0.1f, loaded.volume);
            Assert.AreEqual("2026-12-23T10:00:00Z", loaded.mixed["event"]);
            CollectionAssert.AreEqual(new[] { "intro", "cave" }, loaded.levels);
            Assert.AreEqual(3, loaded.boosters["swap"]);
            Assert.AreEqual("hat", loaded.chests[7][0].id);
            Assert.AreEqual(2, loaded.chests[7][0].count);
            Assert.IsTrue(loaded.achievements.Contains(4));
            Assert.AreEqual("J\u00fcrgen", loaded.Nickname);
        }

        /// <summary>
        /// Why: if an update changes a field in an incompatible way, starting fresh would
        /// overwrite real progress. It must fail visibly and leave the save alone.
        /// </summary>
        [Test]
        public void SaveThatDoesNotFitTheClass_ThrowsAndIsKept()
        {
            Open().Update(d => d.coins = 100);
            string saved = store.Text;
            AutoSaver.ForgetAll();

            Assert.Catch(() => new PersistentData<IncompatibleGameData>(store));
            AutoSaver.SaveAll();

            Assert.AreEqual(saved, store.Text);
        }

        /// <summary>
        /// Why: phones often kill paused apps without warning, so pausing is the last safe
        /// moment. It must save even while automatic saving is turned off.
        /// </summary>
        [Test]
        public void Pausing_SavesEvenWithAutoSaveOff()
        {
            PersistentData<GameData> data = Open();
            data.AutoSave = false;
            data.Update(d => d.coins = 100);
            Assert.AreEqual(0, store.SaveCount);

            AutoSaver.SaveAll();

            Assert.AreEqual(100, Open().Data.coins);
        }

        /// <summary>
        /// Why: storage can fill up at any time. That must not crash the game or lose the
        /// change, and the next save has to include it.
        /// </summary>
        [Test]
        public void FailedAutoSave_DoesNotThrowAndIsRetried()
        {
            PersistentData<GameData> data = Open();
            store.StorageIsFull = true;
            Assert.DoesNotThrow(() => data.Update(d => d.coins = 100));
            Assert.AreEqual(100, data.Data.coins);

            store.StorageIsFull = false;
            AutoSaver.SaveAll();

            Assert.AreEqual(100, Open().Data.coins);
        }

        /// <summary>
        /// Why: by default, Newtonsoft adds loaded items to a collection's starting items. Lists
        /// would grow with every restart, and used-up items would come back.
        /// </summary>
        [Test]
        public void CollectionsWithStartingItems_LoadExactlyAsSaved()
        {
            Open().Update(d => d.boosters.Remove("bomb"));

            GameData loaded = Open().Data;

            CollectionAssert.AreEqual(new[] { "intro" }, loaded.levels);
            Assert.AreEqual(0, loaded.boosters.Count);
        }

        /// <summary>
        /// Why: updates add fields that existing saves don't have. Those must get their
        /// starting value, not 0 or null, and the rest of the save must still load.
        /// </summary>
        [Test]
        public void FieldAddedInUpdate_GetsStartingValue()
        {
            new PersistentData<OldGameData>(store).Update(d => d.coins = 100);
            AutoSaver.ForgetAll();

            GameData loaded = Open().Data;

            Assert.AreEqual(100, loaded.coins);
            Assert.AreEqual(0.5f, loaded.volume);
            CollectionAssert.AreEqual(new[] { "intro" }, loaded.levels);
        }

        /// <summary>
        /// Why: a migration that isn't saved, or that also runs on new games, could apply
        /// twice and corrupt progress.
        /// </summary>
        [Test]
        public void Migration_RunsOnlyOnLoadedDataAndIsSaved()
        {
            Action<GameData> migrate = d =>
            {
                if (d.version == 1) { d.coins *= 10; d.version = 2; }
            };

            var newGame = new PersistentData<GameData>(store, migrate);
            Assert.AreEqual(1, newGame.Data.version);
            newGame.Update(d => d.coins = 5);
            newGame.Dispose();

            new PersistentData<GameData>(store, migrate).Dispose();
            var loadedAgain = new PersistentData<GameData>(store, migrate);

            Assert.AreEqual(50, loadedAgain.Data.coins);
            Assert.AreEqual(2, loadedAgain.Data.version);
        }

        /// <summary>
        /// Why: after loading from a backup, the main file is still damaged. The next save has
        /// to replace it even if the player changed nothing.
        /// </summary>
        [Test]
        public void RecoveredSave_IsWrittenAgain()
        {
            Open().Update(d => d.coins = 100);
            AutoSaver.ForgetAll();
            store.ResultWhenPresent = LoadResult.Recovered;
            store.SaveCount = 0;

            PersistentData<GameData> data = Open();
            Assert.AreEqual(LoadResult.Recovered, data.LoadResult);
            AutoSaver.SaveAll();

            Assert.AreEqual(1, store.SaveCount);
        }

        /// <summary>
        /// Why: a closed save may have been replaced by a newer one. Code still holding the old
        /// object must not be able to overwrite it.
        /// </summary>
        [Test]
        public void Disposing_SavesOnceMoreThenStops()
        {
            PersistentData<GameData> data = Open();
            data.Update(d => d.coins = 100, autoSave: false);

            data.Dispose();
            Assert.AreEqual(100, Open().Data.coins);

            data.Data.coins = 1;
            AutoSaver.SaveAll();
            data.Dispose();
            Assert.AreEqual(100, Open().Data.coins);
            Assert.Throws<ObjectDisposedException>(() => data.Update(d => d.coins = 1));
            Assert.Throws<ObjectDisposedException>(() => data.Save());
            Assert.Throws<ObjectDisposedException>(() => data.Reset());
        }

        /// <summary>
        /// Why: saving mid-action can cause a stutter. Suppressing it, for one change or for a
        /// whole level, must really prevent the write.
        /// </summary>
        [Test]
        public void SuppressedChanges_AreSavedLater()
        {
            PersistentData<GameData> data = Open();

            data.Update(d => d.coins = 1, autoSave: false);
            Assert.AreEqual(0, store.SaveCount);
            data.Save();
            Assert.AreEqual(1, store.SaveCount);

            data.AutoSave = false;
            data.Update(d => d.coins = 2);
            data.Update(d => d.coins = 3);
            Assert.AreEqual(1, store.SaveCount);
            data.AutoSave = true;
            Assert.AreEqual(2, store.SaveCount);
            Assert.AreEqual(3, Open().Data.coins);
        }

        /// <summary>
        /// Why: when the game asks for a save, it may want to tell the player that it failed.
        /// The failed save must not count as done.
        /// </summary>
        [Test]
        public void ManualSave_ThrowsOnFailureAndCanBeRepeated()
        {
            PersistentData<GameData> data = Open();
            data.Update(d => d.coins = 100, autoSave: false);

            store.StorageIsFull = true;
            Assert.Throws<IOException>(() => data.Save());
            Assert.IsNull(data.Metadata.SavedAtUtc);

            store.StorageIsFull = false;
            data.Save();
            Assert.AreEqual(100, Open().Data.coins);
        }

        /// <summary>
        /// Why: slot menus depend on the metadata. It has to survive a restart, and the save
        /// time has to be set without the game doing anything.
        /// </summary>
        [Test]
        public void Metadata_LoadsAfterRestart()
        {
            DateTime before = DateTime.UtcNow;
            PersistentData<GameData> data = Open();
            Assert.IsNull(data.Metadata.SavedAtUtc);
            data.Metadata.Name = "Anna's game";
            data.Metadata.Extra["avatar"] = "fox";
            data.Save();

            SaveMetadata loaded = Open().Metadata;

            Assert.AreEqual("Anna's game", loaded.Name);
            Assert.AreEqual("fox", loaded.Extra["avatar"]);
            Assert.AreEqual(DateTimeKind.Utc, loaded.SavedAtUtc.Value.Kind);
            Assert.IsTrue(loaded.SavedAtUtc >= before && loaded.SavedAtUtc <= DateTime.UtcNow);
        }

        /// <summary>
        /// Why: "start over" must also survive a restart, but shouldn't rename the player's save.
        /// </summary>
        [Test]
        public void Reset_StartsFreshAndKeepsMetadata()
        {
            PersistentData<GameData> data = Open();
            data.Metadata.Name = "Anna's game";
            data.Update(d => d.coins = 100);

            data.Reset();

            PersistentData<GameData> loaded = Open();
            Assert.AreEqual(0, loaded.Data.coins);
            Assert.AreEqual("Anna's game", loaded.Metadata.Name);
        }

        /// <summary>
        /// Why: it's easy to change the data directly by mistake. The change should still be
        /// saved on the next pause, not lost.
        /// </summary>
        [Test]
        public void ChangeMadeWithoutUpdate_IsSavedOnPause()
        {
            Open().Data.coins = 100;

            AutoSaver.SaveAll();

            Assert.AreEqual(100, Open().Data.coins);
        }

        /// <summary>
        /// Why: every write costs time and replaces the backup. Pausing repeatedly without
        /// changes would leave two identical copies instead of an older one to fall back to.
        /// </summary>
        [Test]
        public void UnchangedData_IsNotWrittenAgain()
        {
            Open().Update(d => d.coins = 100);
            AutoSaver.SaveAll();
            Assert.AreEqual(1, store.SaveCount);

            AutoSaver.ForgetAll();
            Open();
            AutoSaver.SaveAll();
            Assert.AreEqual(1, store.SaveCount);
        }

        /// <summary>
        /// Why: UI such as a coin counter relies on this event. A bug in the UI must not
        /// prevent the change from being saved, so saving comes first.
        /// </summary>
        [Test]
        public void Changed_IsRaisedAfterSaving()
        {
            PersistentData<GameData> data = Open();
            int raised = 0;
            data.Changed += () =>
            {
                raised++;
                Assert.AreEqual(raised, store.SaveCount);
            };

            data.Update(d => d.coins = 100);
            data.Reset();

            Assert.AreEqual(2, raised);
        }

        /// <summary>
        /// Why: this is the whole purpose of Watch. Reacting to unrelated changes would, for
        /// example, play the coin animation when the player only used a booster.
        /// </summary>
        [Test]
        public void Watch_IsCalledOnlyWhenItsValueChanges()
        {
            PersistentData<GameData> data = Open();
            var received = new List<int>();
            data.Watch(d => d.coins, received.Add);

            data.Update(d => d.coins = 100);
            data.Update(d => d.coins = 100);
            data.Update(d => d.volume = 1f);
            data.Update(d => d.coins = 50, autoSave: false);
            data.Reset();

            CollectionAssert.AreEqual(new[] { 100, 50, 0 }, received);
        }

        /// <summary>
        /// Why: UI stops watching when it's destroyed, sometimes because of the very change
        /// being announced. A late call would then use a destroyed object and cause an error.
        /// </summary>
        [Test]
        public void DisposedWatch_IsNeverCalled()
        {
            PersistentData<GameData> data = Open();
            int calls = 0;
            IDisposable second = null;
            data.Watch(d => d.coins, coins => second.Dispose());
            second = data.Watch(d => d.coins, coins => calls++);

            data.Update(d => d.coins = 100);
            data.Update(d => d.coins = 200);

            Assert.AreEqual(0, calls);
            Assert.DoesNotThrow(() => second.Dispose());
        }

        /// <summary>
        /// Why: a reaction may change the data itself, e.g. swapping 100 coins for a booster. It
        /// must run once per change and not trigger itself endlessly.
        /// </summary>
        [Test]
        public void WatchThatUpdatesTheData_DoesNotLoop()
        {
            PersistentData<GameData> data = Open();
            var received = new List<int>();
            data.Watch(d => d.coins, coins =>
            {
                received.Add(coins);
                Assert.Less(received.Count, 10, "Endless loop");
                if (coins >= 100) data.Update(d => d.coins -= 100);
                else data.Update(d => d.volume = 1f);
            });

            data.Update(d => d.coins = 130);

            CollectionAssert.AreEqual(new[] { 130, 30 }, received);
        }

        /// <summary>
        /// Why: watching a collection itself never reports anything, so the documented
        /// alternatives have to work.
        /// </summary>
        [Test]
        public void Watch_WorksForCollectionCountsAndEntries()
        {
            PersistentData<GameData> data = Open();
            var counts = new List<int>();
            var bombs = new List<int>();
            data.Watch(d => d.levels.Count, counts.Add);
            data.Watch(d => d.boosters.TryGetValue("bomb", out int count) ? count : 0, bombs.Add);

            data.Update(d => d.levels.Add("cave"));
            data.Update(d => d.boosters["bomb"] = 5);
            data.Update(d => d.boosters.Remove("bomb"));

            CollectionAssert.AreEqual(new[] { 2 }, counts);
            CollectionAssert.AreEqual(new[] { 5, 0 }, bombs);
        }

        private PersistentData<GameData> Open()
        {
            return new PersistentData<GameData>(store);
        }
    }
}
