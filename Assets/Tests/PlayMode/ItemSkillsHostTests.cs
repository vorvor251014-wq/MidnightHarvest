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
    public class ItemSkillsHostTests
    {
        private const ushort TestPort = 47951;
        private static readonly MonsterKind[] AllKinds =
        {
            MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden,
        };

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

        private void StartHost(int startingMoney = 100)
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
            foreach (MonsterKind kind in AllKinds)
            {
                GameObject monsterPrefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind));
                Assert.IsNotNull(monsterPrefab, "Missing monster prefab for " + kind);
                _manager.AddNetworkPrefab(monsterPrefab);
            }

            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, false, false);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _inventory = SpawnInventory(Vector3.zero, ItemRules.MaxMana, ItemRules.MaxStamina, 0, "PlayerInventory");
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

        private PlayerInventory SpawnFriend(Vector3 position, float mana, float stamina)
        {
            return SpawnInventory(position, mana, stamina, 0, "Friend_" + position.x);
        }

        private MonsterAgent SpawnMonster(MonsterKind kind, int monsterId, int level, Vector3 position)
        {
            GameObject prefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind));
            Assert.IsNotNull(prefab, "Missing monster prefab for " + kind);
            GameObject go = UnityEngine.Object.Instantiate(prefab);
            go.name = "TestMonster_" + monsterId;
            go.GetComponent<NetworkObject>().Spawn(true);
            MonsterAgent agent = go.GetComponent<MonsterAgent>();
            Assert.IsNotNull(agent);
            agent.ConfigureServer(monsterId, level, 1, position, position, null);
            _extras.Add(go);
            return agent;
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

        private void AddRice(int plots)
        {
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(plots));
            for (int i = 0; i < plots; i++)
            {
                Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(i, actor));
                Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(i, actor));
            }

            Assert.AreEqual(plots, _farm.ServerStartNewDay());
            for (int i = 0; i < plots; i++)
            {
                Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(i, actor));
            }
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
            foreach (MonsterAgent leftoverMonster in UnityEngine.Object.FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftoverMonster.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Storm_PushesAndDrainsFriends_AndDamagesMonstersInRadius()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(1));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, _farm.ServerStartNewDay()); // Grown
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));

            PlayerInventory near = SpawnFriend(new Vector3(4f, 0f, 0f), 50f, 100f);
            PlayerInventory far = SpawnFriend(new Vector3(9f, 0f, 0f), 50f, 100f);
            MonsterAgent nearMonster = SpawnMonster(MonsterKind.ManaSlime, 1, 2, new Vector3(5f, 0f, 0f));
            MonsterAgent farMonster = SpawnMonster(MonsterKind.ManaSlime, 2, 2, new Vector3(9f, 0f, 0f));
            int events = 0;
            _inventory.SkillAreaApplied += (id, effect, count) =>
            {
                events++;
                Assert.AreEqual(actor, id);
                Assert.AreEqual(ItemEffectKind.HarvestAll, effect);
                Assert.AreEqual(2, count);
            };

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Empty, _farm.GetPlot(0).Stage);
            Assert.AreEqual(4, _farm.RiceStock);
            // Near friend pushed 3 m away (+X) and drained 15 stamina; far friend untouched.
            Assert.AreEqual(7f, near.transform.position.x, 0.01f);
            Assert.AreEqual(85f, near.Stamina, 0.0001f);
            Assert.AreEqual(9f, far.transform.position.x, 0.01f);
            Assert.AreEqual(100f, far.Stamina, 0.0001f);
            // Near slime Lv2 (12 HP) dies to 12 damage; far slime untouched.
            Assert.IsFalse(nearMonster.IsAlive);
            Assert.IsTrue(farMonster.IsAlive);
            Assert.AreEqual(12f, farMonster.Hp, 0.0001f);
            Assert.AreEqual(1, events);
            // No ripe plot left -> NothingToDo costs no mana and does not touch anyone.
            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(70f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(85f, near.Stamina, 0.0001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Sprayer_PushesAndDrainsFriends_AndSoaksMonsters()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(2));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(1, actor));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer")); // 80, 3 kg

            PlayerInventory near = SpawnFriend(new Vector3(3f, 0f, 0f), 50f, 100f);
            PlayerInventory far = SpawnFriend(new Vector3(5f, 0f, 0f), 50f, 100f);
            MonsterAgent nearMonster = SpawnMonster(MonsterKind.StormBird, 1, 6, new Vector3(3f, 0f, 1f));
            MonsterAgent farMonster = SpawnMonster(MonsterKind.StormBird, 2, 6, new Vector3(6f, 0f, 0f));

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(1).Stage);
            Assert.AreEqual(4.5f, near.transform.position.x, 0.01f); // pushed 1.5 m away
            Assert.AreEqual(95f, near.Stamina, 0.0001f);
            Assert.AreEqual(5f, far.transform.position.x, 0.01f); // outside radius 4
            Assert.AreEqual(100f, far.Stamina, 0.0001f);
            Assert.IsTrue(nearMonster.IsAlive);
            Assert.IsTrue(nearMonster.IsSlowed);
            Assert.AreEqual(0.5f, nearMonster.SlowMultiplier, 0.0001f);
            Assert.IsFalse(farMonster.IsSlowed);
            Assert.AreEqual(1f, farMonster.SlowMultiplier, 0.0001f);
            nearMonster.ServerTick(3f);
            Assert.AreEqual(0.5f, nearMonster.SlowMultiplier, 0.0001f);
            nearMonster.ServerTick(1f);
            Assert.AreEqual(1f, nearMonster.SlowMultiplier, 0.0001f);
            Assert.IsFalse(nearMonster.IsSlowed);
            Assert.IsFalse(nearMonster.ServerApplySlow(0.05f, 0f));
            Assert.IsFalse(nearMonster.ServerApplySlow(1f, 2f));
            Assert.IsTrue(nearMonster.ServerApplySlow(0.01f, 2f));
            Assert.AreEqual(0.05f, nearMonster.SlowMultiplier, 0.0001f, "Slow multiplier is clamped to 0.05.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_RingPulse_RootsMonsters_AndTugsFriends_OnlyWhenWatering()
        {
            StartHost(startingMoney: 100);
            yield return null;
            ulong actor = _manager.LocalClientId;
            CreatePlotView(0, new Vector3(3f, 0f, 0f));
            Assert.IsTrue(_farm.ServerAddSeeds(1));
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow near plot 0
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring")); // 55

            PlayerInventory near = SpawnFriend(new Vector3(4f, 0f, 0f), 50f, 100f);
            PlayerInventory far = SpawnFriend(new Vector3(6f, 0f, 0f), 50f, 100f);
            MonsterAgent nearMonster = SpawnMonster(MonsterKind.WaterCrab, 1, 8, new Vector3(2f, 0f, 0f));
            MonsterAgent farMonster = SpawnMonster(MonsterKind.WaterCrab, 2, 8, new Vector3(6f, 0f, 0f));

            _inventory.ServerTick(2f); // regen (2+0.5)*2 clamps 100, then pulse waters plot 0 (costs 8)
            Assert.AreEqual(92f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);
            Assert.AreEqual(92f, near.Stamina, 0.0001f);
            Assert.AreEqual(100f, far.Stamina, 0.0001f);
            Assert.IsTrue(nearMonster.IsSlowed);
            Assert.AreEqual(0.25f, nearMonster.SlowMultiplier, 0.0001f);
            Assert.IsFalse(farMonster.IsSlowed);

            _inventory.ServerTick(2f); // no seeded plot in radius: no mana cost, no new root/tug
            Assert.AreEqual(97f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(92f, near.Stamina, 0.0001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_SlimeGelCharm_SiphonsManaFromFriends_AndFailsWithoutTargets()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 3));
            AddRice(1); // rice 4
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("slime_gel_charm")); // consumes 3 gel + 2 rice, selects charm
            Assert.AreEqual("slime_gel_charm", _inventory.SelectedItem.Id);
            Assert.AreEqual(100f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(60f, _inventory.ServerDrainMana(60f), 0.0001f); // caster mana 40

            PlayerInventory friendA = SpawnFriend(new Vector3(3f, 0f, 0f), 100f, 100f);
            PlayerInventory friendB = SpawnFriend(new Vector3(2f, 0f, 1f), 5f, 100f);
            PlayerInventory friendFar = SpawnFriend(new Vector3(5f, 0f, 0f), 50f, 100f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(80f, friendA.Mana, 0.0001f);
            Assert.AreEqual(0f, friendB.Mana, 0.0001f);
            Assert.AreEqual(50f, friendFar.Mana, 0.0001f);
            // 40 - 10 cost + 50% of (20 + 5) drained = 42.5
            Assert.AreEqual(42.5f, _inventory.Mana, 0.0001f);

            friendA.transform.position = new Vector3(50f, 0f, 0f);
            friendB.transform.position = new Vector3(50f, 0f, 1f);
            Physics.SyncTransforms();
            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(42.5f, _inventory.Mana, 0.0001f, "No target costs no mana.");
            Assert.AreEqual(80f, friendA.Mana, 0.0001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_StormFeatherCharm_GustPushesAndDrainsFriends_WithoutDamage()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 3));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("storm_feather_charm"));
            Assert.AreEqual("storm_feather_charm", _inventory.SelectedItem.Id);

            PlayerInventory near = SpawnFriend(new Vector3(4f, 0f, 0f), 100f, 100f);
            PlayerInventory far = SpawnFriend(new Vector3(5.5f, 0f, 0f), 100f, 100f);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(85f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(6.5f, near.transform.position.x, 0.01f); // pushed 2.5 m
            Assert.AreEqual(90f, near.Stamina, 0.0001f);
            Assert.AreEqual(5.5f, far.transform.position.x, 0.01f);
            Assert.AreEqual(100f, far.Stamina, 0.0001f);
            Assert.AreEqual(100f, near.Mana, 0.0001f, "Gust never touches mana or HP.");

            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected());
            Assert.AreEqual(85f, _inventory.Mana, 0.0001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_WaterCrabCharm_ConvertsPartsToFertilizer_ThroughFarmHook()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 5));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 7));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 3));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 1));
            AddRice(1); // rice 4
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("water_crab_charm")); // shell 3->0, rice 4->2
            Assert.AreEqual("water_crab_charm", _inventory.SelectedItem.Id);
            Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(5, _farm.FertilizerStock); // gel 5->2 bags (uses 4), feather 7->2 bags (uses 6), shard 1->1 bag
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.StormFeather));
            Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.WardenCrownShard));
            Assert.AreEqual(90f, _inventory.Mana, 0.0001f);

            Assert.AreEqual(ItemActionResult.NothingToDo, _inventory.ServerUseSelected()); // leftovers cannot form a bag
            Assert.AreEqual(90f, _inventory.Mana, 0.0001f);
            Assert.AreEqual(5, _farm.FertilizerStock);

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2)); // 3 gel
            Assert.IsTrue(_farm.ServerSetSeized(true));
            Assert.AreEqual(ItemActionResult.FarmClosed, _inventory.ServerUseSelected());
            Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(5, _farm.FertilizerStock);
            Assert.AreEqual(90f, _inventory.Mana, 0.0001f);

            Assert.IsTrue(_farm.ServerSetSeized(false));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseSelected());
            Assert.AreEqual(6, _farm.FertilizerStock);
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(80f, _inventory.Mana, 0.0001f);
            yield return null;
        }
    }
}
