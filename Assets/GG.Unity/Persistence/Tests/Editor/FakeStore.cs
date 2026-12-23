/*Claude written tests*/

using System.IO;

namespace GG.Unity.Persistence.Tests
{
    /// <summary>Keeps the save in memory, so tests can inspect it and simulate failures.</summary>
    internal sealed class FakeStore : ISaveStore
    {
        public string Text;
        public int SaveCount;
        public bool StorageIsFull;
        public LoadResult ResultWhenPresent = LoadResult.Ok;

        public void Save(string text)
        {
            if (StorageIsFull) throw new IOException("Storage is full");
            Text = text;
            SaveCount++;
        }

        public LoadResult TryLoad(out string text)
        {
            text = Text;
            return text == null ? LoadResult.NotFound : ResultWhenPresent;
        }
    }
}
