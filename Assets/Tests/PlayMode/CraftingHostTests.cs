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
    public class CraftingHostTests
    {
        private const ushort TestPort = 47950;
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

        private void StartHost(bool spawnFarm = true, int startingMoney = 100)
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
                _farm.ConfigureServer(FarmRules.DefaultPlotCount, false, false);
                _farmGo.GetComponent<NetworkObject>().Spawn(true);
            }

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            GameObject go = UnityEngine.Object.Instantiate(inventoryPrefab);
            go.name = "PlayerInventory";
            go.transform.position = Vector3.zero;
            _inventory = go.GetComponent<PlayerInventory>();
            go.GetComponent<NetworkObject>().Spawn(true);
            _extras.Add(go);
        }

        private void AddRice(int plots)
        {
            Assert.IsNotNull(_farm);
            ulong actor = _manager.LocalClientId;
            Assert.IsTrue(_farm.ServerAddSeeds(plots));
            for (int i = 0; i < plots; i++)
            {
                Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(i, actor)); // sow
                Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(i, actor)); // water
            }

            Assert.AreEqual(plots, _farm.ServerStartNewDay());
            for (int i = 0; i < plots; i++)
            {
                Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(i, actor)); // harvest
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
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Craft_DeductsPartsRice_AndGrantsGearPotionFertilizer()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 8)); // 4.0 kg + 1.6 + 3.0 = 8.6 kg
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 2));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 2));
            AddRice(1); // 4 rice
            var results = new List<(string Id, ItemActionResult Result)>();
            _inventory.Crafted += (client, id, result) => results.Add((id, result));

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("mana_tonic")); // gel 8->6, potion 1
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(6, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(8.1f, _inventory.Weight, 0.0001f); // 6*0.5 + 0.5(potion) + 1.6(shell) + 3.0(shard)

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("compost_bag")); // shell 2->1, gel 6->5, fertilizer 0->2
            Assert.AreEqual(2, _farm.FertilizerStock);
            Assert.AreEqual(5, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));
            Assert.AreEqual(6.8f, _inventory.Weight, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("crown_compost")); // shard 2->1, fertilizer 2->5
            Assert.AreEqual(5, _farm.FertilizerStock);
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.WardenCrownShard));
            Assert.AreEqual(5.3f, _inventory.Weight, 0.0001f);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("slime_gel_charm")); // gel 5->2, rice 4->2, gear added+selected
            Assert.AreEqual(2, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(2, _farm.RiceStock);
            Assert.AreEqual(1, _inventory.ItemCount);
            Assert.AreEqual(0, _inventory.SelectedIndex);
            Assert.AreEqual("slime_gel_charm", _inventory.SelectedItem.Id);
            Assert.AreEqual(4.3f, _inventory.Weight, 0.0001f); // 2*0.5 + 0.8 + 1.5 + 0.5(potion) + 0.5(charm)

            Assert.AreEqual(4, results.Count);
            Assert.AreEqual(("mana_tonic", ItemActionResult.Ok), results[0]);
            Assert.AreEqual(("slime_gel_charm", ItemActionResult.Ok), results[3]);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Craft_RejectsBadStates_WithoutConsumingInputs()
        {
            StartHost(startingMoney: 100);
            yield return null;
            Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraft("missing"));
            Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraft(""));
            Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraft(null));
            Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraftByIndex(-1));
            Assert.AreEqual(ItemActionResult.UnknownRecipe, _inventory.ServerCraftByIndex(99));
            Assert.AreEqual(ItemActionResult.MissingIngredients, _inventory.ServerCraft("mana_tonic")); // no gel yet
            Assert.AreEqual(0, _inventory.ManaPotions);

            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 6));
            AddRice(2); // 8 rice
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("slime_gel_charm")); // gel 6->3, rice 8->6
            Assert.AreEqual(ItemActionResult.AlreadyOwned, _inventory.ServerCraft("slime_gel_charm"));
            Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(6, _farm.RiceStock);
            Assert.AreEqual(1, _inventory.ItemCount);

            // Overweight: charm 0.5 + gel 3*0.5=1.5 + shard 6*1.5=9.0 = 11.0; tonic needs +0.5 -> 11.5 > 10.0
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WardenCrownShard, 6));
            Assert.AreEqual(11.0f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(ItemActionResult.Overweight, _inventory.ServerCraft("mana_tonic"));
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));

            // Exact fit: drop one shard -> 9.5 + 0.5 == 10.0 -> Ok
            Assert.IsTrue(_inventory.ServerRemoveMonsterPart(MonsterPartKind.WardenCrownShard, 1));
            Assert.AreEqual(9.5f, _inventory.Weight, 0.0001f);
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("mana_tonic"));
            Assert.AreEqual(1, _inventory.ManaPotions);
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.IsFalse(_inventory.ServerRemoveMonsterPart(MonsterPartKind.ManaSlimeGel, 2), "Cannot remove more than carried.");
            Assert.IsFalse(_inventory.ServerRemoveMonsterPart(MonsterPartKind.None, 1));

            // Game over blocks crafting without consuming.
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerTriggerWipe());
            Assert.IsTrue(_economy.IsGameOver);
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 4)); // 5 gel
            int potionsBefore = _inventory.ManaPotions;
            Assert.AreEqual(ItemActionResult.GameOver, _inventory.ServerCraft("mana_tonic"));
            Assert.AreEqual(5, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(potionsBefore, _inventory.ManaPotions);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CraftedGear_CannotBeBoughtFromShops()
        {
            StartHost(startingMoney: 500);
            yield return null;
            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            string[] charms = { "slime_gel_charm", "storm_feather_charm", "water_crab_charm" };
            for (int i = 0; i < charms.Length; i++)
            {
                Assert.AreEqual(ItemActionResult.InvalidOffer, _inventory.ServerBuy(ShopOfferKind.Gear, charms[i]), charms[i] + " is crafted, not sold.");
                Assert.AreEqual(ItemActionResult.InvalidOffer, _inventory.ServerBuyWithSpecialMoney(ShopOfferKind.Gear, charms[i]), charms[i] + " must not be sold by the dungeon vendor either.");
            }
            Assert.IsTrue(_economy.ServerSetInDungeon(false));

            Assert.AreEqual(0, _inventory.ItemCount);
            Assert.AreEqual(500, _economy.Money);
            Assert.AreEqual(0, _economy.SpecialMoney);
            // Starter shop gear is still buyable.
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            Assert.AreEqual(1, _inventory.ItemCount);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_Craft_NoFarm_And_RequestRpc_RoutesOwnerIntent()
        {
            // Unspawned inventory rejects server craft calls.
            var loose = new GameObject("UnspawnedCraft");
            PlayerInventory unspawned = loose.AddComponent<PlayerInventory>();
            Assert.AreEqual(ItemActionResult.NotServer, unspawned.ServerCraft("mana_tonic"));
            Assert.AreEqual(ItemActionResult.NotServer, unspawned.ServerCraftByIndex(0));
            Assert.IsFalse(unspawned.ServerRemoveMonsterPart(MonsterPartKind.ManaSlimeGel, 1));
            unspawned.RequestCraft("mana_tonic"); // no-op, must not throw
            UnityEngine.Object.DestroyImmediate(loose);

            StartHost(startingMoney: 100, spawnFarm: false);
            yield return null;
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 5));
            // Recipe without rice/fertilizer works without a farm; RequestCraft (ServerRpc) routes to ServerCraft.
            _inventory.RequestCraft("mana_tonic");
            yield return WaitUntil(() => _inventory.ManaPotions == 1, 3f);
            Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            // Rice / fertilizer recipes require a farm -> NoFarm, nothing consumed.
            Assert.AreEqual(ItemActionResult.NoFarm, _inventory.ServerCraft("slime_gel_charm"));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 1));
            Assert.AreEqual(ItemActionResult.NoFarm, _inventory.ServerCraft("compost_bag"));
            Assert.AreEqual(3, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            Assert.AreEqual(1, _inventory.CountOfPart(MonsterPartKind.WaterCrabShell));
            yield return null;
        }
    }
}
