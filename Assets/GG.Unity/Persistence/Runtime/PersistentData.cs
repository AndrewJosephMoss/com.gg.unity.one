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
        /// </summary>
        public PersistentData(ISaveStore store, Action<T> migrate = null)
        {
            if (store == null)
            {
                throw new ArgumentNullException(nameof(store));
            }
            this.store = store;

            LoadResult = store.TryLoad(out string json);
            if (json == null)
            {
                document = new SaveDocument<T>
                {
                    Metadata = new SaveMetadata(),
                    Data = new T()
                };
            }
            else
            {
                document = SaveDocument.FromJson<T>(json);

                // After a recovery this stays null, so the next save repairs the main file.
                if (LoadResult == LoadResult.Ok)
                {
                    lastSavedJson = json;
                }

                if (migrate != null)
                {
                    migrate(document.Data);
                }
            }

            AutoSaver.Add(this);
        }

        public event Action Changed;

        /// <summary>The current data. Change it through <see cref="Update"/>. Direct changes are
        /// only saved by the next save, and don't raise <see cref="Changed"/>.</summary>
        public T Data { get { return document.Data; } }

        public SaveMetadata Metadata { get { return document.Metadata; } }

        public LoadResult LoadResult { get; private set; }

        public bool AutoSave
        {
            get { return autoSave; }
            set
            {
                bool turnedOn = value && !autoSave;
                autoSave = value;
                if (turnedOn)
                {
                    SaveAutomatically();
                }
            }
        }

        /// <summary>
        /// Changes the data, then saves it unless saving is suppressed here or by
        /// <see cref="AutoSave"/>. Make related changes in one call so they're saved together.
        /// </summary>
        public void Update(Action<T> change, bool autoSave = true)
        {
            if (change == null)
            {
                throw new ArgumentNullException(nameof(change));
            }
            ThrowIfClosed();

            change(document.Data);

            if (autoSave && AutoSave)
            {
                SaveAutomatically();
            }
            Changed?.Invoke();
        }

        /// <summary>
        /// Calls onChanged after an update that changed the selected value, until disposed.
        /// For collections, select a count or an entry: the collection object stays the same.
        /// </summary>
        public IDisposable Watch<TValue>(Func<T, TValue> select, Action<TValue> onChanged)
        {
            if (select == null)
            {
                throw new ArgumentNullException(nameof(select));
            }
            if (onChanged == null)
            {
                throw new ArgumentNullException(nameof(onChanged));
            }
            ThrowIfClosed();

            var subscription = new Subscription();
            TValue last = select(document.Data);

            Action check = () =>
            {
                if (subscription.IsDisposed)
                {
                    return;
                }

                TValue current = select(document.Data);
                if (EqualityComparer<TValue>.Default.Equals(current, last))
                {
                    return;
                }

                last = current; // Before the call, because onChanged may update the data again.
                onChanged(current);
            };

            Changed += check;
            subscription.OnDispose = () => Changed -= check;
            return subscription;
        }

        public void Save()
        {
            ThrowIfClosed();
            Write();
        }

        public void Reset()
        {
            ThrowIfClosed();
            document.Data = new T();
            SaveAutomatically();
            Changed?.Invoke();
        }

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

        private void SaveAutomatically()
        {
            if (closed)
            {
                return;
            }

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
            if (SaveDocument.ToJson(document) == lastSavedJson)
            {
                return;
            }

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

        private void ThrowIfClosed()
        {
            if (closed)
            {
                throw new ObjectDisposedException(GetType().Name, "This save has been closed.");
            }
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
