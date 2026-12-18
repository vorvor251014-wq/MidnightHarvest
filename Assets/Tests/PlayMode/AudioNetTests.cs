using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class AudioNetTests
    {
        private const ushort TestPort = 47881;

        private GameObject _managerGo;
        private NetworkManager _nm;
        private GameObject _netGo;
        private AudioNet _net;
        private GameObject _audioGo;
        private AudioManager _audio;

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHostWithAudio()
        {
            AudioSettingsStore.ResetAll();
            GameObject prefab = Resources.Load<GameObject>("Network/AudioNet");
            Assert.IsNotNull(prefab, "Missing Resources/Network/AudioNet.prefab - run ChromaDemo/Audio/Rebuild AudioNet Prefab.");
            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            Assert.IsNotNull(prefab.GetComponent<AudioNet>());

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _nm = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _nm.NetworkConfig = new NetworkConfig();
            _nm.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _nm.AddNetworkPrefab(prefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _nm.SetSingleton();
            Assert.IsTrue(_nm.StartHost());

            _audioGo = new GameObject("AudioManagerTest");
            _audioGo.AddComponent<AudioListener>();
            _audio = _audioGo.AddComponent<AudioManager>();

            _netGo = Object.Instantiate(prefab);
            _net = _netGo.GetComponent<AudioNet>();
            _netGo.GetComponent<NetworkObject>().Spawn(true);
            yield return WaitUntil(() => _net.IsSpawned && AudioNet.Instance == _net, 3f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_nm != null && _nm.IsListening)
            {
                _nm.Shutdown();
            }

            if (_netGo != null)
            {
                Object.Destroy(_netGo);
            }

            if (_managerGo != null)
            {
                Object.Destroy(_managerGo);
            }

            if (_audioGo != null)
            {
                Object.Destroy(_audioGo);
            }

            yield return null;
            yield return null;
            if (AudioNet.Instance != null)
            {
                Object.Destroy(AudioNet.Instance.gameObject);
            }

            yield return null;
            AudioSettingsStore.ResetAll();
            ProceduralSynth.ClearCache();
        }

        [UnityTest]
        public IEnumerator PlayServer_BroadcastsOneShot_ThatHostClientReceivesAndPlays()
        {
            yield return StartHostWithAudio();

            Vector3 position = new Vector3(2f, 0f, 3f);
            Assert.IsTrue(AudioNet.PlayServer(SfxId.FarmSow, position, true));
            yield return null;

            Assert.AreEqual(1, _net.ReceivedCount);
            Assert.AreEqual(SfxId.FarmSow, _net.LastReceived);
            Assert.AreEqual(1, _audio.PlayCount, "The RPC handler must play the sound through the Sfx facade.");
            Assert.IsTrue(_audio.LastPlayUsed3D, "spatial3D = true must use the 3D pool.");
            Assert.AreEqual(SfxId.FarmSow, _audio.LastPlayedSfx);

            Assert.IsTrue(_net.ServerPlay(SfxId.UiClick, Vector3.zero, false));
            yield return null;
            Assert.AreEqual(2, _net.ReceivedCount);
            Assert.AreEqual(SfxId.UiClick, _net.LastReceived);
            Assert.IsFalse(_audio.LastPlayUsed3D, "spatial3D = false must use the 2D pool.");
        }

        [UnityTest]
        public IEnumerator ClientRpc_IgnoresNoneAndUnknownIds()
        {
            yield return StartHostWithAudio();

            Assert.IsTrue(AudioNet.PlayServer(SfxId.None, Vector3.zero, false));
            Assert.IsTrue(AudioNet.PlayServer((SfxId)999, Vector3.zero, false));
            yield return null;

            Assert.AreEqual(0, _net.ReceivedCount, "None / unknown SfxIds must be ignored by the RPC handler.");
            Assert.AreEqual(0, _audio.PlayCount);
        }

        [Test]
        public void PlayServer_ReturnsFalse_WhenNoAudioNetExists()
        {
            Assert.IsNull(AudioNet.Instance);
            Assert.IsFalse(AudioNet.PlayServer(SfxId.FarmSow, Vector3.zero));
        }

        [Test]
        public void IsForLocal_MatchesTargetOrEveryone()
        {
            Assert.IsTrue(AudioNet.IsForLocal(AudioNet.Everyone, 5UL));
            Assert.IsTrue(AudioNet.IsForLocal(5UL, 5UL));
            Assert.IsFalse(AudioNet.IsForLocal(6UL, 5UL));
        }

        [UnityTest]
        public IEnumerator PlayServerForClient_OnlyTheTargetClientPlaysLocally()
        {
            yield return StartHostWithAudio();

            // A different client id must be ignored on this client (nothing counted, nothing played).
            Assert.IsTrue(AudioNet.PlayServerForClient(424242UL, SfxId.UiClick));
            yield return null;
            Assert.AreEqual(0, _net.ReceivedCount, "Targeted playback for another client must not play here.");
            Assert.AreEqual(0, _audio.PlayCount);

            // The local client id plays locally, 2D by default.
            Assert.IsTrue(AudioNet.PlayServerForClient(_nm.LocalClientId, SfxId.DngStairsDescend));
            yield return null;
            Assert.AreEqual(1, _net.ReceivedCount);
            Assert.AreEqual(SfxId.DngStairsDescend, _net.LastReceived);
            Assert.AreEqual(1, _audio.PlayCount);
            Assert.AreEqual(SfxId.DngStairsDescend, _audio.LastPlayedSfx);
            Assert.IsFalse(_audio.LastPlayUsed3D, "Targeted personal feedback defaults to 2D.");

            // Instance variant behaves the same.
            Assert.IsTrue(_net.ServerPlayForClient(_nm.LocalClientId, SfxId.DngRelicPickup));
            yield return null;
            Assert.AreEqual(2, _net.ReceivedCount);
            Assert.AreEqual(SfxId.DngRelicPickup, _net.LastReceived);
        }
    }
}
