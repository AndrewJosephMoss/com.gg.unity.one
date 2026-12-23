/*Claude written tests*/

using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace GG.Unity.Persistence.Tests
{
    // Ordered by importance: what would hurt players most comes first.
    public class SaveFileTests
    {
        private const string Secret = "test-secret";

        private string folder;
        private string path;
        private string tempPath;
        private string backupPath;
        private SaveFile saveFile;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "SaveFileTests-" + Guid.NewGuid());
            Directory.CreateDirectory(folder);

            path = Path.Combine(folder, "save.dat");
            tempPath = path + ".tmp";
            backupPath = path + ".bak";
            saveFile = new SaveFile(path, Secret);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(folder, true);
        }

        /// <summary>
        /// Why: this is the whole purpose of the class. A new instance does the loading,
        /// because in the game that happens after an app restart.
        /// </summary>
        [Test]
        public void SavedText_LoadsAfterRestart()
        {
            const string json = "{\"level\":12,\"name\":\"J\u00fcrgen \ud83d\ude80\"}";
            saveFile.Save(json);

            AssertLoads(new SaveFile(path, Secret), LoadResult.Ok, json);
        }

        /// <summary>
        /// Why: phones kill apps at any moment. If that happens while the new save is being
        /// written, the player must keep their current one.
        /// </summary>
        [Test]
        public void KilledWhileWriting_KeepsCurrentSave()
        {
            saveFile.Save("current");
            File.WriteAllBytes(tempPath, new byte[] { 1, 2, 3 });

            AssertLoads(saveFile, LoadResult.Ok, "current");
        }

        /// <summary>
        /// Why: for a brief moment during a save, the main file doesn't exist. If the app is
        /// killed right then, the new save must be found, not the older backup.
        /// </summary>
        [Test]
        public void KilledDuringSwap_LoadsNewestSave()
        {
            saveFile.Save("old");
            saveFile.Save("new");
            File.Move(path, tempPath);

            AssertLoads(saveFile, LoadResult.Recovered, "new");
        }

        /// <summary>
        /// Why: storage can fill up at any time. A failed save must report the problem and
        /// leave the current save usable.
        /// </summary>
        [Test]
        public void FailedWrite_ThrowsAndKeepsCurrentSave()
        {
            saveFile.Save("current");
            Directory.CreateDirectory(tempPath); // A folder with this name blocks the write.

            Assert.Catch(() => saveFile.Save("new"));

            AssertLoads(saveFile, LoadResult.Ok, "current");
        }

        /// <summary>
        /// Why: if the main file gets damaged, losing one save is acceptable but losing all
        /// progress is not.
        /// </summary>
        [Test]
        public void DamagedSave_LoadsBackup()
        {
            saveFile.Save("old");
            saveFile.Save("new");
            ChangeLastByte(path);

            AssertLoads(saveFile, LoadResult.Recovered, "old");
        }

        /// <summary>
        /// Why: rejecting edited saves is the reason for using the obfuscation package. This
        /// checks it is really connected, and that no edited text reaches the game.
        /// </summary>
        [Test]
        public void EditedSave_IsRejected()
        {
            saveFile.Save("{\"coins\":100}");
            ChangeLastByte(path);

            AssertLoads(saveFile, LoadResult.Invalid, null);
        }

        /// <summary>
        /// Why: after an interrupted first save, the temp file is the only copy. The next save
        /// must keep it as a backup, or a second interruption could lose everything.
        /// </summary>
        [Test]
        public void SavingAfterInterruptedFirstSave_KeepsThatSaveAsBackup()
        {
            saveFile.Save("first");
            File.Move(path, tempPath);

            saveFile.Save("second");
            AssertLoads(saveFile, LoadResult.Ok, "second");

            ChangeLastByte(path);
            AssertLoads(saveFile, LoadResult.Recovered, "first");
        }

        /// <summary>
        /// Why: a player whose files are all unusable starts a new game. Leftover bad files
        /// must not stop that new game from being saved, or leave old bytes at the end of it.
        /// </summary>
        [Test]
        public void SavingOverUnusableFiles_Works()
        {
            byte[] garbage = new byte[1000]; // Longer than the new save.
            File.WriteAllBytes(path, garbage);
            File.WriteAllBytes(tempPath, garbage);
            File.WriteAllBytes(backupPath, garbage);
            AssertLoads(saveFile, LoadResult.Invalid, null);

            saveFile.Save("new game");

            AssertLoads(saveFile, LoadResult.Ok, "new game");
        }

        /// <summary>
        /// Why: a save has up to three files. If any of them is missed, a deleted save comes
        /// back the next time the game starts.
        /// </summary>
        [Test]
        public void DeletedSave_DoesNotComeBack()
        {
            saveFile.Save("old");
            saveFile.Save("new");
            File.Copy(path, tempPath);
            Assert.IsTrue(saveFile.Exists);

            saveFile.Delete();

            Assert.IsFalse(saveFile.Exists);
            AssertLoads(saveFile, LoadResult.NotFound, null);
        }

        /// <summary>
        /// Why: every player starts without a save. That must not look like an error, or the
        /// game can't tell a new player from a damaged save.
        /// </summary>
        [Test]
        public void FirstLaunch_ReportsNotFound()
        {
            AssertLoads(saveFile, LoadResult.NotFound, null);
        }

        /// <summary>
        /// Why: the game saves many times per session, and each save has to replace the backup
        /// from the one before. The latest save must always win.
        /// </summary>
        [Test]
        public void SavingRepeatedly_LoadsLatest()
        {
            saveFile.Save("first");
            saveFile.Save("second");
            saveFile.Save("third");

            AssertLoads(saveFile, LoadResult.Ok, "third");
        }

        /// <summary>
        /// Why: saving null is a bug in the calling code. It must fail visibly, not replace
        /// the player's progress with nothing.
        /// </summary>
        [Test]
        public void SavingNull_ThrowsAndKeepsCurrentSave()
        {
            saveFile.Save("current");

            Assert.Throws<ArgumentNullException>(() => saveFile.Save(null));

            AssertLoads(saveFile, LoadResult.Ok, "current");
        }

        /// <summary>
        /// Why: the save shouldn't be readable in a text editor. This is less important than
        /// rejecting edits, because reading a save does no harm.
        /// </summary>
        [Test]
        public void SavedFile_DoesNotContainPlainText()
        {
            saveFile.Save("{\"coins\":100}");

            string content = Encoding.UTF8.GetString(File.ReadAllBytes(path));
            StringAssert.DoesNotContain("coins", content);
        }

        /// <summary>
        /// Why: a missing path or secret is a setup mistake. Failing at startup is easier to
        /// diagnose than failing at the first save.
        /// </summary>
        [Test]
        public void MissingPathOrSecret_Throws()
        {
            Assert.Throws<ArgumentException>(() => new SaveFile(null, Secret));
            Assert.Throws<ArgumentException>(() => new SaveFile("", Secret));
            Assert.Throws<ArgumentException>(() => new SaveFile(path, null));
            Assert.Throws<ArgumentException>(() => new SaveFile(path, ""));
        }

        private static void AssertLoads(ISaveStore store, LoadResult expectedResult, string expectedText)
        {
            LoadResult result = store.TryLoad(out string text);
            Assert.AreEqual(expectedResult, result);
            Assert.AreEqual(expectedText, text);
        }

        private static void ChangeLastByte(string file)
        {
            byte[] data = File.ReadAllBytes(file);
            data[data.Length - 1] ^= 1;
            File.WriteAllBytes(file, data);
        }
    }
}
