namespace GG.Unity.Persistence
{
    public interface ISaveStore
    {
        /// <summary>Replaces the current save. Throws if it can't be written.</summary>
        void Save(string text);

        /// <summary>
        /// Text is set for <see cref="LoadResult.Ok"/> and <see cref="LoadResult.Recovered"/>,
        /// and null otherwise.
        /// </summary>
        LoadResult TryLoad(out string text);
    }
}
