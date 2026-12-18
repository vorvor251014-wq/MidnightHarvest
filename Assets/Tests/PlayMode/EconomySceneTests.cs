using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class EconomySceneTests
    {
        private const ushort TestPort = 47906;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        private static IEnumerator AdvanceNight(DayNightCycle cycle)
        {
            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 3f);
            cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(cycle.ServerEndNight());
            yield return null;
            yield return null;
        }

        private static bool TryFindSceneEconomyBootstrap(EconomyHud sceneHud, out EconomyBootstrap bootstrap, out NetworkManager manager)
        {
            bootstrap = null;
            manager = null;
            foreach (EconomyBootstrap candidate in UnityEngine.Object.FindObjectsByType<EconomyBootstrap>(FindObjectsSortMode.None))
            {
                if (candidate.Hud == sceneHud)
                {
                    bootstrap = candidate;
                    manager = candidate.GetComponent<NetworkManager>();
                    return true;
                }
            }

            return false;
        }

        private static bool TryFindSceneFarmBootstrap(FarmHud sceneHud, out FarmBootstrap bootstrap, out NetworkManager manager)
        {
            bootstrap = null;
            manager = null;
            foreach (FarmBootstrap candidate in UnityEngine.Object.FindObjectsByType<FarmBootstrap>(FindObjectsSortMode.None))
            {
                if (candidate.Hud == sceneHud)
                {
                    bootstrap = candidate;
                    manager = candidate.GetComponent<NetworkManager>();
                    return true;
                }
            }

            return false;
        }

        private static bool TryFindSceneDayBootstrap(DayNightHud sceneHud, out DayNightBootstrap bootstrap, out NetworkManager manager)
        {
            bootstrap = null;
            manager = null;
            foreach (DayNightBootstrap candidate in UnityEngine.Object.FindObjectsByType<DayNightBootstrap>(FindObjectsSortMode.None))
            {
                if (candidate.Hud == sceneHud)
                {
                    bootstrap = candidate;
                    manager = candidate.GetComponent<NetworkManager>();
                    return true;
                }
            }

            return false;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening)
                {
                    candidate.Shutdown();
                }
            }

            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null)
                {
                    UnityEngine.Object.Destroy(candidate.gameObject);
                }
            }

            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasEconomyWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            EconomyHud hud = UnityEngine.Object.FindFirstObjectByType<EconomyHud>();
            FarmHud farmHud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            Assert.IsNotNull(hud, "EconomyHud missing from Coop_Test.");
            Assert.IsTrue(TryFindSceneEconomyBootstrap(hud, out EconomyBootstrap bootstrap, out NetworkManager nm),
                "EconomyBootstrap wired to the scene's EconomyHud missing from Coop_Test.");
            Assert.IsNotNull(bootstrap, "EconomyBootstrap missing from Coop_Test.");
            Assert.IsTrue(TryFindSceneFarmBootstrap(farmHud, out FarmBootstrap farmBootstrap, out NetworkManager farmNm),
                "FarmBootstrap must still be present in Coop_Test.");
            Assert.IsNotNull(nm, "EconomyBootstrap must sit on the NetworkManager object.");
            Assert.AreSame(nm, farmNm);
            Assert.AreSame(hud, bootstrap.Hud);

            string[] names = { "SeedShop", "RiceBuyer" };
            EconomyStationKind[] kinds = { EconomyStationKind.SeedShop, EconomyStationKind.RiceBuyer };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject stationGo = GameObject.Find("Economy/Stations/Station_" + names[i]);
                Assert.IsNotNull(stationGo, "Missing Economy/Stations/Station_" + names[i]);
                EconomyStationView view = stationGo.GetComponent<EconomyStationView>();
                Assert.IsNotNull(view, "Station_" + names[i] + " needs EconomyStationView for raycast interaction.");
                Assert.AreEqual(kinds[i], view.Kind);
                Assert.IsNotNull(stationGo.GetComponent<BoxCollider>(), "Each station needs a BoxCollider for the FPS raycast.");
            }

            // Tax payment moved from the old Station_TaxCollector stall to the castle guard NPC.
            Assert.IsNull(GameObject.Find("Economy/Stations/Station_TaxCollector"), "Old tax stall must be gone (single payment point: the castle guard).");
            Transform guard = GameObject.Find("Villagers")?.transform.Find("Villager_CastleGuard");
            Assert.IsNotNull(guard, "Villager_CastleGuard missing under Villagers.");
            Transform taxStation = guard.Find("TaxStation");
            Assert.IsNotNull(taxStation, "Castle guard must carry the TaxStation interact box.");
            EconomyStationView taxView = taxStation.GetComponent<EconomyStationView>();
            Assert.IsNotNull(taxView);
            Assert.AreEqual(EconomyStationKind.TaxCollector, taxView.Kind);
            Assert.IsNotNull(taxStation.GetComponent<BoxCollider>(), "TaxStation needs a BoxCollider for the FPS raycast.");

            Canvas canvas = hud.transform.Find("EconomyCanvas").GetComponent<Canvas>();
            Assert.IsFalse(canvas.enabled, "Economy HUD must stay hidden before a host starts.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>(), "EconomyManager must only exist after hosting starts.");

            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab, "PlayerPrefab missing.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<EconomyInteractor>(), "NetworkPlayer prefab must carry EconomyInteractor.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<FarmInteractor>(), "NetworkPlayer prefab must keep FarmInteractor.");
            bool economyPrefabRegistered = false;
            bool farmPrefabRegistered = false;
            foreach (NetworkPrefab entry in nm.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry.Prefab != null && entry.Prefab.GetComponent<EconomyManager>() != null) economyPrefabRegistered = true;
                if (entry.Prefab != null && entry.Prefab.GetComponent<FarmManager>() != null) farmPrefabRegistered = true;
            }

            Assert.IsTrue(economyPrefabRegistered, "EconomyManager prefab must be registered on NetworkManager.");
            Assert.IsTrue(farmPrefabRegistered, "FarmManager prefab must stay registered on NetworkManager.");

            // Teammate audio wiring (block in CoopTestSceneBuilder) must survive the scene rebuild.
            Assert.IsNotNull(nm.GetComponent<AudioBootstrap>(), "AudioBootstrap wiring must stay on the NetworkManager object.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioManager>(), "AudioManager missing from Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioDirector>(), "AudioDirector missing from Coop_Test.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SpawnsEconomy_ShopFlowWithFarm_AndCleansUpOnLeave()
        {
            yield return LoadCoopScene();
            FarmHud farmHud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            EconomyHud economyHud = UnityEngine.Object.FindFirstObjectByType<EconomyHud>();
            DayNightHud dayHud = UnityEngine.Object.FindFirstObjectByType<DayNightHud>();
            Assert.IsNotNull(farmHud);
            Assert.IsNotNull(economyHud);
            Assert.IsNotNull(dayHud);
            Assert.IsTrue(TryFindSceneFarmBootstrap(farmHud, out FarmBootstrap farmBootstrap, out NetworkManager farmNm));
            Assert.IsTrue(TryFindSceneEconomyBootstrap(economyHud, out EconomyBootstrap economyBootstrap, out NetworkManager nm));
            Assert.IsTrue(TryFindSceneDayBootstrap(dayHud, out DayNightBootstrap dayBootstrap, out NetworkManager dayNm));
            Assert.IsNotNull(farmBootstrap);
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(dayBootstrap);
            Assert.AreSame(nm, farmNm);
            Assert.AreSame(nm, dayNm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned, 5f);
            FarmManager farm = farmBootstrap.ActiveFarm;
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            DayNightCycle cycle = dayBootstrap.ActiveCycle;
            yield return WaitUntil(() => economy.BoundFarm == farm && economy.BoundCycle == cycle, 3f);
            yield return null;

            Assert.AreEqual(40, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(0, economy.SpecialMoney);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(100, economy.CurrentTax);
            Assert.AreEqual(3, economy.DueDay);
            Assert.AreEqual(10, farm.SeedStock, "Owner feedback: the scene farm starts with 10 starter rice seeds.");
            Assert.AreEqual(0, farm.FertilizerStock);
            Assert.AreEqual(0, farm.RiceStock);

            Canvas canvas = economyHud.transform.Find("EconomyCanvas").GetComponent<Canvas>();
            Text moneyText = GameObject.Find("EconomyCanvas/EconomyPanel/MoneyText").GetComponent<Text>();
            Text debtText = GameObject.Find("EconomyCanvas/EconomyPanel/EconomyExtras/DebtText").GetComponent<Text>();
            Text taxText = GameObject.Find("EconomyCanvas/EconomyPanel/EconomyExtras/TaxText").GetComponent<Text>();
            Text specialText = GameObject.Find("EconomyCanvas/EconomyPanel/EconomyExtras/SpecialText").GetComponent<Text>();
            Text seedsText = GameObject.Find("FarmCanvas/FarmStockPanel/SeedsText").GetComponent<Text>();
            Text riceText = GameObject.Find("FarmCanvas/FarmStockPanel/RiceText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreEqual("Money: 40", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 100 (due Day 3)", taxText.text);
            Assert.AreEqual("Special: 0", specialText.text);
            Assert.AreEqual("Seeds: 10", seedsText.text);
            Assert.AreEqual("Rice: 0", riceText.text);

            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerBuySeeds());
            yield return null;
            Assert.AreEqual(20, economy.Money);
            Assert.AreEqual(14, farm.SeedStock);
            Assert.AreEqual("Money: 20", moneyText.text);
            Assert.AreEqual("Seeds: 14", seedsText.text);

            ulong actor = nm.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // water
            yield return AdvanceNight(cycle); // Day 2 -> plot 0 ripens
            Assert.AreEqual(2, cycle.DayNumber);
            Assert.AreEqual(13, farm.SeedStock, "No free seed top-up at the start of the new day.");
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // harvest -> 4 rice
            yield return null;
            Assert.AreEqual(4, farm.RiceStock);
            Assert.AreEqual("Rice: 4", riceText.text);

            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerSellRice());
            yield return null;
            Assert.AreEqual(0, farm.RiceStock);
            Assert.AreEqual(60, economy.Money);
            Assert.AreEqual("Money: 60", moneyText.text);
            Assert.AreEqual("Rice: 0", riceText.text);

            yield return StopHost(session, nm);
            Assert.IsFalse(canvas.enabled, "Economy HUD must hide after the host leaves.");
            Assert.IsNull(economyBootstrap.ActiveEconomy);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<EconomyManager>());
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
            Assert.IsFalse(farmHud.transform.Find("FarmCanvas").GetComponent<Canvas>().enabled);
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_TaxSettlesOnDueDay_AndSpecialMoneySurvivesNight()
        {
            yield return LoadCoopScene();
            EconomyHud economyHud = UnityEngine.Object.FindFirstObjectByType<EconomyHud>();
            FarmHud farmHud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            DayNightHud dayHud = UnityEngine.Object.FindFirstObjectByType<DayNightHud>();
            Assert.IsNotNull(economyHud);
            Assert.IsNotNull(farmHud);
            Assert.IsNotNull(dayHud);
            Assert.IsTrue(TryFindSceneEconomyBootstrap(economyHud, out EconomyBootstrap economyBootstrap, out NetworkManager nm));
            Assert.IsTrue(TryFindSceneFarmBootstrap(farmHud, out FarmBootstrap farmBootstrap, out NetworkManager farmNm));
            Assert.IsTrue(TryFindSceneDayBootstrap(dayHud, out DayNightBootstrap dayBootstrap, out NetworkManager dayNm));
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(farmBootstrap);
            Assert.IsNotNull(dayBootstrap);
            Assert.AreSame(nm, farmNm);
            Assert.AreSame(nm, dayNm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned, 5f);
            FarmManager farm = farmBootstrap.ActiveFarm;
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            DayNightCycle cycle = dayBootstrap.ActiveCycle;
            yield return WaitUntil(() => economy.BoundFarm == farm && economy.BoundCycle == cycle, 3f);
            yield return null;

            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddMoney(60));
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddSpecialMoney(30));
            Assert.AreEqual(100, economy.Money);
            Assert.AreEqual(30, economy.SpecialMoney);

            yield return AdvanceNight(cycle); // Day 2
            Assert.AreEqual(2, cycle.DayNumber);
            Assert.AreEqual(1, economy.Round);
            Assert.AreEqual(100, economy.Money);
            Assert.AreEqual(0, economy.Debt);

            yield return AdvanceNight(cycle); // Day 3
            Assert.AreEqual(3, cycle.DayNumber);
            Assert.AreEqual(1, economy.Round, "Day 3 is the due day itself: the tax settles only after it ends.");
            Assert.AreEqual(100, economy.Money);
            Assert.AreEqual(0, economy.Debt);

            yield return AdvanceNight(cycle); // Day 4 -> settle round 1
            Assert.AreEqual(4, cycle.DayNumber);
            Assert.AreEqual(2, economy.Round);
            Assert.AreEqual(220, economy.CurrentTax);
            Assert.AreEqual(6, economy.DueDay);
            Assert.IsFalse(economy.RoundPaid);
            Assert.AreEqual(0, economy.Money);
            Assert.AreEqual(0, economy.Debt);
            Assert.AreEqual(0, economy.OverdueRounds);
            Assert.IsFalse(economy.IsGameOver);
            Assert.AreEqual(30, economy.SpecialMoney, "Special money survives the night and the tax settlement.");

            Text moneyText = GameObject.Find("EconomyCanvas/EconomyPanel/MoneyText").GetComponent<Text>();
            Text debtText = GameObject.Find("EconomyCanvas/EconomyPanel/EconomyExtras/DebtText").GetComponent<Text>();
            Text taxText = GameObject.Find("EconomyCanvas/EconomyPanel/EconomyExtras/TaxText").GetComponent<Text>();
            Text specialText = GameObject.Find("EconomyCanvas/EconomyPanel/EconomyExtras/SpecialText").GetComponent<Text>();
            Assert.AreEqual("Money: 0", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 220 (due Day 6)", taxText.text);
            Assert.AreEqual("Special: 30", specialText.text);

            yield return StopHost(session, nm);
        }
    }
}

