using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class CraftingStationTests : InputTestFixture
    {
        private const ushort TestPort = 47955;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _tableGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private FirstPersonController _fpc;
        private CraftingStationController _controller;
        private CraftingHud _hud;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(bool withTable)
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, false, false);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(100, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            if (withTable)
            {
                GameObject tablePrefab = Resources.Load<GameObject>("Crafting/CraftingTable");
                Assert.IsNotNull(tablePrefab, "Missing Resources/Crafting/CraftingTable.prefab (run ChromaDemo/Plan8/Rebuild Plan 8 Prefabs).");
                _tableGo = UnityEngine.Object.Instantiate(tablePrefab, Vector3.zero, Quaternion.identity);
                _tableGo.name = "TestCraftingTable";
                _controller = _tableGo.GetComponent<CraftingStationController>();
                _hud = _tableGo.GetComponentInChildren<CraftingHud>(true);
                Assert.IsNotNull(_controller);
                Assert.IsNotNull(_hud);
                Physics.SyncTransforms();
            }
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _inventory = null;
            _fpc = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null || _fpc == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _inventory = _player.GetComponent<PlayerInventory>();
                    _fpc = _player.GetComponent<FirstPersonController>();
                }
                if (_player == null || _inventory == null || _fpc == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_fpc, "FirstPersonController missing on NetworkPlayer prefab.");
            yield return WaitUntil(() => _inventory.IsSpawned && _fpc.IsCursorLocked, 3f);
            yield return null;
        }

        private void PlacePlayer(Vector3 position, float yaw, float pitch)
        {
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            Physics.SyncTransforms();
        }

        private void FaceTable()
        {
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_tableGo != null) UnityEngine.Object.Destroy(_tableGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (CraftingStationController leftover in UnityEngine.Object.FindObjectsByType<CraftingStationController>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Prefabs_ExistWithContract_AndCraftingWorksWithoutTableInScene()
        {
            // Loose table without any session/player must stay silent and never throw.
            var loose = new GameObject("LooseTable");
            loose.AddComponent<BoxCollider>();
            loose.AddComponent<CraftingTableView>();
            CraftingStationController looseController = loose.AddComponent<CraftingStationController>();
            yield return null;
            Assert.IsFalse(looseController.RefreshPrompt().HasTarget);
            Assert.IsFalse(looseController.IsPanelOpen);
            Assert.IsFalse(looseController.TryInteract());
            UnityEngine.Object.Destroy(loose);
            yield return null;

            GameObject tablePrefab = Resources.Load<GameObject>("Crafting/CraftingTable");
            Assert.IsNotNull(tablePrefab, "Missing Resources/Crafting/CraftingTable.prefab (run ChromaDemo/Plan8/Rebuild Plan 8 Prefabs).");
            Assert.AreEqual("CraftingTable", tablePrefab.name);
            BoxCollider box = tablePrefab.GetComponent<BoxCollider>();
            Assert.IsNotNull(box);
            Assert.AreEqual(new Vector3(0f, 0.5f, 0f), box.center);
            Assert.AreEqual(new Vector3(1.6f, 1.0f, 0.9f), box.size);
            Assert.IsFalse(box.isTrigger);
            CraftingTableView marker = tablePrefab.GetComponent<CraftingTableView>();
            Assert.IsNotNull(marker);
            Assert.AreEqual("workbench", marker.StationId);
            Assert.IsNotNull(tablePrefab.GetComponent<CraftingStationController>());
            Assert.IsNotNull(tablePrefab.GetComponentInChildren<CraftingHud>(true));
            Transform body = tablePrefab.transform.Find("Body");
            Assert.IsNotNull(body);
            Assert.IsNull(body.GetComponent<Collider>(), "Body is visual only; the root BoxCollider is the interaction target.");
            Assert.IsNotNull(body.GetComponent<MeshRenderer>());

            GameObject altarPrefab = Resources.Load<GameObject>("Ending/RoyalAltar");
            Assert.IsNotNull(altarPrefab, "Missing Resources/Ending/RoyalAltar.prefab");
            BoxCollider altarBox = altarPrefab.GetComponent<BoxCollider>();
            Assert.IsNotNull(altarBox);
            Assert.AreEqual(new Vector3(0f, 0.8f, 0f), altarBox.center);
            Assert.AreEqual(new Vector3(2.4f, 1.6f, 1.2f), altarBox.size);
            Assert.IsFalse(altarBox.isTrigger);
            Assert.IsNotNull(altarPrefab.GetComponent<DungeonFinaleAltarView>());
            Assert.IsNotNull(altarPrefab.transform.Find("Body"));

            // No table in the scene: the server crafting API still works.
            StartHost(withTable: false);
            yield return WaitForPlayer();
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerCraft("mana_tonic"));
            Assert.AreEqual(1, _inventory.ManaPotions);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Prompt_LookingAtTable_OpensPanel_BlocksInputAndUnlocksCursor_EscCloses()
        {
            StartHost(withTable: true);
            yield return WaitForPlayer();
            FaceTable();
            yield return WaitUntil(() => _controller.RefreshPrompt().IsActionable, 3f);
            Assert.AreEqual("Workbench: [E] Open crafting", _controller.CurrentPrompt.Text);
            Assert.IsTrue(_hud.IsPromptVisible);
            Assert.AreEqual("Workbench: [E] Open crafting", _hud.PromptText);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => _controller.IsPanelOpen, 3f);
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsTrue(_hud.IsOpen, "Opening the table must show the crafting panel.");
            Assert.IsTrue(_fpc.IsInputBlocked);
            Assert.IsFalse(_fpc.IsCursorLocked);
            Assert.IsFalse(_hud.IsPromptVisible);

            Press(_keyboard.escapeKey);
            yield return WaitUntil(() => !_controller.IsPanelOpen, 3f);
            Release(_keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(_hud.IsOpen);
            Assert.IsFalse(_fpc.IsInputBlocked);
            Assert.IsTrue(_fpc.IsCursorLocked);
        }

        [UnityTest]
        public IEnumerator Panel_ClickRow_CraftsThroughServer_AndRowRefreshes()
        {
            StartHost(withTable: true);
            yield return WaitForPlayer();
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
            Assert.IsTrue(_controller.OpenPanel());
            yield return null;
            int tonicRow = RecipeDatabase.IndexOf("mana_tonic");
            int charmRow = RecipeDatabase.IndexOf("slime_gel_charm");
            Assert.AreEqual(6, _hud.RowCount);
            Assert.AreEqual(2, tonicRow);
            Assert.IsTrue(_hud.IsRowActionable(tonicRow));
            Assert.AreEqual("Mana Tonic (Mana Slime Gel x2 -> Mana Potion x1)", _hud.GetRowText(tonicRow));
            Assert.IsFalse(_hud.IsRowActionable(charmRow));
            Assert.AreEqual("Slime Gel Charm: Need Mana Slime Gel x3 + Rice x2", _hud.GetRowText(charmRow));
            StringAssert.StartsWith("Parts: Gel 2  Feather 0  Shell 0  Shard 0  |  Rice 0  |  Weight 1.0/10.0", _hud.InventoryText);

            _hud.ClickRow(tonicRow);
            yield return WaitUntil(() => _inventory.ManaPotions == 1, 3f);
            Assert.AreEqual(0, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            yield return null;
            Assert.IsFalse(_hud.IsRowActionable(tonicRow));
            Assert.AreEqual("Mana Tonic: Need Mana Slime Gel x2", _hud.GetRowText(tonicRow));

            _hud.ClickRow(tonicRow); // not actionable: clicking must do nothing
            yield return null;
            Assert.AreEqual(1, _inventory.ManaPotions);

            _hud.ClickClose();
            yield return WaitUntil(() => !_controller.IsPanelOpen, 3f);
            yield return null;
            Assert.IsFalse(_hud.IsOpen);
            Assert.IsTrue(_fpc.IsCursorLocked);
            Assert.IsFalse(_fpc.IsInputBlocked);
        }

        [UnityTest]
        public IEnumerator Panel_ClosesWhenPlayerIsTeleportedAway_AndRestoresInput()
        {
            StartHost(withTable: true);
            yield return WaitForPlayer();
            Assert.IsTrue(_controller.OpenPanel());
            yield return null;
            Assert.IsTrue(_controller.IsPanelOpen);
            Assert.IsTrue(_fpc.IsInputBlocked);

            // Nightfall teleports the player into the dungeon: the workbench panel must close and release input.
            PlacePlayer(new Vector3(50f, 0.05f, 50f), 0f, 0f);
            yield return null;
            yield return null;
            Assert.IsFalse(_controller.IsPanelOpen, "The panel must close when the player leaves the table.");
            Assert.IsFalse(_hud.IsOpen);
            Assert.IsFalse(_fpc.IsInputBlocked);
            Assert.IsTrue(_fpc.IsCursorLocked);
        }

        [UnityTest]
        public IEnumerator Panel_GameOver_ShowsClosedPrompt_NotActionable_AndRowsShowClosed()
        {
            StartHost(withTable: true);
            yield return WaitForPlayer();
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerTriggerWipe());
            FaceTable();
            yield return WaitUntil(() => _controller.RefreshPrompt().HasTarget, 3f);
            CraftPrompt prompt = _controller.CurrentPrompt;
            Assert.AreEqual(ItemActionResult.GameOver, prompt.Status);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual("Shop closed - game over", prompt.Text);
            Assert.IsFalse(_controller.TryInteract());
            Press(_keyboard.eKey);
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsFalse(_controller.IsPanelOpen, "E must not open the panel while game over.");

            Assert.IsFalse(_controller.TryInteract());
            Assert.IsTrue(_controller.OpenPanel()); // direct open is still safe; nothing can be crafted
            yield return null;
            Assert.AreEqual("Shop closed - game over", _hud.GetRowText(RecipeDatabase.IndexOf("mana_tonic")));
            Assert.IsFalse(_hud.IsRowActionable(RecipeDatabase.IndexOf("mana_tonic")));
            _hud.ClickRow(RecipeDatabase.IndexOf("mana_tonic"));
            yield return null;
            Assert.AreEqual(0, _inventory.ManaPotions);
            Assert.AreEqual(2, _inventory.CountOfPart(MonsterPartKind.ManaSlimeGel));
            _controller.ClosePanel();
            yield return null;
        }

        [UnityTest]
        public IEnumerator OutOfRange_FacingAway_AndCursorUnlocked_GiveNoPrompt()
        {
            StartHost(withTable: true);
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // facing away from the table
            yield return null;
            Assert.IsFalse(_controller.RefreshPrompt().HasTarget);
            Assert.IsFalse(_controller.TryInteract());

            PlacePlayer(new Vector3(0f, 0.05f, 7f), 180f, 15f); // table is 7 m away (> 4 m range)
            yield return null;
            Assert.IsFalse(_controller.RefreshPrompt().HasTarget);
            Assert.IsFalse(_controller.TryInteract());
            Press(_keyboard.eKey);
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsFalse(_controller.IsPanelOpen);

            FaceTable();
            yield return WaitUntil(() => _controller.RefreshPrompt().IsActionable, 3f);
            _fpc.UnlockCursor(); // Esc unlocks the cursor
            yield return null;
            Assert.IsFalse(_controller.RefreshPrompt().HasTarget);
            Assert.IsFalse(_controller.TryInteract());
            Press(_keyboard.eKey);
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsFalse(_controller.IsPanelOpen);
            _fpc.LockCursor();
        }
    }
}
