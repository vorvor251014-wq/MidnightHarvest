using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerInventoryResetTests
    {
        private const ushort TestPort = 47932;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _farmGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private PlayerInventory _inventory;
        private EconomyManager _economy;
        private FarmManager _farm;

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
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(farmPrefab);
            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(200f, 0.5f, 200f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farmGo.GetComponent<NetworkObject>().Spawn(true);
            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_inventory == null || _economy.BoundFarm != _farm) && Time.realtimeSinceStartup < deadline)
            {
                NetworkPlayer player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (player != null) _inventory = player.GetComponent<PlayerInventory>();
                if (_inventory == null || !_inventory.IsSpawned) yield return null;
                else if (_economy.BoundFarm == _farm) break;
                else yield return null;
            }
            Assert.IsNotNull(_inventory, "Host player was not spawned.");
            yield return WaitUntil(() => _inventory.IsSpawned && _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(200));
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            yield return null;
        }

        [Test]
        public void Unspawned_RejectsReset()
        {
            var go = new GameObject("UnspawnedInventory");
            PlayerInventory inventory = go.AddComponent<PlayerInventory>();
            Assert.IsFalse(inventory.ServerResetForNewRound());
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator Host_ServerResetForNewRound_ClearsItemsRelicsAndRestoresStartingStats()
        {
            yield return StartHost();
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.IsTrue(_inventory.ServerAddRelic(2));
            Assert.IsTrue(_inventory.ServerAddRelic(1));
            _inventory.ServerSetSprinting(true);
            _inventory.ServerTick(1f); // drains stamina
            Assert.IsTrue(_inventory.ServerApplyJump()); // drains stamina further

            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(2, _inventory.RelicCount);
            Assert.IsTrue(_inventory.SelectedIndex >= 0);
            Assert.AreEqual(2, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.Less(_inventory.Stamina, _inventory.MaxStamina);
            Assert.IsTrue(_inventory.IsSprinting);

            Assert.IsTrue(_inventory.ServerResetForNewRound());
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(ItemRules.MaxMana, _inventory.Mana, 0.0001f);
            Assert.AreEqual(ItemRules.MaxStamina, _inventory.Stamina, 0.0001f);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.IsFalse(_inventory.IsSprinting);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(ItemRules.BaseCapacity, _inventory.Capacity, 0.0001f);

            Assert.IsTrue(_inventory.ServerResetForNewRound(), "Reset is idempotent.");
            Assert.AreEqual(0, _inventory.ItemCount);
        }
    }
}
