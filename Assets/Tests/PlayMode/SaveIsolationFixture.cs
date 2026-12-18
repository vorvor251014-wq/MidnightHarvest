using NUnit.Framework;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// PlayMode suite guard: every SaveManager created by a test scene gets a fresh in-memory store
    /// unless the test injected its own, so no test (including scene tests that start a host or a
    /// round) can read or overwrite the player's real save.json / profile.json.
    /// </summary>
    [SetUpFixture]
    public class SaveIsolationFixture
    {
        [OneTimeSetUp]
        public void InstallMemorySaveStores()
        {
            SaveManager.DefaultStoreFactory = () => new MemorySaveStore();
        }

        [OneTimeTearDown]
        public void RemoveMemorySaveStores()
        {
            SaveManager.DefaultStoreFactory = null;
        }
    }
}
