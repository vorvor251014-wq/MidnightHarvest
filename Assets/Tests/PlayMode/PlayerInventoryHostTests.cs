using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerInventoryHostTests
    {
        private const ushort TestPort = 47912;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private readonly List<GameObject> _extras = new List<GameObject>();
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private PlayerInventory _inventory;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(
            bool spawnFarm = true,
            int startingMoney = 40,
            float startingMana = ItemRules.MaxMana,
            float startingStamina = ItemRules.MaxStamina,
            int startingPotions = 0)
        {
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject inventoryPrefab = Resources.Load<GameObject>("Network/PlayerInventory");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(inventoryPrefab, "Missing Resources/Network/PlayerInventory.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(inventoryPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            if (spawnFarm)
            {
                _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
                _farm = _farmGo.GetComponent<FarmManager>();
                _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
                _farmGo.GetComponent<NetworkObject>().Spawn(true);
            }

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _inventory = SpawnInventory(Vector3.zero, startingMana, startingStamina, startingPotions, "PlayerInventory");
        }

        private PlayerInventory SpawnInventory(Vector3 position, float mana, float stamina, int potions, string name)
        {
            GameObject prefab = Resources.Load<GameObject>("Network/PlayerInventory");
            Assert.IsNotNull(prefab, "Missing Resources/Network/PlayerInventory.prefab");
            GameObject go = UnityEngine.Object.Instantiate(prefab);
            go.name = name;
            go.transform.position = position;
            PlayerInventory inventory = go.GetComponent<PlayerInventory>();
            inventory.ConfigureServer(mana, stamina, potions);
            go.GetComponent<NetworkObject>().Spawn(true);
            _extras.Add(go);
            return inventory;
        }

        private FarmPlotView CreatePlotView(int index, Vector3 position)
        {
            var go = new GameObject("TestPlotView_" + index);
            go.transform.position = position;
            FarmPlotView view = go.AddComponent<FarmPlotView>();
            view.Configure(index, null, null, null, null, null, null, null, null);
            _extras.Add(go);
            return view;
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            for (int i = 0; i < _extras.Count; i++)
            {
                if (_extras[i] != null) UnityEngine.Object.Destroy(_extras[i]);
            }
            _extras.Clear();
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
            yield return null;
        }

        [Test]
        public void Unspawned_RejectsCalls_AndExposesDefaults()
        {
            var go = new GameObject("UnspawnedInventory");
            PlayerInventory inv = go.AddComponent<PlayerInventory>();
            Assert.AreEqual(0, inv.ItemCount);
            Assert.AreEqual(-1, inv.SelectedIndex);
            Assert.IsNull(inv.SelectedItem);
            Assert.AreEqual("", inv.GetItemId(0));
            Assert.IsNull(inv.GetItem(0));
            Assert.IsFalse(inv.HasItem("storm_staff"));
            Assert.AreEqual(0f, inv.Weight, 0.0001f);
            Assert.AreEqual(10f, inv.Capacity, 0.0001f);
            Assert.AreEqual(0, inv.BagLevel);
            Assert.AreEqual(0f, inv.Mana, 0.0001f);
            Assert.AreEqual(100f, inv.MaxMana, 0.0001f);
            Assert.AreEqual(0f, inv.Stamina, 0.0001f);
            Assert.AreEqual(100f, inv.MaxStamina, 0.0001f);
            Assert.AreEqual(0, inv.ManaPotions);
            Assert.AreEqual(0f, inv.PassiveManaRegenBonus, 0.0001f);
            Assert.IsFalse(inv.CanSprint);
            Assert.IsFalse(inv.CanJump);
            Assert.IsFalse(inv.IsSprinting);
            Assert.IsNull(inv.BoundFarm);
            Assert.IsNull(inv.BoundEconomy);
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerCycleSelection());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerDropSelected());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerUseSelected());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerUseManaPotion());
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(ItemActionResult.NotServer, inv.ServerBuyWithSpecialMoney(ShopOfferKind.ManaPotion));
            Assert.IsFalse(inv.ServerApplyJump());
            Assert.IsFalse(inv.ServerSetSprinting(true));
            inv.ServerTick(1f);
            inv.RequestCycleSelection();
            inv.RequestDropSelected();
            inv.RequestUseSelected();
            inv.RequestUseManaPotion();
            inv.RequestBuy(ShopOfferKind.ManaPotion);
            inv.NotifySprinting(true);
            inv.NotifyJump();
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_Spawn_InitializesManaStaminaAndCapacity()
        {
            StartHost();
            yield return null;
            yield return null;
            Assert.AreEqual(100f, _inventory.Mana, 0.01f);
            Assert.AreEqual(100f, _inventory.Stamina, 0.01f);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(10f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.IsTrue(_inventory.CanSprint);
            Assert.IsTrue(_inventory.CanJump);
        }

        [UnityTest]
        public IEnumerator Host_BuyGear_DeductsMoney_AddsItem_AndBlocksDuplicate()
        {
            StartHost(startingMoney: 40);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.IsNotNull(_inventory.SelectedItem);
            Assert.AreEqual("storm_staff", _inventory.SelectedItem.Id);
            Assert.AreEqual("storm_staff", _inventory.GetItemId(0));
            Assert.IsTrue(_inventory.HasItem("storm_staff"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);

            Assert.AreEqual(ItemActionResult.AlreadyOwned, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(10, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(ItemActionResult.InvalidItem, _inventory.ServerBuy(ShopOfferKind.Gear, "missing"));
            Assert.AreEqual(ItemActionResult.InvalidItem, _inventory.ServerBuy(ShopOfferKind.Gear, ""));
            Assert.AreEqual(ItemActionResult.InvalidOffer, _inventory.ServerBuy(ShopOfferKind.None));
            Assert.AreEqual(ItemActionResult.InvalidOffer, _inventory.ServerBuy((ShopOfferKind)99));
            Assert.AreEqual(10, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_WeightLimit_BlocksOverweight_AndBagUpgradeRaisesCapacity()
        {
            StartHost(startingMoney: 120);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 120 - 30 = 90, 8 kg
            Assert.AreEqual(90, _economy.Money);
            Assert.AreEqual(ItemActionResult.Overweight, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 8 + 3 > 10
            Assert.AreEqual(90, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // 90 - 25 = 65, lvl 1
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(65, _economy.Money);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 65 - 20 = 45, 11 kg
            Assert.AreEqual(11f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual(45, _economy.Money);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 45 - 45 = 0, 12.5 kg
            Assert.AreEqual(12.5f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(3, _inventory.ItemCount);
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(0.5f, _inventory.PassiveManaRegenBonus, 0.0001f);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // lvl 2, 75
            Assert.AreEqual(2, _inventory.BagLevel);
            Assert.AreEqual(20f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // lvl 3, 50
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(25f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(ItemActionResult.MaxBagLevel, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(3, _inventory.BagLevel);
            Assert.AreEqual(50, _economy.Money, "A rejected bag upgrade must not spend money.");
        }

        [UnityTest]
        public IEnumerator Host_ManaRegen_AndPotionUse()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, 3 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 70, potions 1, 3.5 kg
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(3.5f, _inventory.Weight, 0.0001f);

            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0 -> Seeded
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);

            _inventory.ServerTick(1f);
            Assert.AreEqual(82f, _inventory.Mana, 0.0001f, "Mana regenerates at 2/s with no passive bonus.");

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseManaPotion());
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(ItemActionResult.NoPotion, _inventory.ServerUseManaPotion());
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(ItemActionResult.ManaFull, _inventory.ServerUseManaPotion());
            Assert.AreEqual(1, _inventory.ManaPotions, "A potion must not be consumed at full mana.");
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_UseSelected_RequiresActiveItem_AndSkipsEmptyTargets()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.AreEqual(ItemActionResult.NoSelection, _inventory.ServerUseSelected());
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, selected 0
            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f, "An empty farm costs no mana.");
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 35

            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected()); // sprayer waters plot 0
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection()); // selects ring
            Assert.AreEqual("mana_root_ring", _inventory.SelectedItem.Id);
            Assert.AreEqual(ItemActionResult.NotActive, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerDropSelected()); // drops ring, sprayer remains
            Assert.AreEqual("water_sprayer", _inventory.SelectedItem.Id);
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow plot 1
            Assert.IsTrue(_farm.ServerSetSeized(true));
            Assert.AreEqual(ItemActionResult.FarmClosed, _inventory.ServerUseSelected());
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage);
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_UseSelected_InsufficientMana_DoesNotChangePlots()
        {
            StartHost(startingMoney: 100, startingMana: 10f);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0
            Assert.AreEqual(ItemActionResult.NoMana, _inventory.ServerUseSelected());
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);
            Assert.That(_inventory.Mana, Is.InRange(10f, 10.2f), "No mana is spent on a rejected use (only one frame of regen).");
        }

        [UnityTest]
        public IEnumerator Host_StormStaff_HarvestsAllRipePlots_WithActorId()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow 1
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // water 1
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // sow 2 (stays Seeded)
            Assert.AreEqual(2, _farm.ServerStartNewDay());
            Assert.AreEqual(FarmPlotStage.Grown, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Grown, _farm.GetPlot(1).Stage);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(2).Stage);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 70, selected 0
            var harvests = new List<FarmHarvest>();
            _farm.Harvested += harvests.Add;

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(1).Stage);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(2).Stage, "Only ripe plots are harvested.");
            Assert.AreEqual(8, _farm.RiceStock);
            Assert.AreEqual(2, harvests.Count);
            Assert.AreEqual(0, harvests[0].PlotIndex);
            Assert.AreEqual(1, harvests[1].PlotIndex);
            Assert.AreEqual(actor, harvests[0].ActorClientId);
            Assert.AreEqual(actor, harvests[1].ActorClientId);
            Assert.AreEqual(4, harvests[0].Amount);

            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f, "Nothing left to harvest costs no mana.");
            Assert.AreEqual(8, _farm.RiceStock);
        }

        [UnityTest]
        public IEnumerator Host_WaterSprayer_WatersAllSeededPlots()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow 1
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(2, actor)); // sow 2

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(1).Stage);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(2).Stage);

            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_ManaRootRing_PulsesNearbySeededPlot_AndDrainsMana()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            CreatePlotView(0, new Vector3(3f, 0f, 0f));
            CreatePlotView(1, new Vector3(6f, 0f, 0f));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow near plot 0
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow far plot 1
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55
            Assert.AreEqual(1.5f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(0.5f, _inventory.PassiveManaRegenBonus, 0.0001f);

            Assert.AreEqual(ItemActionResult.NotActive, _inventory.ServerUseSelected());
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);

            _inventory.ServerTick(2f); // regen (2 + 0.5) * 2 clamps at 100, then pulse costs 8
            Assert.AreEqual(92f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage, "Plot 1 is outside the 5 m pulse radius.");

            _inventory.ServerTick(2f); // no seeded plot in radius: only regen +5 -> 97
            Assert.AreEqual(97f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage);
        }

        [UnityTest]
        public IEnumerator Host_ManaRootRing_StopsWhenManaLowOrFarmClosed()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            CreatePlotView(1, new Vector3(2f, 0f, 0f));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0 (no view: not pulseable)
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55
            Assert.IsTrue(_farm.ServerSetSeized(true));
            _inventory.ServerTick(2f);
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f, "A closed farm blocks the pulse without spending mana.");
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);

            Assert.IsTrue(_farm.ServerSetSeized(false));
            PlayerInventory low = SpawnInventory(Vector3.zero, 0f, ItemRules.MaxStamina, 0, "LowManaInventory");
            Assert.AreEqual(ItemActionResult.Ok, low.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55 - 45 = 10
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor)); // sow plot 1

            low.ServerTick(2f); // regen (2 + 0.5) * 2 = 5 mana < 8: no pulse
            Assert.AreEqual(5f, low.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(1).Stage);

            low.ServerTick(2f); // regen 5 + 5 = 10 >= 8: pulse waters plot 1 and costs 8 -> 2
            Assert.AreEqual(2f, low.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(1).Stage);
        }

        [UnityTest]
        public IEnumerator Host_CycleSelection_DropSelected_AndSelectionClamps()
        {
            StartHost(startingMoney: 120);
            yield return null;
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection());
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(ItemActionResult.NoSelection, _inventory.ServerDropSelected());

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 90, selected 0, 8 kg
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade)); // 65, lvl 1, capacity 15
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 45, 11 kg, selected stays 0
            Assert.AreEqual(2, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.AreEqual("storm_staff", _inventory.SelectedItem.Id);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCycleSelection());
            Assert.AreEqual(1, _inventory.SelectedIndex);
            Assert.AreEqual("water_sprayer", _inventory.SelectedItem.Id);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerDropSelected()); // drops sprayer, clamps to 0
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual("storm_staff", _inventory.GetItemId(0));
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.IsFalse(_inventory.HasItem("water_sprayer"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(45, _economy.Money, "Dropping does not refund money.");

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerDropSelected());
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.IsNull(_inventory.SelectedItem);
            Assert.AreEqual(ItemActionResult.NoSelection, _inventory.ServerDropSelected());
        }

        [UnityTest]
        public IEnumerator Host_BuyWithSpecialMoney_RequiresDungeonAndSpecialFunds()
        {
            StartHost(startingMoney: 0);
            yield return null;
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(50));
            Assert.AreEqual(ItemActionResult.NotInDungeon, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(50, _economy.SpecialMoney);

            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(20, _economy.SpecialMoney);
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.ManaPotion));
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(10, _economy.SpecialMoney);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.AreEqual(10, _economy.SpecialMoney);
            Assert.AreEqual(ItemActionResult.InsufficientFunds, _inventory.ServerBuy(ShopOfferKind.ManaPotion), "Normal money is still empty.");
            Assert.AreEqual(10, _economy.SpecialMoney);
        }

        [UnityTest]
        public IEnumerator Host_StaminaDrain_ScalesWithLoad_JumpCost_AndRegenDelay()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.IsTrue(_inventory.ServerSetSprinting(true));
            _inventory.ServerTick(1f);
            Assert.AreEqual(90f, _inventory.Stamina, 0.0001f, "Empty load drains 10/s.");
            Assert.IsTrue(_inventory.IsSprinting);

            Assert.IsTrue(_inventory.ServerSetSprinting(false));
            _inventory.ServerTick(0.5f);
            Assert.AreEqual(90f, _inventory.Stamina, 0.0001f, "No regen during the 1 s delay.");
            _inventory.ServerTick(0.5f);
            Assert.AreEqual(93f, _inventory.Stamina, 0.0001f);
            _inventory.ServerTick(1f);
            Assert.AreEqual(99f, _inventory.Stamina, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            Assert.AreEqual(8f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(16f, ItemRules.SprintDrainPerSecond(_inventory.Weight, _inventory.Capacity), 0.0001f);
            Assert.IsTrue(_inventory.ServerSetSprinting(true));
            _inventory.ServerTick(1f);
            Assert.AreEqual(83f, _inventory.Stamina, 0.0001f, "8 kg of 10 kg capacity drains 16/s.");
            Assert.AreEqual(19.2f, ItemRules.JumpDrainFor(_inventory.Weight, _inventory.Capacity), 0.0001f);
            Assert.IsTrue(_inventory.ServerApplyJump());
            Assert.AreEqual(63.8f, _inventory.Stamina, 0.0001f);

            _inventory.ServerTick(10f);
            Assert.AreEqual(0f, _inventory.Stamina, 0.0001f);
            Assert.IsFalse(_inventory.IsSprinting, "Hitting zero stamina clears the sprint state.");
            Assert.IsFalse(_inventory.CanSprint);
            _inventory.ServerTick(1f);
            Assert.AreEqual(6f, _inventory.Stamina, 0.0001f, "Regen resumes once the delay has elapsed.");
            Assert.IsFalse(_inventory.CanJump);
            Assert.IsFalse(_inventory.ServerApplyJump());
            Assert.AreEqual(6f, _inventory.Stamina, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_RequestRpcs_RouteOwnerIntents()
        {
            StartHost(startingMoney: 40);
            yield return null;
            ulong actor = _manager.LocalClientId;
            _inventory.RequestBuy(ShopOfferKind.Gear, "water_sprayer");
            yield return WaitUntil(() => _inventory.ItemCount == 1 && _economy.Money == 20, 3f);
            Assert.AreEqual("water_sprayer", _inventory.GetItemId(0));

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0
            _inventory.RequestUseSelected();
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Watered, 3f);
            Assert.That(_inventory.Mana, Is.InRange(78f, 90f));

            _inventory.RequestCycleSelection();
            yield return null;
            Assert.AreEqual(0, _inventory.SelectedIndex, "Cycling a single item wraps back to itself.");

            _inventory.RequestBuy(ShopOfferKind.ManaPotion);
            yield return WaitUntil(() => _inventory.ManaPotions == 1 && _economy.Money == 10, 3f);
            _inventory.RequestUseManaPotion();
            yield return WaitUntil(() => _inventory.ManaPotions == 0 && _inventory.Mana > 99f, 3f);

            _inventory.RequestDropSelected();
            yield return WaitUntil(() => _inventory.ItemCount == 0, 3f);
            Assert.AreEqual(-1, _inventory.SelectedIndex);

            _inventory.NotifySprinting(true);
            yield return WaitUntil(() => _inventory.IsSprinting, 3f);
            _inventory.NotifySprinting(false);
            yield return WaitUntil(() => !_inventory.IsSprinting, 3f);

            float beforeJump = _inventory.Stamina;
            _inventory.NotifyJump();
            yield return WaitUntil(() => _inventory.Stamina < beforeJump - 10f, 3f);
            Assert.GreaterOrEqual(_inventory.Stamina, 0f);
        }
    }
}
