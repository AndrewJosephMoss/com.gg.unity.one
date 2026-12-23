using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace GG.Unity.Persistence
{
    /// <summary>
    /// Holds a project's data, loads it when created, and saves it when it changes and when
    /// the app pauses or quits.
    ///
    /// T is a plain class with a parameterless constructor. Fields, properties, lists and
    /// dictionaries are supported. Unity types such as Vector3 are not; store their numbers.
    ///
    /// Use one instance per save, from the main thread, and keep it for as long as it's needed.
    /// </summary>
    public sealed class PersistentData<T> : IAutoSaved, IDisposable where T : class, new()
    {
        private readonly ISaveStore store;
        private readonly SaveDocument<T> document;

        private string lastSavedJson; // Null means the next save always writes.
        private bool autoSave = true;
        private bool closed;

        /// <summary>
        /// Loads the save, or starts with a new T if there is no usable one.
        ///
        /// Throws if the save is intact but doesn't fit T, e.g. because a field's type changed.
        /// Starting fresh would overwrite real progress because of a programming mistake.
        /// </summary>
        /// <param name="store">Where to save, e.g. a <see cref="SaveFile"/>.</param>
        /// <param name="migrate">Optional. Runs on loaded data, never on new data, so it can
        /// update what older versions of the app saved.</param>
        public PersistentData(ISaveStore store, Action<T> migrate = null)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            this.store = store;

            LoadResult = store.TryLoad(out string json);
            if (json == null)
            {
                document = new SaveDocument<T> { Metadata = new SaveMetadata(), Data = new T() };
            }
            else
            {
                document = SaveDocument.FromJson<T>(json);

                // After a recovery this stays null, so the next save repairs the main file.
                if (LoadResult == LoadResult.Ok) lastSavedJson = json;

                if (migrate != null) migrate(document.Data);
            }

            AutoSaver.Add(this);
        }

        /// <summary>Raised after <see cref="Update"/> and <see cref="Reset"/>.</summary>
        public event Action Changed;

        /// <summary>The current data. Change it through <see cref="Update"/>. Direct changes are
        /// only saved by the next save, and don't raise <see cref="Changed"/>.</summary>
        public T Data { get { return document.Data; } }

        /// <summary>Changes are saved along with the data, by the next save.</summary>
        public SaveMetadata Metadata { get { return document.Metadata; } }

        /// <summary>How loading went. Worth logging if it's Recovered or Invalid.</summary>
        public LoadResult LoadResult { get; private set; }

        /// <summary>
        /// Turn off while saving could cause a stutter, e.g. during a level. Turning it back on
        /// saves anything waiting. Pausing and quitting always save.
        /// </summary>
        public bool AutoSave
        {
            get { return autoSave; }
            set
            {
                bool turnedOn = value && !autoSave;
                autoSave = value;
                if (turnedOn) SaveAutomatically();
            }
        }

        /// <summary>
        /// Changes the data, then saves it unless saving is suppressed here or by
        /// <see cref="AutoSave"/>. Make related changes in one call so they're saved together.
        /// </summary>
        public void Update(Action<T> change, bool autoSave = true)
        {
            if (change == null) throw new ArgumentNullException(nameof(change));
            ThrowIfClosed();

            change(document.Data);

            if (autoSave && AutoSave) SaveAutomatically();
            RaiseChanged();
        }

        /// <summary>
        /// Calls onChanged after an update that changed the selected value, until disposed.
        /// For collections, select a count or an entry: the collection object stays the same.
        /// </summary>
        public IDisposable Watch<TValue>(Func<T, TValue> select, Action<TValue> onChanged)
        {
            if (select == null) throw new ArgumentNullException(nameof(select));
            if (onChanged == null) throw new ArgumentNullException(nameof(onChanged));
            ThrowIfClosed();

            var subscription = new Subscription();
            TValue last = select(document.Data);

            Action check = () =>
            {
                // Removing a handler doesn't affect an event that is already being raised.
                if (subscription.IsDisposed) return;

                TValue current = select(document.Data);
                if (EqualityComparer<TValue>.Default.Equals(current, last)) return;

                last = current; // Before the call, because onChanged may update the data again.
                onChanged(current);
            };

            Changed += check;
            subscription.OnDispose = () => Changed -= check;
            return subscription;
        }

        /// <summary>
        /// Saves now if anything changed. Unlike automatic saves, throws IOException or
        /// UnauthorizedAccessException if that fails, e.g. when storage is full.
        /// </summary>
        public void Save()
        {
            ThrowIfClosed();
            Write();
        }

        /// <summary>Replaces the data with a new T and saves it. Keeps the metadata.</summary>
        public void Reset()
        {
            ThrowIfClosed();
            document.Data = new T();
            SaveAutomatically();
            RaiseChanged();
        }

        /// <summary>Saves one last time and stops automatic saving. The instance can't be
        /// changed or saved afterwards.</summary>
        public void Dispose()
        {
            SaveAutomatically();
            ((IAutoSaved)this).CloseWithoutSaving();
        }

        void IAutoSaved.SaveAutomatically()
        {
            SaveAutomatically();
        }

        void IAutoSaved.CloseWithoutSaving()
        {
            closed = true;
            AutoSaver.Remove(this);
        }

        // Never throws: a failed automatic save must not break the game code that caused it.
        // The changes stay in memory, and the next save tries again.
        private void SaveAutomatically()
        {
            if (closed) return;
            try
            {
                Write();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Automatic save failed and will be retried at the next save. " + e);
            }
            catch (Exception e)
            {
                Debug.LogException(e); // A bug, e.g. a type that can't be converted to JSON.
            }
        }

        private void Write()
        {
            // Compared before updating the save time, which would make every save look changed.
            if (SaveDocument.ToJson(document) == lastSavedJson) return;

            DateTime? previousTime = Metadata.SavedAtUtc;
            Metadata.SavedAtUtc = DateTime.UtcNow;
            try
            {
                string json = SaveDocument.ToJson(document);
                store.Save(json);
                lastSavedJson = json;
            }
            catch
            {
                Metadata.SavedAtUtc = previousTime;
                throw;
            }
        }

        private void RaiseChanged()
        {
            Action handler = Changed;
            if (handler != null) handler();
        }

        private void ThrowIfClosed()
        {
            if (closed) throw new ObjectDisposedException(GetType().Name, "This save has been closed.");
        }

        private sealed class Subscription : IDisposable
        {
            public Action OnDispose;
            public bool IsDisposed { get; private set; }

            public void Dispose()
            {
                IsDisposed = true;
                OnDispose();
            }
        }
    }
}
