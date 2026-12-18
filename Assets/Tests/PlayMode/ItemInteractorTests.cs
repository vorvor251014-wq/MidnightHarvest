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
    public class ItemInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47914;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _stationGo;
        private GameObject _floorGo;
        private GameObject _obstacleGo;
        private GameObject _hudGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private ItemInteractor _interactor;
        private ItemShopView _station;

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

        private void StartHost(int startingMoney = 40)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _stationGo = new GameObject("TestItemStation");
            _stationGo.transform.position = Vector3.zero;
            BoxCollider stationCollider = _stationGo.AddComponent<BoxCollider>();
            stationCollider.center = new Vector3(0f, 0.8f, 0f);
            stationCollider.size = new Vector3(1.4f, 1.6f, 1.4f);
            _station = _stationGo.AddComponent<ItemShopView>();
            _station.Configure(ShopOfferKind.Gear, "water_sprayer");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _interactor = null;
            _inventory = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _interactor == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _interactor = _player.GetComponent<ItemInteractor>();
                    _inventory = _player.GetComponent<PlayerInventory>();
                }
                if (_player == null || _interactor == null || _inventory == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_interactor, "ItemInteractor missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            Assert.IsTrue(_interactor.IsOwner);
            yield return WaitUntil(() => _interactor.CursorAllowsInteraction, 3f);
            yield return WaitUntil(() => _inventory.IsSpawned, 3f);
        }

        private void PlacePlayer(Vector3 position, float yaw, float pitch)
        {
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_stationGo != null) UnityEngine.Object.Destroy(_stationGo);
            if (_obstacleGo != null) UnityEngine.Object.Destroy(_obstacleGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(leftover.gameObject);
            }
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_NoTarget_ReturnsNone()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // facing +Z, away from the station at the origin
            yield return null;
            ShopPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual("", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(40, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Interact_GearStation_BuysItem_ThroughCameraRaycast()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.Gear, "storm_staff");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f); // look down at the station
            yield return null;

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget, "Camera raycast must hit the station collider.");
            Assert.AreEqual(ShopOfferKind.Gear, prompt.OfferKind);
            Assert.AreEqual("storm_staff", prompt.ItemId);
            Assert.AreEqual(ItemActionResult.Ok, prompt.Status);
            Assert.AreEqual("Storm Staff (Legendary): [E] Buy (30) 8.0 kg", prompt.Text);

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.IsTrue(_inventory.HasItem("storm_staff"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(ItemActionResult.AlreadyOwned, prompt.Status);
            Assert.AreEqual("Storm Staff: Already owned", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
        }

        [UnityTest]
        public IEnumerator PressE_LookingAtStation_OpensShopWindow_AndBuyButtonBuysPotion_EAgainCloses()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.OfferKind == ShopOfferKind.ManaPotion, 3f);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => _interactor.IsShopOpen && _interactor.CurrentShopWindow != null && _interactor.CurrentShopWindow.IsOpen, 3f);
            Release(_keyboard.eKey);
            yield return null;
            ShopWindow window = _interactor.CurrentShopWindow;
            FirstPersonController fpc = _player.GetComponent<FirstPersonController>();
            Assert.AreEqual(0, _inventory.ManaPotions, "E only opens the trade window.");
            Assert.AreEqual(40, _economy.Money);
            Assert.IsFalse(fpc.IsCursorLocked, "Shop window unlocks the cursor.");
            Assert.IsTrue(fpc.IsInputBlocked, "Shop window blocks movement input.");
            Assert.AreEqual("Mana Potion", window.TitleText);
            Assert.AreEqual(1, window.RowCount);
            Assert.AreEqual("Buy", window.GetRowButtonLabel(0));
            Assert.IsTrue(window.IsRowEnabled(0));

            window.ClickRow(0);
            yield return WaitUntil(() => _inventory.ManaPotions == 1 && _economy.Money == 30, 3f);
            Assert.IsTrue(window.IsOpen, "Window stays open after buying.");
            Assert.AreEqual("Buy", window.GetRowButtonLabel(0));

            Press(_keyboard.eKey);
            yield return WaitUntil(() => !_interactor.IsShopOpen, 2f);
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsFalse(window.IsOpen, "Pressing E again closes the shop window.");
            Assert.IsFalse(fpc.IsInputBlocked, "Closing the shop restores player input.");
            Assert.IsTrue(fpc.IsCursorLocked, "Closing the shop relocks the cursor.");
        }

        [UnityTest]
        public IEnumerator Interact_PotionStation_ShowsInsufficientFundsAndOverweight()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 70, 8 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 60, 8.5 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 50, 9.0 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 40, 9.5 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 30, 10.0 kg
            Assert.AreEqual(4, _inventory.ManaPotions);

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            ShopPrompt heavy = _interactor.RefreshPrompt();
            Assert.IsTrue(heavy.HasTarget);
            Assert.IsFalse(heavy.IsActionable);
            Assert.AreEqual(ItemActionResult.Overweight, heavy.Status);
            Assert.AreEqual("Mana potion: Too heavy (carry 10.5/10.0)", heavy.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(4, _inventory.ManaPotions);
            Assert.AreEqual(30, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendMoney(25)); // money 5
            ShopPrompt poor = _interactor.EvaluatePrompt();
            Assert.IsTrue(poor.HasTarget);
            Assert.IsFalse(poor.IsActionable);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, poor.Status);
            Assert.AreEqual("Mana potion: Not enough money (need 10)", poor.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(5, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Window_ClickBuy_BagUpgradeStation_BuysUpgradeThroughWindow()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.BagUpgrade, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            ShopPrompt bagPrompt = _interactor.RefreshPrompt();
            Assert.IsTrue(bagPrompt.IsActionable, "BagUpgrade station prompt must be actionable before opening the window.");

            _interactor.OpenShop(ShopOfferKind.BagUpgrade, "");
            yield return null;
            ShopWindow window = _interactor.CurrentShopWindow;
            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual("Bag Upgrade", window.TitleText);
            Assert.AreEqual("Buy", window.GetRowButtonLabel(0));
            Assert.IsTrue(window.GetRowLabel(0).Contains("Bag upgrade Lv 0 -> 1"));
            Assert.AreEqual(100, _economy.Money, "Opening the window buys nothing yet.");
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.IsTrue(window.IsRowEnabled(0), "Buy button must be enabled: " + window.GetRowLabel(0) + " | " + window.InfoText);

            window.ClickRow(0);
            yield return WaitUntil(() => _inventory.BagLevel == 1 && _economy.Money == 75, 3f);
            yield return null;
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.IsTrue(window.GetRowLabel(0).Contains("Lv 1 -> 2"), "Row label refreshes to the next bag level.");

            window.ClickRow(0); // level 2 (25)
            yield return WaitUntil(() => _inventory.BagLevel == 2 && _economy.Money == 50, 3f);
            yield return null;
            window.ClickRow(0); // level 3 (25) -> max level
            yield return WaitUntil(() => _inventory.BagLevel == 3 && _economy.Money == 25, 3f);
            yield return null;
            Assert.AreEqual(25f, _inventory.Capacity, 0.0001f);
            Assert.IsFalse(window.IsRowEnabled(0), "Max bag level -> Buy button disabled.");
            Assert.IsTrue(window.GetRowLabel(0).Contains("Max level"));
            window.ClickClose();
            yield return WaitUntil(() => !_interactor.IsShopOpen, 2f);
        }

        [UnityTest]
        public IEnumerator Interact_BagUpgradeStation_BuysUpgrade_ThenMaxLevel()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.BagUpgrade, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(ShopOfferKind.BagUpgrade, prompt.OfferKind);
            Assert.AreEqual("Bag upgrade Lv 0 -> 1: [E] Buy (25) (+5.0 kg)", prompt.Text);
            Assert.IsTrue(prompt.IsActionable);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(75, _economy.Money);

            Assert.IsTrue(_interactor.TryInteract()); // lvl 2 -> 50
            Assert.IsTrue(_interactor.TryInteract()); // lvl 3 -> 25
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(25f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(25, _economy.Money);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(ItemActionResult.MaxBagLevel, prompt.Status);
            Assert.AreEqual("Bag: Max level", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(25, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Interact_OutOfRange_ReturnsNone_AndRangeClamps()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 9f), 180f, 5f);
            yield return null;
            ShopPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "The station is ~9 m away, beyond the default 4 m range.");
            Assert.IsFalse(_interactor.TryInteract());

            _interactor.InteractRange = 11f;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(ShopOfferKind.Gear, prompt.OfferKind);
            _interactor.InteractRange = 1f;
            Assert.AreEqual(1f, _interactor.InteractRange, 0.0001f);
            _interactor.InteractRange = 0f;
            Assert.AreEqual(0.1f, _interactor.InteractRange, 0.0001f, "InteractRange clamps to a positive minimum.");
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_SkipsOwnCapsule_AndRespectsObstacles()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            Assert.IsNotNull(_player.GetComponent<CharacterController>());
            ShopPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget, "The local player's own CharacterController must never block the item raycast.");
            Assert.AreEqual(ShopOfferKind.Gear, prompt.OfferKind);

            _obstacleGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _obstacleGo.name = "TestObstacle";
            _obstacleGo.transform.position = new Vector3(0f, 0.8f, 1.5f);
            _obstacleGo.transform.localScale = new Vector3(2.5f, 2.5f, 0.5f);
            Physics.SyncTransforms();
            yield return null;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "A solid obstacle between the camera and the station blocks the prompt.");
            Assert.IsFalse(_interactor.TryInteract());
        }

        [UnityTest]
        public IEnumerator PressKeys_FUse_QCycle_GDrink_TDrop_WorkThroughInput()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, 3 kg, selected 0
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 35, 4.5 kg, selected 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0 -> Seeded
            yield return null;

            Press(_keyboard.fKey);
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Watered, 3f);
            Release(_keyboard.fKey);
            yield return null;
            Assert.That(_inventory.Mana, Is.InRange(78f, 90f), "Water Sprayer costs 20 mana.");

            Press(_keyboard.qKey);
            yield return WaitUntil(() => _inventory.SelectedIndex == 1, 3f);
            Release(_keyboard.qKey);
            yield return null;
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);

            Press(_keyboard.fKey);
            yield return null;
            yield return null;
            Release(_keyboard.fKey);
            yield return null;
            Assert.AreEqual(2, _inventory.ItemCount, "F on a passive item must not change the inventory.");
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);

            Press(_keyboard.qKey);
            yield return WaitUntil(() => _inventory.SelectedIndex == 0, 3f);
            Release(_keyboard.qKey);
            yield return null;
            Assert.AreEqual("water_sprayer", _inventory.SelectedItem.Id);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 25, potions 1
            yield return null;
            Press(_keyboard.gKey);
            yield return WaitUntil(() => _inventory.ManaPotions == 0, 3f);
            Release(_keyboard.gKey);
            yield return null;
            Assert.IsTrue(_inventory.Mana > 95f, "Potion restores 40 mana, clamped to 100.");

            Press(_keyboard.tKey);
            yield return WaitUntil(() => _inventory.ItemCount == 1, 3f);
            Release(_keyboard.tKey);
            yield return null;
            Assert.IsFalse(_inventory.HasItem("water_sprayer"));
            Assert.IsTrue(_inventory.HasItem("mana_root_ring"));
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);
            Assert.AreEqual(1.5f, _inventory.Weight, 0.0001f);
        }

        [UnityTest]
        public IEnumerator RefreshPrompt_WritesPromptToHud_AndClearsWhenLookingAway()
        {
            _hudGo = new GameObject("PlayerHud");
            PlayerHud hud = _hudGo.AddComponent<PlayerHud>();
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", hud.PromptText);
            Assert.IsTrue(hud.IsPromptVisible);
            Assert.AreSame(_inventory, hud.BoundInventory, "ItemInteractor binds the PlayerHud to the local inventory.");

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // turn away
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("", hud.PromptText);
            Assert.IsFalse(hud.IsPromptVisible);
        }

        [UnityTest]
        public IEnumerator CursorUnlock_Esc_ClearsPrompt_AndBlocksKeys()
        {
            StartHost(startingMoney: 100);
            yield return WaitForPlayer();
            _station.Configure(ShopOfferKind.ManaPotion, "");
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable, 3f);

            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(_player.GetComponent<FirstPersonController>().IsCursorLocked, "Esc unlocks the cursor.");

            ShopPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);

            Press(_keyboard.eKey);
            Press(_keyboard.gKey);
            Press(_keyboard.qKey);
            Press(_keyboard.fKey);
            Press(_keyboard.tKey);
            yield return null;
            yield return null;
            Release(_keyboard.eKey);
            Release(_keyboard.gKey);
            Release(_keyboard.qKey);
            Release(_keyboard.fKey);
            Release(_keyboard.tKey);
            yield return null;
            Assert.AreEqual(100, _economy.Money);
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.ManaPotions);

            Press(_mouse.leftButton);
            yield return null;
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.IsTrue(_player.GetComponent<FirstPersonController>().IsCursorLocked, "Left click re-locks the cursor.");
            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
        }
    }
}
