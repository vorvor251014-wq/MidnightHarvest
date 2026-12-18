using System;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace ChromaDemo.Tests
{
    public class SaveStoreTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "mh-save-tests-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [Test]
        public void FileStore_WriteThenRead_RoundTrips_AndCreatesNestedFolder()
        {
            string nested = Path.Combine(_root, "a", "b");
            var store = new FileSaveStore(nested);
            Assert.IsFalse(store.TryRead("save.json", out string _));
            Assert.IsFalse(store.Exists("save.json"));

            Assert.IsTrue(store.Write("save.json", "A"));
            string main = Path.Combine(nested, "save.json");
            Assert.IsTrue(File.Exists(main));
            Assert.IsFalse(File.Exists(main + ".bak"), "First write has no previous file to back up.");
            Assert.IsFalse(File.Exists(main + ".tmp"));
            Assert.IsTrue(store.TryRead("save.json", out string first));
            Assert.AreEqual("A", first);

            Assert.IsTrue(store.Write("save.json", "B"));
            Assert.IsTrue(store.TryRead("save.json", out string second));
            Assert.AreEqual("B", second);
            Assert.IsTrue(File.Exists(main + ".bak"));
            Assert.AreEqual("A", File.ReadAllText(main + ".bak"));
            Assert.IsFalse(File.Exists(main + ".tmp"));
        }

        [Test]
        public void FileStore_MissingMain_ReadFallsBackToBackup()
        {
            var store = new FileSaveStore(_root);
            Assert.IsTrue(store.Write("save.json", "A"));
            Assert.IsTrue(store.Write("save.json", "B"));
            File.Delete(Path.Combine(_root, "save.json"));

            Assert.IsTrue(store.Exists("save.json"));
            Assert.IsTrue(store.TryRead("save.json", out string text));
            Assert.AreEqual("A", text);
        }

        [Test]
        public void FileStore_Delete_RemovesMainBackupAndTemp()
        {
            var store = new FileSaveStore(_root);
            Assert.IsTrue(store.Write("save.json", "A"));
            Assert.IsTrue(store.Write("save.json", "B"));
            string main = Path.Combine(_root, "save.json");
            File.WriteAllText(main + ".tmp", "leftover");

            Assert.IsTrue(store.Delete("save.json"));
            Assert.IsFalse(File.Exists(main));
            Assert.IsFalse(File.Exists(main + ".bak"));
            Assert.IsFalse(File.Exists(main + ".tmp"));
            Assert.IsFalse(store.Exists("save.json"));
            Assert.IsFalse(store.TryRead("save.json", out string _));
            Assert.IsTrue(store.Delete("save.json"), "Deleting a missing file is a no-op success.");
        }

        [Test]
        public void FileStore_Delete_RemovesMainAndBackupEvenWhenTempIsLocked()
        {
            var store = new FileSaveStore(_root);
            Assert.IsTrue(store.Write("save.json", "A"));
            Assert.IsTrue(store.Write("save.json", "B"));
            string main = Path.Combine(_root, "save.json");
            string tmp = main + ".tmp";
            using (var locked = new FileStream(tmp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                bool result = store.Delete("save.json");
                Assert.IsFalse(result, "A locked temp file makes Delete report failure.");
            }

            Assert.IsFalse(File.Exists(main), "Main must be deleted even if the temp file is locked.");
            Assert.IsFalse(File.Exists(main + ".bak"), "Backup must be deleted even if the temp file is locked.");
            Assert.IsFalse(store.Exists("save.json"));
        }

        [Test]
        public void FileStore_InvalidNames_ReturnFalse_AndCreateDefaultRootIsUnderPersistentDataPath()
        {
            var store = new FileSaveStore(_root);
            Assert.IsFalse(store.Write(null, "x"));
            Assert.IsFalse(store.Write(string.Empty, "x"));
            Assert.IsFalse(store.TryRead(null, out string _));
            Assert.IsFalse(store.Exists(null));
            string root = FileSaveStore.CreateDefault().RootDirectory;
            Assert.AreEqual(Path.Combine(Application.persistentDataPath, SaveRules.FolderName), root);
            Assert.IsTrue(root.EndsWith("MidnightHarvest", StringComparison.Ordinal));
        }

        [Test]
        public void FileStore_CreateDefault_HonorsSaveDirectoryEnvVarOverride()
        {
            string previous = Environment.GetEnvironmentVariable(FileSaveStore.SaveDirectoryEnvVar);
            string isolated = Path.Combine(_root, "acceptance-isolated");
            try
            {
                Environment.SetEnvironmentVariable(FileSaveStore.SaveDirectoryEnvVar, isolated);
                string root = FileSaveStore.CreateDefault().RootDirectory;
                Assert.AreEqual(Path.Combine(isolated, SaveRules.FolderName), root, "MH_SAVE_DIR redirects the default save folder.");
            }
            finally
            {
                Environment.SetEnvironmentVariable(FileSaveStore.SaveDirectoryEnvVar, previous);
            }

            Assert.AreEqual(Path.Combine(Application.persistentDataPath, SaveRules.FolderName), FileSaveStore.CreateDefault().RootDirectory,
                "Without the env var the default root is the normal player save folder again.");
        }

        [Test]
        public void MemoryStore_WriteOverwriteReadExistsAndDelete()
        {
            var store = new MemorySaveStore();
            Assert.IsFalse(store.Write(null, "x"));
            Assert.IsFalse(store.Exists("save.json"));
            Assert.IsFalse(store.TryRead("save.json", out string _));

            Assert.IsTrue(store.Write("save.json", "A"));
            Assert.IsTrue(store.Write("save.json", "B"));
            Assert.IsTrue(store.Exists("save.json"));
            Assert.IsTrue(store.TryRead("save.json", out string text));
            Assert.AreEqual("B", text);

            Assert.IsTrue(store.Write("other.json", "X"));
            Assert.IsTrue(store.Delete("save.json"));
            Assert.IsFalse(store.Exists("save.json"));
            Assert.IsFalse(store.TryRead("save.json", out string _));
            Assert.IsTrue(store.TryRead("other.json", out string other));
            Assert.AreEqual("X", other);
            Assert.IsTrue(store.Write("save.json", "C"));
            Assert.IsTrue(store.TryRead("save.json", out string again));
            Assert.AreEqual("C", again);
        }
    }
}
