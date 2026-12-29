namespace GG.Unity.Persistence
{
    /// <summary>
    /// One slot's storage, for use with <see cref="SaveSlots"/>. <see cref="SaveFile"/> is the
    /// local one. Implement this to keep slots elsewhere, e.g. a SaveFile that also uploads.
    /// </summary>
    public interface ISlotStore : ISaveStore
    {
        /// <summary>True if something has been saved, even if it's now unusable.</summary>
        bool Exists { get; }

        /// <summary>Deletes the save for good. Does nothing if there is none.</summary>
        void Delete();
    }
}
