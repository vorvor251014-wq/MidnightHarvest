using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Proves the PlayMode suite guard (SaveIsolationFixture) is active: a SaveManager created
    /// without an explicit store gets an in-memory store instead of the real save folder.
    /// </summary>
    public class SaveIsolationGuardTests
    {
        [Test]
        public void SuiteFixture_DefaultSaveManagers_UseMemoryStore_NotRealFiles()
        {
            Assert.IsNotNull(SaveManager.DefaultStoreFactory, "SaveIsolationFixture must install the memory-store factory for the suite.");
            var go = new GameObject("GuardNetworkObject");
            go.SetActive(false);
            NetworkManager nm = go.AddComponent<NetworkManager>();
            UnityTransport transport = go.AddComponent<UnityTransport>();
            nm.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
            SaveManager save = go.AddComponent<SaveManager>();
            go.SetActive(true);
            try
            {
                Assert.IsNotNull(save.Store, "SaveManager resolves a store in Awake.");
                Assert.IsInstanceOf<MemorySaveStore>(save.Store,
                    "Inside PlayMode tests a default SaveManager must never point at the player's real save folder.");
            }
            finally
            {
                Object.Destroy(go);
            }
        }
    }
}
