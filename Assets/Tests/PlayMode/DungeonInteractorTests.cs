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
    public class DungeonInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47920;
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

        private DungeonRelicEntry FirstRelicOnFloor(int floor, params ushort[] excludes)
        {
            for (int i = 0; i < _dungeon.RelicCount; i++)
            {
                DungeonRelicEntry entry = _dungeon.GetRelic(i);
                if (entry.Floor != floor || entry.Taken) continue;
                bool skip = false;
                if (excludes != null)
                {
                    for (int e = 0; e < excludes.Length; e++)
                    {
                        if (excludes[e] == entry.RelicId) { skip = true; break; }
                    }
                }
                if (!skip) return entry;
            }
            Assert.Fail("No available relic on floor " + floor);
            return default(DungeonRelicEntry);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_stationGo != null) UnityEngine.Object.Destroy(_stationGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            yield return null;
            yield return null;
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator RefreshPrompt_WritesToHud_AndClearsWhenLookingAway()
        {
            _hudGo = new GameObject("DungeonHud");
            _hud = _hudGo.AddComponent<DungeonHud>();
            yield return StartHost();
            StartRun();
            ReplaceStation<DungeonExitView>("TestExit");
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Exit, prompt.Kind);
            Assert.AreEqual("Exit to home: [E] Extract", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("Exit to home: [E] Extract", _hud.PromptText);
            Assert.IsTrue(_hud.IsPromptVisible);
            Assert.AreSame(_dungeon, _hud.BoundManager, "DungeonInteractor binds the DungeonHud to the active manager.");

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // turn away
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
        }

        [UnityTest]
        public IEnumerator NotInDungeon_ShowsNoPrompts()
        {
            yield return StartHost();
            ReplaceStation<DungeonExitView>("TestExit");
            FaceStation();
            yield return null;
            Assert.IsFalse(_dungeon.IsActive);
            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.IsFalse(_dungeon.IsActive);
        }

        [UnityTest]
        public IEnumerator Interact_Exit_ExtractsThroughServerAndPrompt()
        {
            yield return StartHost();
            StartRun();
            ReplaceStation<DungeonExitView>("TestExit");
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);
            Assert.AreEqual(DungeonActionResult.Ok, prompt.Status);
            Assert.AreEqual("Exit to home: [E] Extract", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => !_dungeon.IsActive, 3f);
            Assert.AreEqual(DungeonPlayerStatus.None, _dungeon.LocalPlayerStatus);
            yield return null;
            Assert.AreEqual(DungeonPromptKind.None, _interactor.RefreshPrompt().Kind);
            Assert.IsFalse(_interactor.CurrentPrompt.HasTarget);
            Assert.IsFalse(_interactor.TryInteract());
        }

        [UnityTest]
        public IEnumerator Interact_StairsDescendAscend_RoutesToManager()
        {
            yield return StartHost();
            StartRun();
            DungeonStairsView stairs = ReplaceStation<DungeonStairsView>("TestStairs");
            stairs.Configure(DungeonStairsDirection.Down);
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Stairs, prompt.Kind);
            Assert.AreEqual("Descend to Floor 2: [E]", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _dungeon.LocalFloor == 2, 3f);

            stairs.Configure(DungeonStairsDirection.Up);
            FaceStation();
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.AreEqual("Ascend to Floor 1: [E]", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _dungeon.LocalFloor == 1, 3f);

            stairs.Configure(DungeonStairsDirection.Up);
            FaceStation();
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonActionResult.AtTop, prompt.Status);
            Assert.AreEqual("Stairs: Already on Floor 1", prompt.Text);
            Assert.IsFalse(prompt.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(1, _dungeon.LocalFloor);

            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));
            Assert.AreEqual(5, _dungeon.LocalFloor);
            stairs.Configure(DungeonStairsDirection.Down);
            FaceStation();
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonActionResult.AtBottom, prompt.Status);
            Assert.AreEqual("Stairs: No deeper floor", prompt.Text);
            Assert.IsFalse(prompt.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(5, _dungeon.LocalFloor);
        }

        [UnityTest]
        public IEnumerator Interact_RelicPickup_PromptPickup_AndTooHeavy()
        {
            yield return StartHost();
            StartRun();
            DungeonRelicEntry first = FirstRelicOnFloor(1);
            DungeonRelicView relic = ReplaceStation<DungeonRelicView>("TestRelic");
            relic.Configure(first.RelicId, first.Floor);
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.Relic, prompt.Kind);
            Assert.AreEqual("Take relic (+30 special, 1.5 kg): [E]", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _inventory.RelicCount == 1 && _dungeon.IsRelicTaken(first.RelicId), 3f);
            Assert.AreEqual(30, _inventory.RelicValue);
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget, "A taken relic offers no prompt.");

            DungeonRelicEntry second = FirstRelicOnFloor(1, first.RelicId);
            DungeonRelicView relic2 = ReplaceStation<DungeonRelicView>("TestRelic2");
            relic2.Configure(second.RelicId, second.Floor);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 1.5 + 8 = 9.5 kg
            FaceStation();
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonActionResult.TooHeavy, prompt.Status);
            Assert.AreEqual("Relic: Too heavy (carry 11.0/10.0)", prompt.Text);
            Assert.IsFalse(prompt.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.IsFalse(_dungeon.IsRelicTaken(second.RelicId));
        }

        [UnityTest]
        public IEnumerator Interact_VendorSell_SellsRelicsForSpecialMoney()
        {
            yield return StartHost();
            StartRun();
            DungeonRelicEntry r1 = FirstRelicOnFloor(1);
            DungeonRelicEntry r2 = FirstRelicOnFloor(1, r1.RelicId);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(r1.RelicId, _hostId));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(r2.RelicId, _hostId));
            DungeonVendorStationView vendor = ReplaceStation<DungeonVendorStationView>("TestVendorSell");
            vendor.Configure(DungeonVendorKind.SellRelics);
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.VendorSell, prompt.Kind);
            Assert.AreEqual("Sell 2 relic(s): [E] +60 special", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _economy.SpecialMoney == 60, 3f);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(40, _economy.Money);
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonActionResult.NoRelics, prompt.Status);
            Assert.AreEqual("Sell relics: None carried", prompt.Text);
            Assert.IsFalse(prompt.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(60, _economy.SpecialMoney);
        }

        [UnityTest]
        public IEnumerator Window_ClickSellAndBuy_DungeonVendors_TradeThroughWindow()
        {
            yield return StartHost();
            StartRun();
            DungeonRelicEntry r1 = FirstRelicOnFloor(1);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(r1.RelicId, _hostId));
            DungeonVendorStationView vendor = ReplaceStation<DungeonVendorStationView>("TestVendorSell");
            vendor.Configure(DungeonVendorKind.SellRelics);
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonPromptKind.VendorSell, prompt.Kind);
            _interactor.OpenVendorShop(DungeonPromptKind.VendorSell, vendor);
            yield return null;
            ShopWindow window = _interactor.CurrentShopWindow;
            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual("Relic Appraiser", window.TitleText);
            Assert.AreEqual("Sell", window.GetRowButtonLabel(0));
            Assert.AreEqual(0, _economy.SpecialMoney, "Opening the window sells nothing yet.");
            Assert.AreEqual(1, _inventory.RelicCount);

            window.ClickRow(0);
            yield return WaitUntil(() => _economy.SpecialMoney > 0 && _inventory.RelicCount == 0, 3f);
            yield return null;
            int earned = _economy.SpecialMoney;
            Assert.AreEqual(40, _economy.Money, "Normal money is untouched by the relic vendor.");
            Assert.IsFalse(window.IsRowEnabled(0), "No relics left -> Sell button disabled.");
            Assert.IsTrue(window.InfoText.Contains("Special money: " + earned));

            vendor.Configure(DungeonVendorKind.Shop, ShopOfferKind.ManaPotion, "");
            FaceStation();
            yield return null;
            _interactor.RefreshPrompt();
            _interactor.OpenVendorShop(DungeonPromptKind.VendorShop, vendor);
            yield return null;
            Assert.AreEqual("Mana Potion", window.TitleText);
            Assert.AreEqual("Buy", window.GetRowButtonLabel(0));
            Assert.AreEqual(0, _inventory.ManaPotions, "Opening the stall window buys nothing yet.");

            window.ClickRow(0);
            yield return WaitUntil(() => _inventory.ManaPotions == 1, 3f);
            yield return null;
            Assert.AreEqual(earned - 10, _economy.SpecialMoney, "Dungeon stall takes special money only.");
            Assert.AreEqual(40, _economy.Money);
            window.ClickClose();
            yield return WaitUntil(() => !_interactor.IsShopOpen, 2f);
        }

        [UnityTest]
        public IEnumerator Interact_VendorShop_BuysWithSpecialMoney_AndShowsReasons()
        {
            yield return StartHost();
            StartRun();
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(50));
            DungeonVendorStationView vendor = ReplaceStation<DungeonVendorStationView>("TestVendorShop");
            vendor.Configure(DungeonVendorKind.Shop, ShopOfferKind.Gear, "storm_staff");
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.VendorShop, prompt.Kind);
            Assert.AreEqual("Storm Staff (Legendary): [E] Buy (30 special) 8.0 kg", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _inventory.HasItem("storm_staff"), 3f);
            Assert.AreEqual(20, _economy.SpecialMoney);
            Assert.AreEqual(40, _economy.Money, "Normal money is untouched.");
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonActionResult.AlreadyOwned, prompt.Status);
            Assert.AreEqual("Storm Staff: Already owned", prompt.Text);
            Assert.IsFalse(prompt.IsActionable);
            Assert.IsFalse(_interactor.TryInteract());

            vendor.Configure(DungeonVendorKind.Shop, ShopOfferKind.Gear, "mana_root_ring");
            FaceStation();
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(DungeonActionResult.InsufficientFunds, prompt.Status);
            Assert.AreEqual("Mana Root Ring: Not enough special money (need 45)", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(20, _economy.SpecialMoney);
            Assert.IsFalse(_inventory.HasItem("mana_root_ring"));

            vendor.Configure(DungeonVendorKind.Shop, ShopOfferKind.ManaPotion, "");
            FaceStation();
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Mana potion: [E] Buy (10 special) 0.5 kg (+40 mana)", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            yield return WaitUntil(() => _inventory.ManaPotions == 1, 3f);
            Assert.AreEqual(10, _economy.SpecialMoney);
            Assert.AreEqual(40, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Interact_FinaleAltar_ShowsSealedPrompt_NotActionable()
        {
            yield return StartHost();
            StartRun();
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(_hostId));
            Assert.AreEqual(5, _dungeon.LocalFloor);
            ReplaceStation<DungeonFinaleAltarView>("TestAltar");
            FaceStation();
            yield return null;

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(DungeonPromptKind.FinaleAltar, prompt.Kind);
            Assert.AreEqual(DungeonActionResult.NotActive, prompt.Status);
            Assert.AreEqual("The royal altar is silent.", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(5, _dungeon.LocalFloor);
            Assert.IsTrue(_dungeon.IsActive);
        }

        [UnityTest]
        public IEnumerator CursorUnlock_Esc_ClearsPrompt_AndBlocksKeys()
        {
            yield return StartHost();
            StartRun();
            ReplaceStation<DungeonExitView>("TestExit");
            FaceStation();
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable, 3f);

            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(_fpc.IsCursorLocked, "Esc unlocks the cursor.");

            DungeonPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);

            Press(_keyboard.eKey);
            yield return null;
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsTrue(_dungeon.IsActive, "E must not extract while the cursor is unlocked.");
            Assert.AreEqual(DungeonPlayerStatus.InDungeon, _dungeon.LocalPlayerStatus);

            Press(_mouse.leftButton);
            yield return null;
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.IsTrue(_fpc.IsCursorLocked, "Left click re-locks the cursor.");
            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
        }
    }
}

