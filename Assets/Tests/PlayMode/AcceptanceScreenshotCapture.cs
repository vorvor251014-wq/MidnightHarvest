using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Manual-only ([Explicit]) capture of hand-off screenshots from the real UI in PlayMode:
    /// the text-only lobby with the Midnight Harvest Display font, the settings heading, the
    /// village rice market and the rice-buyer ShopWindow. Not part of the automatic suite; it hosts
    /// with in-memory save stores only so the player's real save files are never touched.
    /// Run with: unity command test run --mode playmode --filter AcceptanceScreenshotCapture --include-explicit true
    /// </summary>
    [Explicit]
    public class AcceptanceScreenshotCapture : InputTestFixture
    {
        private const ushort TestPort = 47973;
        private Keyboard _keyboard;
        private Mouse _mouse;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static string ShotDir
        {
            get
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots"));
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator Capture(string fileName)
        {
            string path = Path.Combine(ShotDir, fileName);
            if (File.Exists(path)) File.Delete(path);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!File.Exists(path) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(File.Exists(path), "Screenshot was not written: " + path);
            // Give the encoder a moment to finish writing the PNG.
            yield return new WaitForSecondsRealtime(0.4f);
            Debug.Log("[AcceptanceScreenshotCapture] wrote " + path);
        }

        [UnityTest]
        public IEnumerator Capture_Lobby_MainMenu_And_Settings_WithDisplayFont()
        {
            var go = new GameObject("CaptureLobby");
            go.AddComponent<LobbyHud>();
            yield return null;
            yield return null;
            yield return Capture("Font_Lobby_Main.png");

            Button settings = go.transform.Find(LobbyHud.CanvasName + "/" + LobbyHud.MainPanelName + "/" + LobbyHud.SettingsButtonName).GetComponent<Button>();
            Assert.IsNotNull(settings);
            settings.onClick.Invoke();
            yield return null;
            yield return null;
            yield return Capture("Font_Lobby_Settings.png");
            UnityEngine.Object.Destroy(go);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Capture_Village_RiceMarket_And_ShopWindow_WithDisplayFont()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
            foreach (SaveManager save in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None))
            {
                save.ConfigureServer(new MemorySaveStore());
            }

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));

            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            FarmManager farm = farmBootstrap.ActiveFarm;
            yield return WaitUntil(() => economy.BoundFarm == farm, 3f);

            NetworkPlayer player = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            EconomyInteractor interactor = player.GetComponent<EconomyInteractor>();
            yield return WaitUntil(() => interactor.BoundEconomy == economy && interactor.CursorAllowsInteraction, 3f);

            SaveFarmDto store = farm.CaptureSave();
            store.RiceStock = 3;
            Assert.IsTrue(farm.ServerRestoreState(store));
            yield return null;

            // Wide village view from the lane just past the entrance sign, looking down the
            // market lane (lanterns, houses, well and rice buyer behind the stall).
            Camera cam = player.GetComponentInChildren<Camera>(true);
            Assert.IsNotNull(cam);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -43.25f), Quaternion.Euler(0f, 180f, 0f));
            cam.transform.localRotation = Quaternion.Euler(-1f, 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Capture("Village_RiceMarket_Integrated.png");

            // Step up to the rice buyer, wait for the prompt, press E to open the existing ShopWindow.
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -44.4f), Quaternion.Euler(0f, 180f, 0f));
            cam.transform.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            yield return WaitUntil(() => interactor.CurrentPrompt.IsActionable
                && interactor.CurrentPrompt.Station == EconomyStationKind.RiceBuyer, 3f);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture("Village_RiceBuyer_Prompt.png");

            Press(_keyboard.eKey);
            yield return WaitUntil(() => interactor.IsShopOpen && interactor.CurrentShopWindow != null && interactor.CurrentShopWindow.IsOpen, 3f);
            Release(_keyboard.eKey);
            yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture("Village_RiceSell_ShopWindow.png");

            interactor.CurrentShopWindow.ClickRow(0);
            yield return WaitUntil(() => farm.RiceStock == 0 && economy.Money >= 70, 3f);
            yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture("Village_RiceSell_Sold.png");

            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening) candidate.Shutdown();
            }
            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null) UnityEngine.Object.Destroy(candidate.gameObject);
            }
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Capture_Inventory_WithManyItems_WithDisplayFont()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
            foreach (SaveManager save in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None))
            {
                save.ConfigureServer(new MemorySaveStore());
            }

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));

            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            FarmManager farm = farmBootstrap.ActiveFarm;
            yield return WaitUntil(() => economy.BoundFarm == farm, 3f);
            yield return null;

            NetworkPlayer player = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            Assert.IsNotNull(inventory);
            yield return WaitUntil(() => inventory.IsSpawned && InventoryWindow.Instance != null, 3f);

            // A rich, real PlayerInventory state for the screenshot: gear, potions, relics, parts, bag Lv 2.
            var dto = new SavePlayerDto
            {
                Slot = 0,
                ItemIds = new List<string>
                {
                    "water_sprayer", "storm_staff", "mana_root_ring",
                    "slime_gel_charm", "storm_feather_charm", "water_crab_charm",
                },
                SelectedIndex = 0,
                Mana = 60f,
                Stamina = 80f,
                ManaPotions = 2,
                BagLevel = 2,
                Hp = CombatRules.MaxHp,
                RelicFloors = new List<int> { 1, 2 },
                Parts = new List<SavePartDto>
                {
                    new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 2 },
                    new SavePartDto { Kind = MonsterPartKind.StormFeather, Count = 1 },
                },
            };
            Assert.IsTrue(inventory.ServerRestoreState(dto));
            SaveFarmDto farmDto = farm.CaptureSave();
            farmDto.RiceStock = 6;
            farmDto.SeedStock = 9;
            farmDto.FertilizerStock = 4;
            Assert.IsTrue(farm.ServerRestoreState(farmDto));
            yield return null;

            Press(_keyboard.tabKey);
            yield return WaitUntil(() => InventoryWindow.Instance.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("Inventory_WithItems.png");

            // Mid-drag capture: start dragging the first slot (Water Sprayer) and move the ghost
            // with the pointer; then release back inside the panel to cancel (no drop).
            Transform grid = InventoryWindow.Instance.transform.Find(InventoryWindow.CanvasName + "/" + InventoryWindow.PanelName + "/" + InventoryWindow.GearGridName);
            Transform slot0 = grid.Find("GearSlot_0");
            var dragHandler = slot0.GetComponent<InventorySlotDragHandler>();
            var dragEvent = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)slot0).position),
            };
            dragHandler.OnBeginDrag(dragEvent);
            dragEvent.position = new Vector2(Screen.width * 0.5f - 190f, Screen.height * 0.5f + 30f);
            dragHandler.OnDrag(dragEvent);
            yield return null;
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Capture("Inventory_Dragging.png");
            dragEvent.position = RectTransformUtility.WorldToScreenPoint(null, (Vector2)((RectTransform)InventoryWindow.Instance.transform.Find(InventoryWindow.CanvasName + "/" + InventoryWindow.PanelName)).position);
            dragHandler.OnEndDrag(dragEvent);
            yield return null;

            InventoryWindow.Instance.Close();
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening) candidate.Shutdown();
            }
            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null) UnityEngine.Object.Destroy(candidate.gameObject);
            }
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Capture_HudLayout_Day_Inventory_And_Night()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
            foreach (SaveManager save in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None))
            {
                save.ConfigureServer(new MemorySaveStore());
            }

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort));

            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            yield return WaitUntil(() => economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned, 5f);
            yield return WaitUntil(() => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned, 5f);
            yield return WaitUntil(() => nm.LocalClient != null && nm.LocalClient.PlayerObject != null, 5f);
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            FarmManager farm = farmBootstrap.ActiveFarm;
            yield return WaitUntil(() => economy.BoundFarm == farm, 3f);

            NetworkPlayer player = nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            Assert.IsNotNull(inventory);
            yield return WaitUntil(() => inventory.IsSpawned && InventoryWindow.Instance != null, 3f);

            var dto = new SavePlayerDto
            {
                Slot = 0,
                ItemIds = new List<string>
                {
                    "storm_staff", "mana_root_ring", "water_sprayer",
                    "slime_gel_charm", "storm_feather_charm", "water_crab_charm",
                },
                SelectedIndex = 0,
                Mana = 60f,
                Stamina = 80f,
                ManaPotions = 2,
                BagLevel = 2,
                Hp = CombatRules.MaxHp,
                RelicFloors = new List<int> { 1 },
                Parts = new List<SavePartDto>
                {
                    new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 2 },
                },
            };
            Assert.IsTrue(inventory.ServerRestoreState(dto));
            SaveFarmDto farmDto = farm.CaptureSave();
            farmDto.RiceStock = 6;
            farmDto.SeedStock = 9;
            farmDto.FertilizerStock = 4;
            Assert.IsTrue(farm.ServerRestoreState(farmDto));
            yield return null;
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Capture("Hud_Day.png");

            Press(_keyboard.tabKey);
            yield return WaitUntil(() => InventoryWindow.Instance.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("Inventory_WithItems.png");
            InventoryWindow.Instance.Close();
            yield return null;

            // Owner design (final): 11 fields — Field 1 is the free 24-square main field (4x6);
            // Fields 2..11 are 10 locked 4x4 fields (16 squares each) in the south-east meadow.
            Camera farmCam = player.GetComponentInChildren<Camera>(true);
            if (farmCam != null)
            {
                CharacterController cc = player.GetComponent<CharacterController>();
                bool ccWasEnabled = cc != null && cc.enabled;
                FirstPersonController fpc = player.GetComponent<FirstPersonController>();

                // 1) Field 1: wide view from the west aisle looking across the 24 free squares.
                if (ccWasEnabled) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(-14f, 0.05f, -29.8f), Quaternion.Euler(0f, 180f, 0f));
                if (fpc != null) fpc.SyncLookYaw(180f);
                farmCam.transform.localRotation = Quaternion.Euler(24f, 0f, 0f);
                Physics.SyncTransforms();
                if (ccWasEnabled) cc.enabled = true;
                yield return null;
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Capture("Farm_Field0_24.png");

                // 2) Fields 2..11: the 10 new locked fields (lightweight covers + signs).
                if (ccWasEnabled) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(58.2f, 0.05f, -32f), Quaternion.Euler(0f, 90f, 0f));
                if (fpc != null) fpc.SyncLookYaw(90f);
                farmCam.transform.localRotation = Quaternion.Euler(16f, 0f, 0f);
                Physics.SyncTransforms();
                if (ccWasEnabled) cc.enabled = true;
                yield return null;
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Capture("Farm_Field1_Locked.png");

                // 3) New walkway from the yard plaza north through the opened hedge to the castle.
                if (ccWasEnabled) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(0.2f, 0.05f, 5.0f), Quaternion.Euler(0f, 6f, 0f));
                if (fpc != null) fpc.SyncLookYaw(6f);
                farmCam.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                Physics.SyncTransforms();
                if (ccWasEnabled) cc.enabled = true;
                yield return null;
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Capture("Walkway_ToCastle.png");

                // 4) Walkway toward the shop lane (item shop fronts north of the yard).
                if (ccWasEnabled) cc.enabled = false;
                player.transform.SetPositionAndRotation(new Vector3(2.2f, 0.05f, 4.6f), Quaternion.Euler(0f, -55f, 0f));
                if (fpc != null) fpc.SyncLookYaw(-55f);
                farmCam.transform.localRotation = Quaternion.Euler(2f, 0f, 0f);
                Physics.SyncTransforms();
                if (ccWasEnabled) cc.enabled = true;
                yield return null;
                yield return new WaitForSecondsRealtime(0.6f);
                yield return Capture("Walkway_ToShops.png");
            }

            // Owner feedback: in-game Settings window opened from the HUD Settings button.
            GameSettingsWindow settings = GameSettingsWindow.Ensure();
            settings.Open(inventory);
            yield return null;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Capture("Settings_InGame.png");
            settings.ClickClose();
            yield return null;
            yield return new WaitForSecondsRealtime(0.2f);

            // Night: let the day timer expire so the HUD shows the moon/day-night state in the dungeon.
            DayNightCycle cycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (cycle != null)
            {
                cycle.ServerConfigureDayDuration(0.25f);
                yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night, 5f);
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Capture("Hud_Night.png");

                // Night walkway view: same yard-to-castle pose as Walkway_ToCastle.png under night lighting.
                Camera nightCam = player.GetComponentInChildren<Camera>(true);
                if (nightCam != null)
                {
                    CharacterController nightCc = player.GetComponent<CharacterController>();
                    bool nightCcWasEnabled = nightCc != null && nightCc.enabled;
                    FirstPersonController nightFpc = player.GetComponent<FirstPersonController>();
                    if (nightCcWasEnabled) nightCc.enabled = false;
                    player.transform.SetPositionAndRotation(new Vector3(0.2f, 0.05f, 5.0f), Quaternion.Euler(0f, 6f, 0f));
                    if (nightFpc != null) nightFpc.SyncLookYaw(6f);
                    nightCam.transform.localRotation = Quaternion.Euler(6f, 0f, 0f);
                    Physics.SyncTransforms();
                    if (nightCcWasEnabled) nightCc.enabled = true;
                    yield return null;
                    yield return new WaitForSecondsRealtime(0.6f);
                    yield return Capture("Walkway_ToCastle_Night.png");
                }
            }

            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening) candidate.Shutdown();
            }
            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null) UnityEngine.Object.Destroy(candidate.gameObject);
            }
            yield return null;
            yield return null;
        }
    }
}

