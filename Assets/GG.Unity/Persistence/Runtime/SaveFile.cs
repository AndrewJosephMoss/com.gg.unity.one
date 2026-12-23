using System;
using System.IO;
using GG.Unity.Obfuscation;

namespace GG.Unity.Persistence
{
    /// <summary>
    /// Stores text in a local file. Edited or corrupted files are rejected, and an
    /// interrupted save falls back to a complete copy.
    ///
    /// Uses up to three files: the save itself, ".tmp" (a save being written) and
    /// ".bak" (the previous save). Not thread-safe: use one instance per path, from one thread.
    /// </summary>
    public sealed class SaveFile : ISaveStore
    {
        private readonly string path;
        private readonly string tempPath;
        private readonly string backupPath;
        private readonly ProtectedTextCodec codec;

        /// <param name="path">Full path in an existing folder, e.g. under
        /// Application.persistentDataPath.</param>
        /// <param name="secret">Any long random string. Never change it after release:
        /// existing saves would stop loading.</param>
        public SaveFile(string path, string secret)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("Path is required", nameof(path));

            this.path = path;
            tempPath = path + ".tmp";
            backupPath = path + ".bak";
            codec = new ProtectedTextCodec(secret);
        }

        /// <summary>
        /// Throws IOException or UnauthorizedAccessException if the file can't be written,
        /// e.g. when storage is full. The previous save can still be loaded in that case.
        /// </summary>
        public void Save(string text)
        {
            byte[] data = codec.Encode(text);

            // An earlier save was interrupted just before its final step. Its temp file may be
            // the only copy, so finish that save instead of overwriting it.
            if (!File.Exists(path) && TryRead(tempPath, out _))
                File.Move(tempPath, path);

            // Write the new save completely before touching the current one.
            using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write))
            {
                stream.Write(data, 0, data.Length);
                stream.Flush(true);
            }

            // Swap it in. Between any two of these steps, at least one complete save exists
            // under a name that TryLoad checks.
            if (File.Exists(path))
            {
                File.Delete(backupPath);
                File.Move(path, backupPath);
            }
            File.Move(tempPath, path);
        }

        public LoadResult TryLoad(out string text)
        {
            if (TryRead(path, out text)) return LoadResult.Ok;

            // A complete temp file is newer than the backup, so try it first.
            if (TryRead(tempPath, out text)) return LoadResult.Recovered;
            if (TryRead(backupPath, out text)) return LoadResult.Recovered;

            return Exists ? LoadResult.Invalid : LoadResult.NotFound;
        }

        /// <summary>True if any file of this save exists, usable or not.</summary>
        public bool Exists
        {
            get { return File.Exists(path) || File.Exists(tempPath) || File.Exists(backupPath); }
        }

        /// <summary>
        /// Deletes the save and its other copies. The main file goes last, so if this is
        /// interrupted, the current save is still there rather than an older one.
        /// </summary>
        public void Delete()
        {
            File.Delete(backupPath);
            File.Delete(tempPath);
            File.Delete(path);
        }

        private bool TryRead(string file, out string text)
        {
            text = null;
            try
            {
                return File.Exists(file) && codec.TryDecode(File.ReadAllBytes(file), out text);
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
