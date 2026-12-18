using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Owner request A: keys 1 / 2 select the item shown in the left / right Hand slot
    /// (server-authoritative RequestSelectItem) and Left Click uses the selected usable item
    /// (RequestUseSelected) — falling back to the normal melee attack when the hand is empty or
    /// the selected item is not usable (passive / not enough mana).
    /// </summary>
    public class ItemCombatInputTests : InputTestFixture
    {
        private const ushort TestPort = 47977;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _floorGo;
        private GameObject _hudGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private FirstPersonController _fpc;
        private PlayerCombat _combat;
        private PlayerHud _hud;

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

        private void StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(farmPrefab);
            Assert.IsNotNull(economyPrefab);

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "InputTestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _hudGo = new GameObject("InputTestPlayerHud");
            _hud = _hudGo.AddComponent<PlayerHud>();

            _managerGo = new GameObject("InputTestNetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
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
            _economy.ConfigureServer(1000, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null || _combat == null || _fpc == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _inventory = _player.GetComponent<PlayerInventory>();
                    _combat = _player.GetComponent<PlayerCombat>();
                    _fpc = _player.GetComponent<FirstPersonController>();
                }

                if (_player == null || _inventory == null || _combat == null || _fpc == null) yield return null;
            }

            Assert.IsNotNull(_player);
            Assert.IsNotNull(_inventory);
            Assert.IsNotNull(_combat);
            Assert.IsNotNull(_fpc);
            yield return WaitUntil(() => _inventory.IsSpawned && _inventory.IsOwner, 3f);
            yield return WaitUntil(() => _fpc.IsCursorLocked && !_fpc.IsInputBlocked, 3f);
            yield return WaitUntil(() => _hud != null && _hud.BoundInventory == _inventory, 3f);
            yield return null;
        }

        private static SavePlayerDto Dto(List<string> items, int selectedIndex, float mana = 60f, int bagLevel = 2)
        {
            return new SavePlayerDto
            {
                Slot = 0,
                ItemIds = items,
                SelectedIndex = selectedIndex,
                Mana = mana,
                Stamina = 80f,
                ManaPotions = 0,
                BagLevel = bagLevel,
                Hp = CombatRules.MaxHp,
                RelicFloors = new List<int>(),
                Parts = new List<SavePartDto>(),
            };
        }

        private Transform HandSlot(int index)
        {
            return _hudGo.transform.Find(PlayerHud.CanvasName + "/" + PlayerHud.PanelName + "/" + PlayerHud.HandSlotsRootName + "/" + PlayerHud.HandSlotPrefix + index);
        }

        private Text HandName(int index)
        {
            Transform name = HandSlot(index).Find("Name");
            Assert.IsNotNull(name);
            return name.GetComponent<Text>();
        }

        [UnityTest]
        public IEnumerator KeysOneAndTwo_SelectHandSlotItems_OnServer_AndHighlightTheSelectedSlot()
        {
            StartHost();
            yield return WaitForPlayer();
            Assert.IsTrue(_inventory.ServerRestoreState(Dto(new List<string> { "water_sprayer", "storm_staff" }, 0)));
            yield return null;

            Assert.AreEqual("Water Sprayer", HandName(0).text, "Left slot shows the selected item.");
            Assert.AreEqual("Storm Staff", HandName(1).text, "Right slot shows the next item in [Q] order.");
            Color selectedColor = HandSlot(0).GetComponent<Image>().color;
            Color otherColor = HandSlot(1).GetComponent<Image>().color;
            Assert.Greater(selectedColor.r, otherColor.r + 0.15f, "The selected Hand slot is highlighted (gold) vs the other (gray).");

            // Key 2 selects the item shown in the right Hand slot (Storm Staff, index 1) on the server.
            Press(_keyboard.digit2Key);
            yield return WaitUntil(() => _inventory.SelectedIndex == 1 && _inventory.SelectedItem != null && _inventory.SelectedItem.Id == "storm_staff", 3f);
            Release(_keyboard.digit2Key);
            yield return null;
            Assert.AreEqual("Storm Staff", HandName(0).text, "Selected item moved to the left slot.");
            Assert.AreEqual("Water Sprayer", HandName(1).text, "With two items the other one is now the right slot.");
            Assert.Greater(HandSlot(0).GetComponent<Image>().color.r, HandSlot(1).GetComponent<Image>().color.r + 0.15f, "Highlight follows the selected slot.");

            // Key 2 again selects the right slot item again (toggles back to Water Sprayer with two items).
            Press(_keyboard.digit2Key);
            yield return WaitUntil(() => _inventory.SelectedIndex == 0 && _inventory.SelectedItem != null && _inventory.SelectedItem.Id == "water_sprayer", 3f);
            Release(_keyboard.digit2Key);
            yield return null;

            // Key 1 selects the left slot item (already the selected item) — stays selected, no error.
            Press(_keyboard.digit1Key);
            yield return null;
            yield return null;
            Release(_keyboard.digit1Key);
            yield return null;
            Assert.AreEqual(0, _inventory.SelectedIndex, "Key 1 keeps the left-hand (selected) item active.");
            Assert.AreEqual("Water Sprayer", _inventory.SelectedItem.DisplayName);
        }

        [UnityTest]
        public IEnumerator LeftClick_UsesSelectedUsableItem_OnServer_AndFallsBackToAttackWhenNotUsable()
        {
            StartHost();
            yield return WaitForPlayer();

            SaveFarmDto seedFarm = _farm.CaptureSave();
            seedFarm.SeedStock = 4;
            Assert.IsTrue(_farm.ServerRestoreState(seedFarm));
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor), "Sow plot 0.");
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);

            // Active item selected with enough mana -> Left Click uses it instead of attacking.
            Assert.IsTrue(_inventory.ServerRestoreState(Dto(new List<string> { "water_sprayer", "mana_root_ring" }, 0, 60f)));
            yield return null;
            Assert.IsTrue(_combat.LeftClickUsesSelectedItem(), "Water Sprayer is usable (active, mana 60 >= 20).");
            float manaBefore = _inventory.Mana;
            Press(_mouse.leftButton);
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Watered, 3f);
            Release(_mouse.leftButton);
            yield return null;
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage, "Left Click used the Water Sprayer on the server (plot 0 watered).");
            Assert.LessOrEqual(_inventory.Mana, manaBefore - 18f, "Server charged the Water Sprayer mana cost.");
            Assert.GreaterOrEqual(_inventory.Mana, manaBefore - 20f);

            // Passive item selected -> not usable -> Left Click falls back to the attack path (no item use).
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor), "Sow plot 1 for the negative checks.");
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage);
            _inventory.RequestSelectItem(1);
            yield return WaitUntil(() => _inventory.SelectedIndex == 1 && _inventory.SelectedItem != null && _inventory.SelectedItem.Id == "mana_root_ring", 3f);
            yield return null;
            Assert.IsFalse(_combat.LeftClickUsesSelectedItem(), "Passive gear is not usable by Left Click (falls back to melee).");
            Press(_mouse.leftButton);
            yield return null;
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage, "Passive item: Left Click did not use an item (no watering).");
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id, "Selection unchanged by the click.");

            // Active item selected but mana is insufficient -> not usable -> falls back to attack path.
            _inventory.RequestSelectItem(0);
            yield return WaitUntil(() => _inventory.SelectedIndex == 0 && _inventory.SelectedItem != null && _inventory.SelectedItem.Id == "water_sprayer", 3f);
            _inventory.ServerDrainMana(200f);
            yield return null;
            Assert.IsFalse(_combat.LeftClickUsesSelectedItem(), "Not enough mana -> Left Click falls back to melee.");
            Press(_mouse.leftButton);
            yield return null;
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage, "Insufficient mana: Left Click did not use the item.");

            // F still works as the keyboard fallback for using the selected usable item.
            Assert.IsTrue(_inventory.ServerRestoreState(Dto(new List<string> { "water_sprayer" }, 0, 80f)));
            yield return null;
            Press(_keyboard.fKey);
            yield return WaitUntil(() => _farm.GetPlot(1).Stage == FarmPlotStage.Watered, 3f);
            Release(_keyboard.fKey);
            yield return null;
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(1).Stage, "F key remains the fallback use action.");
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            foreach (InventoryWindow window in UnityEngine.Object.FindObjectsByType<InventoryWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (window != null) UnityEngine.Object.Destroy(window.gameObject);
            }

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
    }
}
