using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class EconomyManagerHostTests
    {
        private const ushort TestPort = 47902;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(
            bool spawnFarm = true,
            int startingMoney = EconomyRules.StartingMoney,
            int debtCeiling = EconomyRules.DebtCeiling,
            int maxOverdueRounds = EconomyRules.MaxOverdueRounds)
        {
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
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
            _economy.ConfigureServer(startingMoney, debtCeiling, maxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
            yield return null;
        }

        [Test]
        public void Prefab_HasNetworkObjectAndEconomyManager_AndUnspawnedRejectsCalls()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(prefab, "Missing Resources/Network/EconomyManager.prefab");
            NetworkObject networkObject = prefab.GetComponent<NetworkObject>();
            Assert.IsNotNull(networkObject);
            Assert.AreNotEqual(0u, networkObject.PrefabIdHash, "NetworkObject prefab hash must be non-zero.");
            EconomyManager economy = prefab.GetComponent<EconomyManager>();
            Assert.IsNotNull(economy);
            Assert.AreEqual(0, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(0, economy.SpecialMoney);
            Assert.IsFalse(economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, economy.GameOverReason);
            Assert.IsNull(economy.BoundFarm);
            Assert.IsNull(economy.BoundCycle);
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerBuySeeds());
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerSellRice());
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerPayTax());
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerAddMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerSpendMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerAddSpecialMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(EconomyActionResult.NotServer, economy.ServerInteract(EconomyStationKind.SeedShop, 0));
            Assert.IsFalse(economy.ServerSetInDungeon(true));
            Assert.IsFalse(economy.ServerRestartRun());
            Assert.AreEqual(0, economy.ServerAdvanceDay(99));
        }

        [UnityTest]
        public IEnumerator Host_Spawn_InitializesMoneyAndTaxSchedule()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(100, _economy.CurrentTax);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _economy.GameOverReason);
            Assert.IsFalse(_economy.InDungeon);
            Assert.AreEqual(0, _economy.RiceStock);
            Assert.AreEqual(1000, _economy.DebtCeiling);
            Assert.AreEqual(3, _economy.MaxOverdueRounds);
        }

        [UnityTest]
        public IEnumerator Host_BuySeeds_DeductsMoney_AndAddsFarmSeeds()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(10, _farm.SeedStock);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds());
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(14, _farm.SeedStock);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerBuySeeds());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(18, _farm.SeedStock);

            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerBuySeeds());
            Assert.AreEqual(0, _economy.Money, "A failed purchase must not change money.");
            Assert.AreEqual(18, _farm.SeedStock, "A failed purchase must not add seeds.");
        }

        [UnityTest]
        public IEnumerator Host_SellRice_AddsMoney_AndTakesRice()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(EconomyActionResult.NoRice, _economy.ServerSellRice());

            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, _farm.ServerStartNewDay());
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest -> 4 rice
            Assert.AreEqual(4, _farm.RiceStock);
            Assert.AreEqual(4, _economy.RiceStock);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSellRice());
            Assert.AreEqual(0, _farm.RiceStock, "Selling takes the rice out of the team stock.");
            Assert.AreEqual(EconomyRules.StartingMoney + 40, _economy.Money);
            Assert.AreEqual(EconomyActionResult.NoRice, _economy.ServerSellRice());
            Assert.AreEqual(EconomyRules.StartingMoney + 40, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_StationErrors_NoRice_NoFarm_AndInvalidStation()
        {
            StartHost(spawnFarm: false);
            yield return null;
            Assert.AreEqual(EconomyActionResult.NoFarm, _economy.ServerBuySeeds());
            Assert.AreEqual(40, _economy.Money, "No farm means no purchase.");
            Assert.AreEqual(EconomyActionResult.NoFarm, _economy.ServerSellRice());
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(EconomyActionResult.InvalidStation, _economy.ServerInteract(EconomyStationKind.None, _manager.LocalClientId));
            Assert.AreEqual(EconomyActionResult.InvalidStation, _economy.ServerInteract((EconomyStationKind)99, _manager.LocalClientId));
        }

        [UnityTest]
        public IEnumerator Host_PayTax_PaysRoundAndDebt_OrNothingDue_OrInsufficient()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerPayTax());
            Assert.AreEqual(40, _economy.Money);
            Assert.IsFalse(_economy.RoundPaid);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(300));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerPayTax());
            Assert.AreEqual(240, _economy.Money);
            Assert.IsTrue(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(EconomyActionResult.NothingDue, _economy.ServerPayTax());
            Assert.AreEqual(240, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendMoney(240));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(4), "Round 1 was prepaid and settles cleanly.");
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);
            Assert.AreEqual(220, _economy.CurrentTax);
            Assert.IsFalse(_economy.RoundPaid);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7), "Round 2 misses with no money: 220 + 25% = 275 debt.");
            Assert.AreEqual(275, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.AreEqual(3, _economy.Round);
            Assert.AreEqual(9, _economy.DueDay);
            Assert.AreEqual(400, _economy.CurrentTax);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(500));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerPayTax());
            Assert.AreEqual(0, _economy.ServerAdvanceDay(9), "Day 9 is still inside the window.");
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(175));
            Assert.AreEqual(675, _economy.Money);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerPayTax());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.IsTrue(_economy.RoundPaid);
        }

        [UnityTest]
        public IEnumerator Host_RequestInteract_RpcPath_DispatchesByStation()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            _economy.RequestInteract(EconomyStationKind.SeedShop);
            yield return WaitUntil(() => _economy.Money == 20 && _farm.SeedStock == 14, 2f);

            _economy.RequestInteract(EconomyStationKind.None);
            _economy.RequestInteract(EconomyStationKind.TaxCollector); // 20 < 100 -> rejected
            yield return null;
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(14, _farm.SeedStock);
            Assert.IsFalse(_economy.RoundPaid);
        }

        [UnityTest]
        public IEnumerator Host_AddSpendMoney_AndSpecialMoney_RespectRules()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerAddMoney(0));
            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerAddMoney(-5));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(60));
            Assert.AreEqual(100, _economy.Money);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerSpendMoney(101));
            Assert.AreEqual(100, _economy.Money);
            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerSpendMoney(0));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendMoney(30));
            Assert.AreEqual(70, _economy.Money);

            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerAddSpecialMoney(0));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(50));
            Assert.AreEqual(50, _economy.SpecialMoney);
            Assert.AreEqual(EconomyActionResult.NotInDungeon, _economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(50, _economy.SpecialMoney, "Special money cannot be spent outside the dungeon.");
            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.IsTrue(_economy.InDungeon);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerSpendSpecialMoney(51));
            Assert.AreEqual(EconomyActionResult.InvalidAmount, _economy.ServerSpendSpecialMoney(-1));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendSpecialMoney(20));
            Assert.AreEqual(30, _economy.SpecialMoney);
            Assert.IsTrue(_economy.ServerSetInDungeon(false));
            Assert.AreEqual(EconomyActionResult.NotInDungeon, _economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(30, _economy.SpecialMoney);
            Assert.AreEqual(70, _economy.Money, "Special money never touches normal money.");
        }

        [UnityTest]
        public IEnumerator Host_ExtremeMoneyInputs_ClampInsteadOfOverflow()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(int.MaxValue));
            Assert.AreEqual(int.MaxValue, _economy.Money);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(int.MaxValue, _economy.Money, "Adding past int.MaxValue clamps instead of wrapping negative.");
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendMoney(10));
            Assert.AreEqual(int.MaxValue - 10, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(int.MaxValue));
            Assert.AreEqual(int.MaxValue, _economy.SpecialMoney);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(50));
            Assert.AreEqual(int.MaxValue, _economy.SpecialMoney, "Special money clamps the same way.");
        }

        [UnityTest]
        public IEnumerator Host_GameOver_WithoutFarm_SellRiceReturnsGameOverBeforeNoFarm()
        {
            StartHost(spawnFarm: false, startingMoney: 0);
            yield return null;
            Assert.IsNull(_economy.BoundFarm);
            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.DebtCeiling, _economy.GameOverReason);
            Assert.IsNull(_economy.BoundFarm);

            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerSellRice(), "Game over wins over a missing farm.");
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerBuySeeds());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerPayTax());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerInteract(EconomyStationKind.RiceBuyer, _manager.LocalClientId));
            Assert.AreEqual(0, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_Shutdown_DespawnsEconomy()
        {
            StartHost();
            yield return null;
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>());
            _manager.Shutdown();
            yield return WaitUntil(() => !_manager.IsListening);
            yield return null;
            yield return null;
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>(), "Stopping the host must remove the economy object.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
        }
    }
}

