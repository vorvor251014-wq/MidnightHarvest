using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class EndingInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47953;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private GameObject _stationGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private DungeonManager _dungeon;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private DungeonInteractor _interactor;
        private FirstPersonController _fpc;
        private ulong _hostId;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(dungeonPrefab, "Missing Resources/Network/DungeonManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(2000f, 0.5f, 2000f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _dungeon = _dungeonGo.GetComponent<DungeonManager>();
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _interactor == null || _inventory == null || _fpc == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _interactor = _player.GetComponent<DungeonInteractor>();
                    _inventory = _player.GetComponent<PlayerInventory>();
                    _fpc = _player.GetComponent<FirstPersonController>();
                }
                if (_player == null || _interactor == null || _inventory == null || _fpc == null) yield return null;
            }
            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_interactor, "DungeonInteractor missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            Assert.IsTrue(_interactor.IsOwner);
            yield return WaitUntil(() => _interactor.CursorAllowsInteraction && _inventory.IsSpawned && _dungeon.BoundEconomy == _economy, 3f);
            _hostId = _manager.LocalClientId;
        }

        private void StartRun()
        {
            Assert.IsTrue(_dungeon.ServerStartRun(1, 777));
            _hostId = _manager.LocalClientId;
        }

        private void PlacePlayer(Vector3 position, float yaw, float pitch)
        {
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            Physics.SyncTransforms();
        }

        private void FaceStation()
        {
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
        }

        private void ReplaceStation<T>(string name) where T : Component
        {
            if (_stationGo != null)
            {
                UnityEngine.Object.Destroy(_stationGo);
            }

            var go = new GameObject(name);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.8f, 0f);
            box.size = new Vector3(1.4f, 1.6f, 1.4f);
            _stationGo = go;
            Physics.SyncTransforms();
            go.AddComponent<T>();
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_stationGo != null) UnityEngine.Object.Destroy(_stationGo);
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonAgent leftover in UnityEngine.Object.FindObjectsByType<DungeonAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Interact_Altar_ClaimedState_ShowsClaimedText_NotActionable()
        {
            yield return StartHost();
            StartRun();
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));
            ReplaceStation<DungeonFinaleAltarView>("TestAltar");
            FaceStation();
            yield return null;

            DungeonPrompt sealedPrompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, sealedPrompt.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, sealedPrompt.Status);
            Assert.AreEqual("The royal altar is silent.", sealedPrompt.Text);
            Assert.IsFalse(sealedPrompt.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());

            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerClaimRoyalBlade(_hostId));
            DungeonPrompt claimed = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, claimed.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, claimed.Status);
            Assert.AreEqual(EndingRules.EndingClaimedAltarText, claimed.Text);
            Assert.IsFalse(claimed.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PressE_OnAwakenedAltar_ClaimsRoyalBlade_ThroughInput()
        {
            yield return StartHost();
            StartRun();
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));
            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            ReplaceStation<DungeonFinaleAltarView>("TestAltar");
            FaceStation();
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.Kind == DungeonPromptKind.FinaleAltar, 3f);
            Assert.AreEqual("Take the royal blade: [E]", _interactor.CurrentPrompt.Text);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => _dungeon.Ending == GameEnding.RoyalBlade, 3f);
            Release(_keyboard.eKey);
            Assert.AreEqual(_hostId, _dungeon.EndingHolderClientId);
            yield return null;
        }
    }
}
