namespace GG.Unity.Persistence
{
    public enum LoadResult
    {
        /// <summary>The save loaded normally.</summary>
        Ok,

        /// <summary>The main save was missing or unusable, so another valid copy was loaded.
        /// It may be slightly older.</summary>
        Recovered,

        /// <summary>There is no save. Normal on first launch.</summary>
        NotFound,

        /// <summary>Files exist, but none could be read and validated. They may be edited or
        /// corrupted, and there is no way to tell which.</summary>
        Invalid
    }
}
