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
    public class CombatInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47947;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private GameObject _stationGo;
        private GameObject _floorGo;
        private GameObject _hudGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private DungeonManager _dungeon;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private DungeonInteractor _interactor;
        private FirstPersonController _fpc;
        private DungeonHud _hud;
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
            _hudGo = new GameObject("DungeonHud");
            _hud = _hudGo.AddComponent<DungeonHud>();
            yield return null;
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

        private void ClearStation()
        {
            if (_stationGo != null)
            {
                UnityEngine.Object.Destroy(_stationGo);
                _stationGo = null;
            }
        }

        private T ReplaceStation<T>(string name) where T : Component
        {
            ClearStation();
            var go = new GameObject(name);
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.8f, 0f);
            box.size = new Vector3(1.4f, 1.6f, 1.4f);
            _stationGo = go;
            Physics.SyncTransforms();
            return go.AddComponent<T>();
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            ClearStation();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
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
        public IEnumerator Interact_PartPickup_PromptWeightAndPickup()
        {
            yield return StartHost();
            StartRun();
            DungeonPartView part = ReplaceStation<DungeonPartView>("TestPart");
            int dropId = _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 2, 1, Vector3.zero);
            Assert.AreEqual(0, dropId);
            part.Configure(dropId, MonsterPartKind.ManaSlimeGel, 2);
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Part, prompt.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, prompt.Status);
            Assert.AreEqual("Take Mana Slime Gel x2 (1.0 kg): [E]", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _inventory.MonsterPartCount == 2, 3f);
            Assert.AreEqual(1.0f, _inventory.Weight, 0.0001f);
            DungeonPrompt afterTaken = _interactor.RefreshPrompt();
            Assert.IsFalse(afterTaken.HasTarget);
            Assert.IsFalse(afterTaken.IsActionable);

            _inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 6);
            Assert.AreEqual(10f, _inventory.Weight, 0.0001f);
            int heavyDrop = _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 1, 1, Vector3.zero);
            part.Configure(heavyDrop, MonsterPartKind.ManaSlimeGel, 1);
            yield return null;
            DungeonPrompt heavy = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPromptKind.Part, heavy.Kind);
            Assert.AreEqual(DungeonActionResult.TooHeavy, heavy.Status);
            Assert.AreEqual("Monster part: Too heavy (carry 10.5/10.0)", heavy.Text);
            Assert.IsFalse(heavy.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(8, _inventory.MonsterPartCount);
        }

        [UnityTest]
        public IEnumerator Interact_BodyAndExit_ReviveFlow()
        {
            yield return StartHost();
            StartRun();
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(8UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));

            DungeonBodyView body = ReplaceStation<DungeonBodyView>("TestBody");
            body.ConfigureOwner(7UL);
            FaceStation();
            yield return null;
            yield return null;
            DungeonPrompt carry = _interactor.RefreshPrompt();
            Assert.IsTrue(carry.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Body, carry.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, carry.Status);
            Assert.AreEqual("Carry Player 2's body: [E]", carry.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _dungeon.IsCarryingBody(_hostId), 3f);
            yield return null;
            Assert.IsFalse(_interactor.RefreshPrompt().HasTarget, "Carried bodies close their pickup collider.");

            ReplaceStation<DungeonExitView>("TestExit");
            FaceStation();
            yield return null;
            DungeonPrompt revive = _interactor.RefreshPrompt();
            Assert.IsTrue(revive.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Revive, revive.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, revive.Status);
            Assert.AreEqual("Revive Player 2 at the shrine: [E]", revive.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() =>
            {
                _dungeon.TryGetPlayer(7UL, out DungeonPlayerEntry e);
                return e.Status == DungeonPlayerStatus.InDungeon;
            }, 3f);

            DungeonPrompt exit = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPromptKind.Exit, exit.Kind);
            Assert.AreEqual("Exit to home: [E] Extract", exit.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _dungeon.LocalPlayerStatus == DungeonPlayerStatus.Extracted, 3f);
            Assert.IsTrue(_dungeon.IsActive, "Synthetic player 8 is still alive in the dungeon.");
        }

        [UnityTest]
        public IEnumerator Interact_DropBody_WithE_ContextRules()
        {
            yield return StartHost();
            StartRun();
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(8UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(7UL, _hostId));
            yield return null;

            // 1) Aiming at nothing while carrying: pressing E drops the carried body.
            ClearStation();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f);
            yield return null;
            Assert.IsTrue(_dungeon.IsCarryingBody(_hostId));
            Assert.IsFalse(_interactor.RefreshPrompt().HasTarget);
            Press(_keyboard.eKey);
            yield return null;
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            yield return WaitUntil(() => !_dungeon.IsCarryingBody(_hostId), 2f);
            Assert.IsTrue(_dungeon.TryGetPlayer(7UL, out DungeonPlayerEntry dropped));
            Assert.AreEqual(DungeonPlayerStatus.Body, dropped.Status);
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, dropped.CarrierClientId);
            Assert.AreEqual((byte)1, dropped.Floor);

            // 2) Aiming at an actionable part pickup while carrying: E picks the part and keeps the body.
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(7UL, _hostId));
            DungeonPartView part = ReplaceStation<DungeonPartView>("TestPart");
            int dropId = _dungeon.ServerAddPartDrop(MonsterPartKind.ManaSlimeGel, 1, 1, Vector3.zero);
            part.Configure(dropId, MonsterPartKind.ManaSlimeGel, 1);
            FaceStation();
            yield return null;
            DungeonPrompt partPrompt = _interactor.RefreshPrompt();
            Assert.IsTrue(partPrompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Part, partPrompt.Kind);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _inventory.MonsterPartCount == 1, 2f);
            Assert.IsTrue(_dungeon.IsCarryingBody(_hostId), "Interacting with a part keeps the carried body.");
            yield return null;

            // 3) Aiming at a non-actionable interactable (too-heavy part): E does nothing (no drop).
            _inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 6);
            int heavyDrop = _dungeon.ServerAddPartDrop(MonsterPartKind.WardenCrownShard, 1, 1, Vector3.zero);
            part.Configure(heavyDrop, MonsterPartKind.WardenCrownShard, 1);
            FaceStation();
            yield return null;
            DungeonPrompt heavy = _interactor.RefreshPrompt();
            Assert.IsTrue(heavy.HasTarget);
            Assert.IsFalse(heavy.IsActionable);
            Assert.AreEqual(DungeonActionResult.TooHeavy, heavy.Status);
            Assert.IsFalse(_interactor.TryInteract());
            Press(_keyboard.eKey);
            yield return null;
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            yield return null;
            Assert.IsTrue(_dungeon.IsCarryingBody(_hostId), "A non-actionable target must not drop the body.");
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(6, _inventory.CountOfPart(MonsterPartKind.WardenCrownShard), "The too-heavy shard was not picked up.");

            // 4) Aiming at the Exit on floor 1 while carrying: E revives the carried body (no drop).
            ReplaceStation<DungeonExitView>("TestExit");
            FaceStation();
            yield return null;
            DungeonPrompt revive = _interactor.RefreshPrompt();
            Assert.IsTrue(revive.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Revive, revive.Kind);
            Press(_keyboard.eKey);
            yield return null;
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            yield return WaitUntil(() =>
            {
                _dungeon.TryGetPlayer(7UL, out DungeonPlayerEntry e);
                return e.Status == DungeonPlayerStatus.InDungeon;
            }, 3f);
            Assert.IsFalse(_dungeon.IsCarryingBody(_hostId));
            Assert.AreEqual((byte)1, _dungeon.GetPlayer(1).Floor);
            Assert.AreEqual(DungeonPlayerEntry.NoCarrier, _dungeon.GetPlayer(1).CarrierClientId);
        }

        [UnityTest]
        public IEnumerator Interact_Altar_AfterBossDefeated_ShowsRoyalBladePrompt_AndClaims()
        {
            yield return StartHost();
            StartRun();
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));
            }

            Assert.AreEqual(5, _dungeon.LocalFloor);
            ReplaceStation<DungeonFinaleAltarView>("TestAltar");
            FaceStation();
            yield return null;

            DungeonPrompt sealedPrompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, sealedPrompt.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, sealedPrompt.Status);
            Assert.AreEqual("The royal altar is silent.", sealedPrompt.Text);
            Assert.IsFalse(sealedPrompt.IsActionable);

            Assert.IsTrue(_dungeon.ServerMarkBossDefeated());
            DungeonPrompt awake = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, awake.Kind);
            Assert.AreEqual(DungeonActionResult.Ok, awake.Status);
            Assert.AreEqual("Take the royal blade: [E]", awake.Text);
            Assert.IsTrue(awake.IsActionable);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(GameEnding.RoyalBlade, _dungeon.Ending);
            Assert.AreEqual(_hostId, _dungeon.EndingHolderClientId);
            Assert.AreEqual(DungeonActionResult.EndingAlreadyClaimed, _dungeon.ServerClaimRoyalBlade(_hostId));
            Assert.AreEqual(5, _dungeon.LocalFloor);
            Assert.IsTrue(_dungeon.IsActive);
        }
    }
}
