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
    public class EconomyManagerTaxTests
    {
        private const ushort TestPort = 47903;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _cycleGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private DayNightCycle _cycle;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(
            int startingMoney = EconomyRules.StartingMoney,
            int debtCeiling = EconomyRules.DebtCeiling,
            int maxOverdueRounds = EconomyRules.MaxOverdueRounds)
        {
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, debtCeiling, maxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator SpawnCycle()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/DayNightCycle");
            Assert.IsNotNull(prefab, "Missing Resources/Network/DayNightCycle.prefab");
            _cycleGo = UnityEngine.Object.Instantiate(prefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);
            yield return null;
        }

        private IEnumerator PassNight()
        {
            _cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night, 3f);
            _cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(_cycle.ServerEndNight());
            yield return null;
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_LateBind_DoesNotSettle_AndDueDayStartsAtDay3()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.IsNull(_economy.BoundCycle);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.AreEqual(40, _economy.Money);

            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle, 3f);
            yield return null;
            Assert.AreEqual(1, _cycle.DayNumber);
            Assert.AreEqual(1, _economy.Round, "Binding to the cycle must not settle a tax round.");
            Assert.AreEqual(3, _economy.DueDay);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.RoundPaid);

            _economy.BindCycle(_cycle); // idempotent
            _economy.BindFarm(_farm);
            yield return null;
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(40, _economy.Money);
        }

        [UnityTest]
        public IEnumerator Host_NightToDay_BeforeDue_DoesNotSettle_AndDueDaySettlesNextDay()
        {
            StartHost();
            yield return null;
            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle && _economy.BoundFarm == _farm, 3f);

            yield return PassNight();
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(3, _economy.DueDay);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);

            yield return PassNight();
            Assert.AreEqual(3, _cycle.DayNumber);
            Assert.AreEqual(1, _economy.Round, "Day 3 is still inside the tax window.");
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.IsFalse(_economy.RoundPaid);

            yield return PassNight();
            Assert.AreEqual(4, _cycle.DayNumber);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);
            Assert.AreEqual(220, _economy.CurrentTax);
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.Money, "The 40 money on hand is collected toward the 100 tax.");
            Assert.AreEqual(75, _economy.Debt, "Shortfall 60 with 25% interest becomes 75 debt.");
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
        }

        [UnityTest]
        public IEnumerator Host_FullPayment_SettlesRoundWithoutDebt_AndTaxEscalates()
        {
            StartHost();
            yield return null;
            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle && _economy.BoundFarm == _farm, 3f);

            var settlements = new List<TaxSettlement>();
            _economy.TaxSettled += settlements.Add;

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(200));
            yield return PassNight(); // Day 2
            yield return PassNight(); // Day 3
            yield return PassNight(); // Day 4 -> settle round 1
            Assert.AreEqual(1, settlements.Count);
            Assert.AreEqual(1, settlements[0].Round);
            Assert.AreEqual(100, settlements[0].TaxDue);
            Assert.AreEqual(100, settlements[0].Paid);
            Assert.AreEqual(0, settlements[0].Shortfall);
            Assert.AreEqual(0, settlements[0].DebtAfter);
            Assert.IsTrue(settlements[0].RoundPaid);
            Assert.IsFalse(settlements[0].GameOver);
            Assert.AreEqual(140, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);
            Assert.AreEqual(220, _economy.CurrentTax);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(100));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(7), "Round 2 settles at 220.");
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(3, _economy.Round);
            Assert.AreEqual(9, _economy.DueDay);
            Assert.AreEqual(400, _economy.CurrentTax);
            Assert.AreEqual(2, settlements.Count);
            Assert.AreEqual(220, settlements[1].TaxDue);
            Assert.AreEqual(220, settlements[1].Paid);
            Assert.AreEqual(0, settlements[1].Shortfall);
            Assert.AreEqual(0, settlements[1].DebtAfter);
            Assert.IsFalse(settlements[1].GameOver);
        }

        [UnityTest]
        public IEnumerator Host_Shortfall_CompoundsDebtEveryRound_AndManualPayClearsIt()
        {
            StartHost();
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(75, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.AreEqual(2, _economy.Round);
            Assert.AreEqual(6, _economy.DueDay);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(369, _economy.Debt, "295 debt * 1.25 = 368.75, rounded up to 369.");
            Assert.AreEqual(2, _economy.OverdueRounds);
            Assert.AreEqual(3, _economy.Round);
            Assert.AreEqual(9, _economy.DueDay);
            Assert.AreEqual(400, _economy.CurrentTax);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(400));
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, _economy.ServerPayTax());
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(369));
            Assert.AreEqual(769, _economy.Money, "Obligation = 400 remaining tax + 369 debt.");
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerPayTax());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.IsTrue(_economy.RoundPaid);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(10), "A prepaid round settles without interest or new overdue.");
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(2, _economy.OverdueRounds, "Overdue count stays at 2 after a prepaid round.");
            Assert.AreEqual(4, _economy.Round);
            Assert.AreEqual(12, _economy.DueDay);
            Assert.AreEqual(700, _economy.CurrentTax);
            Assert.IsFalse(_economy.IsGameOver);
        }

        [UnityTest]
        public IEnumerator Host_GameOver_OnDebtCeiling_SeizesFarmAndBlocksEconomy()
        {
            StartHost(startingMoney: 0);
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            var reasons = new List<GameOverReason>();
            _economy.GameOverStarted += reasons.Add;

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(125, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(432, _economy.Debt);
            Assert.AreEqual(2, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.AreEqual(1040, _economy.Debt);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.DebtCeiling, _economy.GameOverReason);
            Assert.AreEqual(1, reasons.Count);
            Assert.AreEqual(GameOverReason.DebtCeiling, reasons[0]);

            Assert.IsTrue(_farm.IsSeized, "Game over seizes the farm.");
            Assert.IsFalse(_farm.IsFarmOpen);
            Assert.AreEqual(FarmActionResult.FarmClosed, _farm.ServerInteract(0, _manager.LocalClientId));
            Assert.AreEqual(0, _farm.ServerStartNewDay());

            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerBuySeeds());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerSellRice());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerPayTax());
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerAddMoney(100));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerSpendMoney(1));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerAddSpecialMoney(10));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerSpendSpecialMoney(1));
            Assert.AreEqual(EconomyActionResult.GameOver, _economy.ServerInteract(EconomyStationKind.SeedShop, 0));
            Assert.AreEqual(0, _economy.ServerAdvanceDay(13), "Game over freezes tax rounds.");
            Assert.IsTrue(_economy.ServerSetInDungeon(true), "Dungeon flag remains a server-controlled toggle.");
        }

        [UnityTest]
        public IEnumerator Host_GameOver_OnOverdueRounds_ThenRestartRunResetsEverything()
        {
            StartHost(debtCeiling: 100000, maxOverdueRounds: 2);
            yield return null;
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(30));
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow plot 0

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(75, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(369, _economy.Debt);
            Assert.AreEqual(2, _economy.OverdueRounds);
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, _economy.GameOverReason);
            Assert.IsTrue(_farm.IsSeized);

            Assert.IsTrue(_economy.ServerRestartRun());
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(0, _economy.SpecialMoney);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(100, _economy.CurrentTax);
            Assert.AreEqual(3, _economy.DueDay, "Without a cycle the new run starts from Day 1 + 2.");
            Assert.IsFalse(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.None, _economy.GameOverReason);
            Assert.IsFalse(_economy.InDungeon);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);
            Assert.AreEqual(FarmPlotState.Empty, _farm.GetPlot(0));
            Assert.AreEqual(10, _farm.SeedStock, "Farm reset restores its configured supply.");
            Assert.AreEqual(2, _farm.FertilizerStock);
            Assert.AreEqual(0, _farm.RiceStock);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4), "The new run settles round 1 again.");
            Assert.AreEqual(75, _economy.Debt);
            Assert.AreEqual(1, _economy.OverdueRounds);
            Assert.IsFalse(_economy.IsGameOver);
        }

        [UnityTest]
        public IEnumerator Host_SpecialMoney_PersistsAcrossNights_AndWorksWithCycle()
        {
            StartHost();
            yield return null;
            yield return SpawnCycle();
            yield return WaitUntil(() => _economy.BoundCycle == _cycle && _economy.BoundFarm == _farm, 3f);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddSpecialMoney(25));
            yield return PassNight();
            Assert.AreEqual(2, _cycle.DayNumber);
            Assert.AreEqual(25, _economy.SpecialMoney, "Special money persists across nights.");
            Assert.AreEqual(EconomyActionResult.NotInDungeon, _economy.ServerSpendSpecialMoney(10));
            Assert.IsTrue(_economy.ServerSetInDungeon(true));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerSpendSpecialMoney(10));
            Assert.AreEqual(15, _economy.SpecialMoney);
            Assert.IsTrue(_economy.ServerSetInDungeon(false));

            yield return PassNight();
            Assert.AreEqual(3, _cycle.DayNumber);
            Assert.AreEqual(15, _economy.SpecialMoney);
            Assert.AreEqual(40, _economy.Money, "Special money never becomes normal money.");

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(15, _economy.SpecialMoney, "Tax settlement never touches special money.");
            Assert.AreEqual(75, _economy.Debt);
        }
    }
}

