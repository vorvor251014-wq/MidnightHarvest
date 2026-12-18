using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerInventoryDungeonTests
    {
        private const ushort TestPort = 47917;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _inventoryGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private PlayerInventory _inventory;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(int startingMoney = 40)
        {
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject inventoryPrefab = Resources.Load<GameObject>("Network/PlayerInventory");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(inventoryPrefab, "Missing Resources/Network/PlayerInventory.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(inventoryPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _inventoryGo = UnityEngine.Object.Instantiate(inventoryPrefab);
            _inventory = _inventoryGo.GetComponent<PlayerInventory>();
            _inventoryGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_inventoryGo != null) UnityEngine.Object.Destroy(_inventoryGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [Test]
        public void Unspawned_RelicApi_RejectsAndExposesDefaults()
        {
            var go = new GameObject("UnspawnedDungeonInventory");
            PlayerInventory inv = go.AddComponent<PlayerInventory>();
            Assert.AreEqual(0, inv.RelicCount);
            Assert.AreEqual(0f, inv.RelicWeight, 0.0001f);
            Assert.AreEqual(0, inv.RelicValue);
            Assert.AreEqual(0, inv.GetRelicFloor(0));
            Assert.AreEqual(0f, inv.Weight, 0.0001f);
            Assert.IsFalse(inv.ServerAddRelic(1));
            Assert.AreEqual(0, inv.ServerClearRelics());
            inv.RequestBuyWithSpecialMoney(ShopOfferKind.ManaPotion);
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_Relics_AddWeightValue_AndCountTowardCapacity()
        {
            StartHost(startingMoney: 100);
            yield return null;
            yield return null;

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 70, 8 kg
            Assert.IsTrue(_inventory.ServerAddRelic(1));
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.AreEqual(1.5f, _inventory.RelicWeight, 0.0001f);
            Assert.AreEqual(30, _inventory.RelicValue);
            Assert.AreEqual(9.5f, _inventory.Weight, 0.0001f, "Relic weight adds to carried weight.");

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 60, 10.0 kg exactly
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(10f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(ItemActionResult.Overweight, _inventory.ServerBuy(ShopOfferKind.ManaPotion), "Relics count toward capacity.");
            Assert.AreEqual(60, _economy.Money);
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(ItemActionResult.Overweight, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(60, _economy.Money);
            Assert.AreEqual(1, _inventory.ItemCount);

            // Value sums by floor and clamps out-of-range floors.
            Assert.IsTrue(_inventory.ServerAddRelic(3));
            Assert.IsTrue(_inventory.ServerAddRelic(99)); // clamped to floor 5 -> 180
            Assert.IsTrue(_inventory.ServerAddRelic(0));  // clamped to floor 1 -> 30
            Assert.AreEqual(4, _inventory.RelicCount);
            Assert.AreEqual(1, _inventory.GetRelicFloor(0));
            Assert.AreEqual(3, _inventory.GetRelicFloor(1));
            Assert.AreEqual(5, _inventory.GetRelicFloor(2));
            Assert.AreEqual(1, _inventory.GetRelicFloor(3));
            Assert.AreEqual(0, _inventory.GetRelicFloor(4));
            Assert.AreEqual(30 + 80 + 180 + 30, _inventory.RelicValue);
            Assert.AreEqual(6f, _inventory.RelicWeight, 0.0001f);
            Assert.AreEqual(14.5f, _inventory.Weight, 0.0001f, "8 kg staff + 0.5 kg potion + 6 kg relics.");
        }

        [UnityTest]
        public IEnumerator Host_ClearRelics_ReturnsRemovedCount_AndRestoresWeight()
        {
            StartHost(startingMoney: 0);
            yield return null;
            Assert.AreEqual(0, _inventory.ServerClearRelics());
            Assert.IsTrue(_inventory.ServerAddRelic(1));
            Assert.IsTrue(_inventory.ServerAddRelic(2));
            Assert.IsTrue(_inventory.ServerAddRelic(4));
            Assert.AreEqual(4.5f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(200, _inventory.RelicValue); // floors 1 + 2 + 4 = 30 + 50 + 120
            Assert.AreEqual(3, _inventory.ServerClearRelics());
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(0, _inventory.RelicValue);
            Assert.AreEqual(0, _inventory.ServerClearRelics());
        }

        [UnityTest]
        public IEnumerator Host_RequestBuyWithSpecialMoney_UsesSpecialMoney_AndRequiresDungeon()
        {
            StartHost(startingMoney: 40);
            yield return null;
            yield return null;
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(60));

            _inventory.RequestBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff");
            yield return null;
            yield return null;
            Assert.AreEqual(0, _inventory.ItemCount, "Special-money purchases require InDungeon.");
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(60, _economy.SpecialMoney);

            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            _inventory.RequestBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff");
            yield return WaitUntil(() => _inventory.ItemCount == 1, 3f);
            Assert.AreEqual(30, _economy.SpecialMoney);
            Assert.AreEqual(40, _economy.Money, "Normal money is never touched by special-money purchases.");

            _inventory.RequestBuyWithSpecialMoney(ShopOfferKind.ManaPotion);
            yield return WaitUntil(() => _inventory.ManaPotions == 1, 3f);
            Assert.AreEqual(20, _economy.SpecialMoney);

            _inventory.RequestBuyWithSpecialMoney(ShopOfferKind.BagUpgrade); // 20 < 25
            yield return null;
            yield return null;
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.AreEqual(20, _economy.SpecialMoney);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(5)); // 25
            _inventory.RequestBuyWithSpecialMoney(ShopOfferKind.BagUpgrade);
            yield return WaitUntil(() => _inventory.BagLevel == 1, 3f);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.AreEqual(0, _economy.SpecialMoney);

            _inventory.RequestBuyWithSpecialMoney(ShopOfferKind.Gear, "storm_staff");
            yield return null;
            yield return null;
            Assert.AreEqual(1, _inventory.ItemCount, "Duplicate gear is rejected on the RPC path too.");
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(40, _economy.Money);
        }
    }
}

