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
    public class FarmSceneTests
    {
        private const ushort TestPort = 47831;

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
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_LocalPlayerInsideOwnCapsule_StillGetsPromptAndInteracts()
        {
            yield return LoadCoopScene();
            FarmHud hud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            Assert.IsTrue(TryFindSceneFarmBootstrap(hud, out FarmBootstrap fb, out NetworkManager nm));
            NetworkSession session = nm.GetComponent<NetworkSession>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => fb.ActiveFarm != null && fb.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            yield return null;

            FarmManager farm = fb.ActiveFarm;
            farm.ServerAddSeeds(8);
            // Chessboard expansion: plots start partly locked (4 of 8). Open the whole board so this
            // raycast regression can keep targeting Plot_4 (index 4).
            Assert.AreEqual(FarmRules.InitialUnlockedPlotCount, farm.UnlockedPlotCount, "Board starts with the free Field 1 (24 squares).");
            Assert.IsTrue(farm.ServerSetUnlockedFields(farm.FieldCount));
            NetworkPlayer player = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            FarmInteractor interactor = player.GetComponent<FarmInteractor>();
            Assert.IsNotNull(interactor);
            Assert.IsTrue(interactor.IsOwner);
            CharacterController cc = player.GetComponent<CharacterController>();
            Assert.IsTrue(cc.enabled, "Owner CharacterController must be active for this regression test.");

            // Stand on the row in front of Plot_4 (index 4, "Plot 5") with an upright root and a
            // camera pitched down like the FirstPersonController, then let physics sync the capsule
            // directly under the camera (eye 1.62 m sits inside the 1.8 m capsule).
            Vector3 plot4Pos = fb.Views[4].transform.position;
            // Stand in the walkable aisle just north of Plot_4 and look down at it.
            player.transform.SetPositionAndRotation(new Vector3(plot4Pos.x, 0.03f, plot4Pos.z + 1.05f), Quaternion.Euler(0f, 180f, 0f));
            Camera cam = player.GetComponentInChildren<Camera>(true);
            cam.transform.localRotation = Quaternion.Euler(52f, 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return new WaitForSeconds(0.3f);

            // Precondition: the camera sits inside the local player's own CharacterController capsule.
            // A raw Physics.Raycast started inside a CharacterController is allowed to miss it (PhysX
            // overlap rules vary between runs), which is exactly why the interactor must ignore the
            // player's own colliders instead of relying on the raw ray alone.
            string playerDiag = "player=" + player.transform.position + " camLocal=" + cam.transform.localPosition
                + " camWorld=" + cam.transform.position + " ccBounds=" + cc.bounds;
            Assert.IsTrue(cc.bounds.Contains(cam.transform.position),
                "Precondition: the camera starts inside the local player's own CharacterController. " + playerDiag);
            Ray ray = new Ray(cam.transform.position, cam.transform.forward);
            Physics.Raycast(ray, out RaycastHit selfHit, 4f, ~0, QueryTriggerInteraction.Ignore);

            FarmPrompt prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget, "The local player's own CharacterController must never block the farm raycast. rawHit="
                + (selfHit.collider != null ? selfHit.collider.name + "@" + selfHit.distance.ToString("F3") : "none") + " " + playerDiag);
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual(4, prompt.PlotIndex);
            Assert.AreEqual(FarmAction.Sow, prompt.Action);
            Assert.AreEqual("Field 1 · Square 5: [E] Sow seed", prompt.Text);
            Assert.IsTrue(interactor.TryInteract());
            yield return WaitUntil(() => farm.GetPlot(4).Stage == FarmPlotStage.Seeded, 2f);
            Assert.AreEqual(17, farm.SeedStock, "10 starter seeds + 8 added - 1 sown.");

            // Looking straight down at the floor (a non-plot solid) must still block the prompt.
            cam.transform.localRotation = Quaternion.Euler(85f, 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            prompt = interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget, "Non-plot solids must still block the farm prompt.");
            Assert.IsFalse(interactor.TryInteract());

            yield return StopHost(session, nm);
        }

        [UnityTest]
        public IEnumerator Scene_HasFarmWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            FarmHud hud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            Assert.IsNotNull(hud, "FarmHud missing from Coop_Test.");
            Assert.IsTrue(TryFindSceneFarmBootstrap(hud, out FarmBootstrap bootstrap, out NetworkManager nm),
                "FarmBootstrap wired to the scene's FarmHud missing from Coop_Test.");
            Assert.IsNotNull(bootstrap, "FarmBootstrap missing from Coop_Test.");
            Assert.IsNotNull(nm, "FarmBootstrap must sit on the NetworkManager object.");
            Assert.AreSame(hud, bootstrap.Hud);
            Assert.AreEqual(184, bootstrap.Views.Length, "FarmBootstrap must be wired to all 184 squares (11 fields).");
            Assert.AreEqual(0, bootstrap.FieldCovers.Length, "Approved art uses FarmPlotView LockOverlay toggles (no separate cover views).");
            for (int i = 0; i < 24; i++)
            {
                FarmPlotView view = bootstrap.Views[i];
                Assert.IsNotNull(view, "FarmPlotView missing at index " + i);
                Assert.AreEqual(i, view.PlotIndex);
                Assert.AreEqual("Plot_" + i, view.name, "Field_0 square names are Plot_i.");
                Assert.IsNotNull(GameObject.Find("Farm/Field_0/Plots/Plot_" + i), "Missing Farm/Field_0/Plots/Plot_" + i);
                Assert.IsNotNull(view.GetComponent<BoxCollider>(), "Each square needs a BoxCollider for FPS raycast interaction.");
                Assert.IsFalse(view.IsCropVisible, "Squares must start with no visible crop.");
                Assert.IsNull(view.transform.Find("LockOverlay"), "Field_0 is free: no LockOverlay art.");
            }

            for (int i = 24; i < 184; i++)
            {
                FarmPlotView view = bootstrap.Views[i];
                Assert.IsNotNull(view, "FarmPlotView missing at index " + i);
                Assert.AreEqual(i, view.PlotIndex, "Views are ordered by square index.");
                Assert.IsNotNull(view.GetComponent<BoxCollider>(), "New field squares need a BoxCollider for FPS raycast interaction.");
                Assert.IsFalse(view.IsCropVisible, "Locked new-field squares start with no visible crop.");
                int field = FarmRules.FieldIndexForSquare(i);
                int local = FarmRules.LocalSquareIndex(i);
                Assert.AreEqual("Field_" + field, view.transform.parent.parent.name, "Square " + i + " lives under Farm/Field_" + field + "/Plots.");
                Assert.AreEqual("Plots", view.transform.parent.name);
                Assert.AreEqual("Plot_" + local, view.name, "Square " + i + " uses row-major Plot_local naming.");
                Assert.IsNotNull(view.transform.Find("LockOverlay"), "Locked field square " + i + " carries the moss LockOverlay.");
            }

            Assert.IsNotNull(GameObject.Find("Farm/Field_1/Plots/Plot_0/LockOverlay/FieldLockSign"), "Field_1 carries its big FieldLockSign under Plot_0 LockOverlay.");
            Canvas canvas = hud.transform.Find("FarmCanvas").GetComponent<Canvas>();
            Assert.IsFalse(canvas.enabled, "Farm HUD must stay hidden before a host starts.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>(), "FarmManager must only exist after hosting starts.");

            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab, "PlayerPrefab missing.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<FarmInteractor>(), "NetworkPlayer prefab must carry FarmInteractor.");
            bool farmPrefabRegistered = false;
            foreach (NetworkPrefab entry in nm.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry.Prefab != null && entry.Prefab.GetComponent<FarmManager>() != null)
                {
                    farmPrefabRegistered = true;
                    break;
                }
            }

            Assert.IsTrue(farmPrefabRegistered, "FarmManager prefab must be registered on NetworkManager.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SpawnsFarm_BindsViewsAndHud_AndCleansUpOnLeave()
        {
            yield return LoadCoopScene();
            FarmHud hud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            Assert.IsNotNull(hud);
            Assert.IsTrue(TryFindSceneFarmBootstrap(hud, out FarmBootstrap bootstrap, out NetworkManager nm),
                "FarmBootstrap wired to the scene's FarmHud missing from Coop_Test.");
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => bootstrap.ActiveFarm != null && bootstrap.ActiveFarm.IsSpawned, 5f);
            yield return null;

            FarmManager farm = bootstrap.ActiveFarm;
            Assert.AreEqual(184, farm.PlotCount);
            for (int i = 0; i < 184; i++) Assert.AreEqual(FarmPlotState.Empty, farm.GetPlot(i));
            Assert.AreEqual(10, farm.SeedStock, "Owner feedback: new runs start with 10 starter rice seeds.");
            Assert.AreEqual(0, farm.FertilizerStock);
            Assert.AreEqual(0, farm.RiceStock);

            Canvas canvas = hud.transform.Find("FarmCanvas").GetComponent<Canvas>();
            Text seedsText = GameObject.Find("FarmCanvas/FarmStockPanel/SeedsText").GetComponent<Text>();
            Text fertilizerText = GameObject.Find("FarmCanvas/FarmStockPanel/FertilizerText").GetComponent<Text>();
            Text riceText = GameObject.Find("FarmCanvas/FarmStockPanel/RiceText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreEqual("Seeds: 10", seedsText.text);
            Assert.AreEqual("Fertilizer: 0", fertilizerText.text);
            Assert.AreEqual("Rice: 0", riceText.text);
            farm.ServerAddSeeds(8);
            farm.ServerAddFertilizer(2);
            yield return null;
            Assert.AreEqual("Seeds: 18", seedsText.text);
            Assert.AreEqual("Fertilizer: 2", fertilizerText.text);
            foreach (FarmPlotView view in bootstrap.Views) Assert.AreSame(farm, view.BoundFarm, "Bootstrap must bind every plot view.");

            ulong actor = nm.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // sow
            yield return null;
            Assert.AreEqual(FarmPlotStage.Seeded, bootstrap.Views[0].AppliedStage);
            Assert.IsTrue(bootstrap.Views[0].IsCropVisible);
            Assert.AreEqual("Seeds: 17", seedsText.text);

            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // fertilize
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // harvest
            yield return null;
            Assert.AreEqual("Fertilizer: 1", fertilizerText.text);
            Assert.AreEqual("Rice: 6", riceText.text);
            Assert.AreEqual(FarmPlotStage.Empty, bootstrap.Views[0].AppliedStage);
            Assert.IsFalse(bootstrap.Views[0].IsCropVisible);

            yield return StopHost(session, nm);
            Assert.IsFalse(canvas.enabled, "Farm HUD must hide after the host leaves.");
            Assert.IsNull(bootstrap.ActiveFarm);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<FarmManager>());
            foreach (FarmPlotView view in bootstrap.Views)
            {
                Assert.IsNull(view.BoundFarm, "Views must unbind when the farm despawns.");
                Assert.AreEqual(FarmPlotStage.Empty, view.AppliedStage);
                Assert.IsFalse(view.IsCropVisible);
            }
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_NightClosesFarm_AndNightToDayGrowsWateredPlots()
        {
            yield return LoadCoopScene();
            FarmHud farmHud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            DayNightHud dayHud = UnityEngine.Object.FindFirstObjectByType<DayNightHud>();
            Assert.IsNotNull(farmHud);
            Assert.IsNotNull(dayHud);
            Assert.IsTrue(TryFindSceneFarmBootstrap(farmHud, out FarmBootstrap farmBootstrap, out NetworkManager farmManager),
                "FarmBootstrap wired to the scene's FarmHud missing from Coop_Test.");
            Assert.IsTrue(TryFindSceneDayBootstrap(dayHud, out DayNightBootstrap dayBootstrap, out NetworkManager dayManager),
                "DayNightBootstrap wired to the scene's DayNightHud missing from Coop_Test.");
            Assert.AreSame(farmManager, dayManager);
            NetworkManager nm = farmManager;
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(nm);
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned, 5f);
            FarmManager farm = farmBootstrap.ActiveFarm;
            DayNightCycle cycle = dayBootstrap.ActiveCycle;
            yield return WaitUntil(() => farm.BoundCycle == cycle, 3f);
            yield return null;
            farm.ServerAddSeeds(8);

            ulong actor = nm.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // plot 0: sow
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(0, actor)); // plot 0: water
            Assert.AreEqual(FarmActionResult.Ok, farm.ServerInteract(1, actor)); // plot 1: sow only
            Assert.AreEqual(16, farm.SeedStock);

            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 3f);
            yield return null;
            Assert.IsFalse(farm.IsFarmOpen, "Night must close the farm.");
            Assert.AreEqual(FarmActionResult.FarmClosed, farm.ServerInteract(2, actor));
            Assert.AreEqual(FarmPlotState.Empty, farm.GetPlot(2));
            Assert.AreEqual(FarmPlotStage.Watered, farmBootstrap.Views[0].AppliedStage, "Crops wait overnight, they do not ripen at nightfall.");

            cycle.ServerConfigureDayDuration(10f);
            Assert.IsTrue(cycle.ServerEndNight());
            yield return null;
            Assert.IsTrue(farm.IsFarmOpen);
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Grown, false), farm.GetPlot(0));
            Assert.AreEqual(new FarmPlotState(FarmPlotStage.Seeded, false), farm.GetPlot(1));
            Assert.AreEqual(FarmPlotStage.Grown, farmBootstrap.Views[0].AppliedStage);
            Assert.AreEqual("Seeds: 16", GameObject.Find("FarmCanvas/FarmStockPanel/SeedsText").GetComponent<Text>().text, "NightToDay no longer tops up free seeds.");
            Assert.AreEqual("Fertilizer: 0", GameObject.Find("FarmCanvas/FarmStockPanel/FertilizerText").GetComponent<Text>().text);

            yield return StopHost(session, nm);
        }

        [UnityTest]
        public IEnumerator Host_LockedPlot_ShowsLockedPrompt_OpensExpansionWindow_AndBuyingUnlocksNextPlot()
        {
            yield return LoadCoopScene();
            FarmHud hud = UnityEngine.Object.FindFirstObjectByType<FarmHud>();
            Assert.IsTrue(TryFindSceneFarmBootstrap(hud, out FarmBootstrap fb, out NetworkManager nm));
            NetworkSession session = nm.GetComponent<NetworkSession>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));
            yield return WaitUntil(() => fb.ActiveFarm != null && fb.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            yield return null;

            FarmManager farm = fb.ActiveFarm;
            EconomyManager economy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            Assert.IsNotNull(economy, "EconomyManager must be spawned by the scene bootstrap.");
            float econDeadline = Time.realtimeSinceStartup + 3f;
            while (!(economy.IsSpawned && economy.BoundFarm == farm) && Time.realtimeSinceStartup < econDeadline) yield return null;
            Assert.IsTrue(economy.IsSpawned && economy.BoundFarm == farm, "Economy not bound to farm: spawned=" + economy.IsSpawned + " bound=" + (economy.BoundFarm != null ? economy.BoundFarm.name : "null") + " same=" + (economy.BoundFarm == farm));

            NetworkPlayer player = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            FarmInteractor interactor = player.GetComponent<FarmInteractor>();
            Assert.IsNotNull(interactor);
            Assert.AreEqual(1, farm.UnlockedFieldCount, "Only Field 1 is free at start.");
            Assert.AreEqual(24, farm.UnlockedPlotCount, "Field 1 = 4x6 = 24 free squares.");
            Assert.IsTrue(farm.IsPlotUnlocked(0));
            Assert.IsTrue(farm.IsPlotUnlocked(23), "The last Field 1 square is free too.");
            Assert.IsFalse(farm.IsPlotUnlocked(24), "Field 2 (square 24) starts locked.");
            Assert.IsFalse(fb.Views[0].IsLockOverlayVisible, "Free Field 1 squares never show the locked overlay.");
            Assert.IsFalse(fb.Views[24].IsCropVisible, "Locked field squares never show a crop.");
            Assert.IsTrue(fb.Views[24].IsLockOverlayVisible, "Locked Field_1 squares show the moss LockOverlay art.");
            Assert.IsTrue(fb.Views[39].IsLockOverlayVisible, "All 16 squares of Field_1 (UI Field 2/11) are locked together.");
            Assert.IsFalse(fb.Views[0].IsLockOverlayVisible, "Field_0 is free: no lock overlay.");
            Assert.IsFalse(fb.Views[23].IsLockOverlayVisible);

            // Look down at the first locked square (Field 2 · Square 1, plot index 24) from just
            // north of the field (same camera pose as the capsule test).
            Vector3 lockedSquarePos = fb.Views[24].transform.position;
            player.transform.SetPositionAndRotation(new Vector3(lockedSquarePos.x, 0.03f, lockedSquarePos.z + 1.05f), Quaternion.Euler(0f, 180f, 0f));
            Camera cam = player.GetComponentInChildren<Camera>(true);
            cam.transform.localRotation = Quaternion.Euler(52f, 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return new WaitForSeconds(0.3f);

            FarmPrompt prompt = interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(24, prompt.PlotIndex);
            Assert.AreEqual(FarmActionResult.PlotLocked, prompt.Status);
            Assert.IsFalse(prompt.IsActionable, "Locked fields cannot be farmed.");
            Assert.AreEqual("Field 2/11 locked — [E] Buy Field 2/11 (16 squares): 120", prompt.Text);
            Assert.AreEqual("Field 2/11 locked — [E] Buy Field 2/11 (16 squares): 120", hud.PromptText);
            Assert.AreEqual(FarmActionResult.PlotLocked, farm.ServerInteract(24, nm.LocalClientId), "Server rejects farming on a locked field.");
            Assert.AreEqual(FarmPlotState.Empty, farm.GetPlot(24));

            // Starting money is 40 < 120: E opens the expansion window, the Buy row is disabled.
            Assert.IsTrue(interactor.TryInteract(), "E on a locked field opens the expansion window.");
            Assert.IsTrue(interactor.IsShopOpen);
            ShopWindow window = interactor.CurrentShopWindow;
            Assert.IsNotNull(window);
            Assert.AreEqual("Farm Expansion", window.TitleText);
            Assert.AreEqual("Buy Field 2/11 (16 squares) - 120", window.GetRowLabel(0));
            Assert.AreEqual("Buy", window.GetRowButtonLabel(0));
            Assert.IsFalse(window.IsRowEnabled(0), "Cannot buy without enough money.");
            window.ClickRow(0);
            yield return null;
            Assert.AreEqual(1, farm.UnlockedFieldCount);
            Assert.AreEqual(40, economy.Money);

            // Add money: the row becomes live and clicking Buy unlocks the whole Field 2 server-side.
            Assert.AreEqual(EconomyActionResult.Ok, economy.ServerAddMoney(100));
            yield return null;
            window = interactor.CurrentShopWindow;
            Assert.AreEqual("Farm Expansion", window.TitleText);
            Assert.IsTrue(window.IsRowEnabled(0), "Buy row enabled once money >= price.");
            Assert.IsTrue(window.InfoText.Contains("Money: 140"));
            Assert.IsTrue(window.InfoText.Contains("Fields 1 / 11"));
            Assert.IsTrue(window.InfoText.Contains("Squares 24 / 184"));
            window.ClickRow(0);
            float buyDeadline = Time.realtimeSinceStartup + 3f;
            while (!(farm.UnlockedFieldCount == 2 && economy.Money == 20) && Time.realtimeSinceStartup < buyDeadline) yield return null;
            Assert.IsTrue(farm.UnlockedFieldCount == 2 && economy.Money == 20, "Buy did not unlock Field 2: fields=" + farm.UnlockedFieldCount + " money=" + economy.Money + " shopOpen=" + interactor.IsShopOpen);
            yield return null;
            Assert.IsTrue(farm.IsPlotUnlocked(24));
            Assert.IsTrue(farm.IsPlotUnlocked(39), "All 16 squares of Field 2 unlock together.");
            Assert.IsFalse(farm.IsPlotUnlocked(40), "Field 3 is still locked.");
            Assert.AreEqual(40, farm.UnlockedPlotCount);
            Assert.IsFalse(fb.Views[24].IsLockOverlayVisible, "The bought field's LockOverlay (moss + sign) hides.");
            Assert.IsFalse(fb.Views[39].IsLockOverlayVisible, "All 16 squares of the bought field hide their LockOverlay.");
            Assert.IsTrue(fb.Views[40].IsLockOverlayVisible, "Field_2 stays locked until bought.");
            window = interactor.CurrentShopWindow;
            if (window != null && window.IsOpen)
            {
                Assert.AreEqual("Buy Field 3/11 (16 squares) - 180", window.GetRowLabel(0));
                Assert.IsFalse(window.IsRowEnabled(0), "Next field costs 180, money is 20.");
                Assert.IsTrue(window.InfoText.Contains("Fields 2 / 11"));
                Assert.IsTrue(window.InfoText.Contains("Squares 40 / 184"));
                window.ClickClose();
                yield return null;
            }

            yield return null;
            yield return null;
            Assert.IsFalse(interactor.IsShopOpen, "Interactor leaves the shop state once the window closes.");
            yield return StopHost(session, nm);
        }
    }
}




