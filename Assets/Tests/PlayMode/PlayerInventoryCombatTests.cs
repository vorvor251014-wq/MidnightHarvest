using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerInventoryCombatTests
    {
        private const ushort TestPort = 47941;
        private GameObject _managerGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private EconomyManager _economy;
        private GameObject _economyGo;

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost(int startingMoney = 100)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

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
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null) _inventory = _player.GetComponent<PlayerInventory>();
                if (_player == null || _inventory == null) yield return null;
            }
            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            yield return WaitUntil(() => _inventory.IsSpawned, 3f);
            _inventory.BindEconomy(_economy);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) Object.Destroy(_economyGo);
            if (_managerGo != null) Object.Destroy(_managerGo);
            if (_floorGo != null) Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_MonsterParts_StackByKind_CountAndWeight()
        {
            yield return StartHost();
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.PartStackCount);
            Assert.AreEqual(0f, _inventory.MonsterPartsWeight, 0.0001f);

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
            Assert.AreEqual(2, _inventory.MonsterPartCount);
            Assert.AreEqual(1, _inventory.PartStackCount);
            Assert.AreEqual(1.0f, _inventory.MonsterPartsWeight, 0.0001f);
            Assert.AreEqual(1.0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, _inventory.GetPartKind(0));
            Assert.AreEqual(2, _inventory.GetPartCount(0));
            Assert.AreEqual(2, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
            Assert.AreEqual(1, _inventory.PartStackCount, "Same kind stacks into one entry.");
            Assert.AreEqual(3, _inventory.GetPartCount(0));
            Assert.AreEqual(1.5f, _inventory.Weight, 0.0001f);

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 2));
            Assert.AreEqual(2, _inventory.PartStackCount);
            Assert.AreEqual(5, _inventory.MonsterPartCount);
            Assert.AreEqual(2.0f, _inventory.Weight, 0.0001f, "1.5 + 2 * 0.25 = 2.0");

            Assert.IsFalse(_inventory.ServerAddMonsterPart(MonsterPartKind.None, 1));
            Assert.IsFalse(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 0));
            Assert.IsFalse(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, -2));
            Assert.AreEqual(5, _inventory.MonsterPartCount);
            Assert.AreEqual(MonsterPartKind.None, _inventory.GetPartKind(99));
            Assert.AreEqual(0, _inventory.GetPartCount(99));
            Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));

            int cleared = _inventory.ServerClearMonsterParts();
            Assert.AreEqual(5, cleared);
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.PartStackCount);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
        }

        [UnityTest]
        public IEnumerator Host_MonsterParts_CountTowardCapacity_AndTooHeavy()
        {
            yield return StartHost();
            Assert.AreEqual(10f, _inventory.Capacity, 0.0001f);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 20);
            Assert.AreEqual(10f, _inventory.Weight, 0.0001f);
            Assert.IsTrue(_inventory.Weight + MonsterRules.PartWeight(MonsterPartKind.ManaSlimeGel) > _inventory.Capacity + ItemRules.WeightEpsilon, "Full bag overflows with one more gel.");

            _inventory.ServerClearMonsterParts();
            _inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 6);
            Assert.AreEqual(9f, _inventory.Weight, 0.0001f);
            Assert.IsTrue(_inventory.Weight + MonsterRules.PartWeight(MonsterPartKind.ManaSlimeGel) <= _inventory.Capacity + ItemRules.WeightEpsilon, "0.5 kg still fits.");
            Assert.IsTrue(_inventory.Weight + MonsterRules.PartWeight(MonsterPartKind.WardenCrownShard) > _inventory.Capacity + ItemRules.WeightEpsilon, "1.5 kg overflows.");
        }

        [UnityTest]
        public IEnumerator Host_DropAllCarried_ClearsItemsRelicsPartsPotions_KeepsManaStaminaBag()
        {
            yield return StartHost(startingMoney: 100);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            _inventory.ServerAddRelic(1);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(1, _inventory.RelicCount);
            Assert.AreEqual(2, _inventory.MonsterPartCount);
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.BagLevel);
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.GreaterOrEqual(_inventory.SelectedIndex, 0);
            float drained = _inventory.ServerDrainMana(30f);
            Assert.AreEqual(30f, drained, 0.0001f);
            float manaBefore = _inventory.Mana;
            float staminaBefore = _inventory.Stamina;

            Assert.IsTrue(_inventory.ServerDropAllCarried());
            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(-1, _inventory.SelectedIndex);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(1, _inventory.BagLevel, "Bag upgrade is permanent.");
            Assert.AreEqual(15f, _inventory.Capacity, 0.0001f);
            Assert.That(_inventory.Mana, Is.InRange(manaBefore, manaBefore + 1f), "Mana is kept.");
            Assert.That(_inventory.Stamina, Is.InRange(staminaBefore, staminaBefore + 1f), "Stamina is kept.");
        }

        [UnityTest]
        public IEnumerator Host_DrainMana_ClampsAtZero_AndRejectsNonServer()
        {
            yield return StartHost();
            Assert.AreEqual(100f, _inventory.Mana, 0.01f);
            Assert.AreEqual(30f, _inventory.ServerDrainMana(30f), 0.0001f);
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(70f, _inventory.ServerDrainMana(500f), 0.0001f);
            Assert.AreEqual(0f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(0f, _inventory.ServerDrainMana(10f), 0.0001f);
            Assert.AreEqual(0f, _inventory.ServerDrainMana(0f), 0.0001f);
            Assert.AreEqual(0f, _inventory.ServerDrainMana(-5f), 0.0001f);

            var go = new GameObject("UnspawnedInventory");
            PlayerInventory unspawned = go.AddComponent<PlayerInventory>();
            Assert.AreEqual(0f, unspawned.ServerDrainMana(10f), 0.0001f);
            Assert.IsFalse(unspawned.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
            Assert.IsFalse(unspawned.ServerDropAllCarried());
            Assert.AreEqual(0, unspawned.ServerClearMonsterParts());
            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator Host_ResetForNewRound_ClearsParts_AndRestoresDefaults()
        {
            yield return StartHost(startingMoney: 100);
            _inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2);
            _inventory.ServerAddRelic(2);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.BagUpgrade));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion));
            _inventory.ServerDrainMana(40f);
            Assert.IsTrue(_inventory.ServerResetForNewRound());
            Assert.AreEqual(0, _inventory.MonsterPartCount);
            Assert.AreEqual(0, _inventory.PartStackCount);
            Assert.AreEqual(0, _inventory.RelicCount);
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(0, _inventory.BagLevel);
            Assert.AreEqual(0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(100f, _inventory.Mana, 0.01f);
            Assert.AreEqual(100f, _inventory.Stamina, 0.01f);
        }
    }
}
