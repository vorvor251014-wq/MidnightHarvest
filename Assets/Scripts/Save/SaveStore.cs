using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Storage abstraction for the host-local save system (Plan 9). Implementations never throw:
    /// failed operations return false and a corrupt/missing main file falls back to nothing.
    /// </summary>
    public interface ISaveStore
    {
        bool TryRead(string name, out string content);

        bool Write(string name, string content);

        bool Delete(string name);

        bool Exists(string name);
    }

    /// <summary>
    /// Writes save files atomically: content goes to "&lt;name&gt;.tmp", then File.Replace/File.Move
    /// swaps it into place and keeps the previous version as "&lt;name&gt;.bak". Reads try the main
    /// file first and fall back to the backup.
    /// </summary>
    public sealed class FileSaveStore : ISaveStore
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        public FileSaveStore(string rootDirectory)
        {
            RootDirectory = rootDirectory ?? string.Empty;
        }

        public string RootDirectory { get; }

        /// <summary>Environment variable that redirects the default file store (manual 2-exe acceptance runs).</summary>
        public const string SaveDirectoryEnvVar = "MH_SAVE_DIR";

        public static FileSaveStore CreateDefault()
        {
            string overrideDir = null;
            try
            {
                overrideDir = Environment.GetEnvironmentVariable(SaveDirectoryEnvVar);
            }
            catch (Exception)
            {
                overrideDir = null;
            }

            if (!string.IsNullOrEmpty(overrideDir))
            {
                return new FileSaveStore(Path.Combine(overrideDir, SaveRules.FolderName));
            }

            return new FileSaveStore(Path.Combine(Application.persistentDataPath, SaveRules.FolderName));
        }

        public bool TryRead(string name, out string content)
        {
            content = null;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            string main = PathFor(name);
            if (File.Exists(main))
            {
                try
                {
                    content = File.ReadAllText(main);
                    return content != null;
                }
                catch (Exception)
                {
                    content = null;
                }
            }

            string backup = main + ".bak";
            if (File.Exists(backup))
            {
                try
                {
                    content = File.ReadAllText(backup);
                    return content != null;
                }
                catch (Exception)
                {
                    content = null;
                }
            }

            return false;
        }

        public bool Write(string name, string content)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            string main = PathFor(name);
            string tmp = main + ".tmp";
            string backup = main + ".bak";
            try
            {
                if (!string.IsNullOrEmpty(RootDirectory))
                {
                    Directory.CreateDirectory(RootDirectory);
                }

                File.WriteAllText(tmp, content ?? string.Empty, Utf8NoBom);
                if (File.Exists(main))
                {
                    File.Replace(tmp, main, backup);
                }
                else
                {
                    File.Move(tmp, main);
                }

                return true;
            }
            catch (Exception)
            {
                try
                {
                    if (File.Exists(tmp))
                    {
                        File.Delete(tmp);
                    }
                }
                catch (Exception)
                {
                    // Best effort cleanup only.
                }

                return false;
            }
        }

        public bool Delete(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            string main = PathFor(name);
            // Attempt every file even if one fails (e.g. a locked .tmp must never keep the run save alive).
            bool ok = TryDelete(main + ".tmp");
            ok = TryDelete(main) && ok;
            ok = TryDelete(main + ".bak") && ok;
            return ok;
        }

        public bool Exists(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            string main = PathFor(name);
            return File.Exists(main) || File.Exists(main + ".bak");
        }

        private string PathFor(string name)
        {
            return Path.Combine(RootDirectory, name);
        }

        private static bool TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }

    /// <summary>In-memory store for host tests (no disk access).</summary>
    public sealed class MemorySaveStore : ISaveStore
    {
        private readonly Dictionary<string, string> _main = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _backup = new Dictionary<string, string>(StringComparer.Ordinal);

        public bool TryRead(string name, out string content)
        {
            content = null;
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (_main.TryGetValue(name, out content))
            {
                return true;
            }

            return _backup.TryGetValue(name, out content);
        }

        public bool Write(string name, string content)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            if (_main.TryGetValue(name, out string previous))
            {
                _backup[name] = previous;
            }

            _main[name] = content ?? string.Empty;
            return true;
        }

        public bool Delete(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            _main.Remove(name);
            _backup.Remove(name);
            return true;
        }

        public bool Exists(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            return _main.ContainsKey(name) || _backup.ContainsKey(name);
        }
    }
}
