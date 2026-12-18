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
    public class EconomyInteractorTests : InputTestFixture
    {
        private const ushort TestPort = 47905;
        private Keyboard _keyboard;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _stationGo;
        private GameObject _floorGo;
        private GameObject _obstacleGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private NetworkPlayer _player;
        private EconomyInteractor _interactor;
        private EconomyStationView _station;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost(int startingMoney = EconomyRules.StartingMoney)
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

            _stationGo = new GameObject("TestStation");
            _stationGo.transform.position = Vector3.zero;
            BoxCollider stationCollider = _stationGo.AddComponent<BoxCollider>();
            stationCollider.center = new Vector3(0f, 0.8f, 0f);
            stationCollider.size = new Vector3(1.4f, 1.6f, 1.4f);
            _station = _stationGo.AddComponent<EconomyStationView>();
            _station.Configure(EconomyStationKind.SeedShop);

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
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _interactor = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _interactor == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null) _interactor = _player.GetComponent<EconomyInteractor>();
                if (_player == null || _interactor == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_interactor, "EconomyInteractor missing on NetworkPlayer prefab.");
            Assert.IsTrue(_interactor.IsOwner);
            yield return WaitUntil(() => _interactor.CursorAllowsInteraction, 3f);
            yield return WaitUntil(() => _economy.BoundFarm == _farm, 3f);
        }

        private void PlacePlayer(Vector3 position, float yaw, float pitch)
        {
            _player.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            Physics.SyncTransforms();
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_stationGo != null) UnityEngine.Object.Destroy(_stationGo);
            if (_obstacleGo != null) UnityEngine.Object.Destroy(_obstacleGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_NoTarget_ReturnsNone()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // facing +Z, away from the station at the origin
            yield return null;
            EconomyPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual("", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(10, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator Interact_SeedShop_BuysSeeds_ThroughCameraRaycast()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f); // look down at the station
            yield return null;

            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget, "Camera raycast must hit the station collider.");
            Assert.AreEqual(EconomyStationKind.SeedShop, prompt.Station);
            Assert.AreEqual(EconomyActionResult.Ok, prompt.Status);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", prompt.Text);

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(20, _economy.Money);
            Assert.AreEqual(14, _farm.SeedStock);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(18, _farm.SeedStock);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, prompt.Status);
            Assert.AreEqual("Seed stall: Not enough money (need 20)", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(18, _farm.SeedStock);
        }

        [UnityTest]
        public IEnumerator PressE_LookingAtSeedShop_OpensShopWindow_AndBuyButtonBuysSeeds()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.Station == EconomyStationKind.SeedShop, 3f);

            Press(_keyboard.eKey);
            yield return WaitUntil(() => _interactor.IsShopOpen && _interactor.CurrentShopWindow != null && _interactor.CurrentShopWindow.IsOpen, 3f);
            Release(_keyboard.eKey);
            yield return null;
            ShopWindow window = _interactor.CurrentShopWindow;
            FirstPersonController fpc = _player.GetComponent<FirstPersonController>();
            Assert.AreEqual(40, _economy.Money, "E only opens the trade window.");
            Assert.AreEqual(10, _farm.SeedStock, "E must not buy seeds immediately (starting stock is 10).");
            Assert.IsFalse(fpc.IsCursorLocked, "Shop window unlocks the cursor.");
            Assert.IsTrue(fpc.IsInputBlocked, "Shop window blocks movement input.");
            Assert.AreEqual("Seed Stall", window.TitleText);
            Assert.AreEqual(1, window.RowCount);
            Assert.AreEqual("Buy", window.GetRowButtonLabel(0));
            Assert.IsTrue(window.IsRowEnabled(0));
            Assert.IsTrue(window.GetRowLabel(0).Contains("Buy 4 seeds"));

            window.ClickRow(0);
            yield return WaitUntil(() => _economy.Money == 20 && _farm.SeedStock == 14, 3f);
            yield return null;
            Assert.IsTrue(window.IsOpen, "Window stays open after buying.");
            window.ClickRow(0);
            yield return WaitUntil(() => _economy.Money == 0 && _farm.SeedStock == 18, 3f);
            yield return null;
            Assert.IsTrue(window.IsOpen, "Window stays open after buying.");
            Assert.IsTrue(window.GetRowLabel(0).Contains("Not enough money"), "Row label refreshes from live state.");
            Assert.IsFalse(window.IsRowEnabled(0), "Row button disables when the player cannot afford it.");

            window.ClickClose();
            yield return WaitUntil(() => !_interactor.IsShopOpen, 2f);
            yield return null;
            Assert.IsFalse(window.IsOpen);
            Assert.IsFalse(fpc.IsInputBlocked, "Closing the shop restores player input.");
            Assert.IsTrue(fpc.IsCursorLocked, "Closing the shop relocks the cursor.");
        }

        [UnityTest]
        public IEnumerator Window_ClickSell_LookingAtRiceBuyer_SellsRiceThroughWindow()
        {
            StartHost();
            yield return WaitForPlayer();
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, _farm.ServerStartNewDay());
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest -> 4 rice
            Assert.AreEqual(4, _farm.RiceStock);

            _station.Configure(EconomyStationKind.RiceBuyer);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable && _interactor.CurrentPrompt.Station == EconomyStationKind.RiceBuyer, 3f);

            _interactor.OpenShop(EconomyStationKind.RiceBuyer);
            yield return null;
            ShopWindow window = _interactor.CurrentShopWindow;
            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual("Rice Buyer", window.TitleText);
            Assert.AreEqual("Sell", window.GetRowButtonLabel(0));
            Assert.IsTrue(window.GetRowLabel(0).Contains("Sell 4 rice"));
            Assert.AreEqual(40, _economy.Money, "Opening the window sells nothing yet.");
            Assert.AreEqual(4, _farm.RiceStock);

            window.ClickRow(0);
            yield return WaitUntil(() => _farm.RiceStock == 0 && _economy.Money == 80, 3f);
            yield return null;
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.AreEqual(80, _economy.Money, "Selling rice through the window pays the player.");
            Assert.IsFalse(window.IsRowEnabled(0), "No rice left -> Sell button disabled.");
            Assert.IsTrue(window.GetRowLabel(0).Contains("No rice to sell"), "Row label refreshes from live state.");
            window.ClickClose();
            yield return WaitUntil(() => !_interactor.IsShopOpen, 2f);
        }

        [UnityTest]
        public IEnumerator Window_ClickPay_LookingAtTaxCollector_PaysTaxThroughWindow()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(EconomyStationKind.TaxCollector);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return WaitUntil(() => _interactor.CurrentPrompt.HasTarget && _interactor.CurrentPrompt.Station == EconomyStationKind.TaxCollector, 3f);
            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(60));
            yield return WaitUntil(() => _interactor.CurrentPrompt.IsActionable, 2f);

            _interactor.OpenShop(EconomyStationKind.TaxCollector);
            yield return null;
            ShopWindow window = _interactor.CurrentShopWindow;
            Assert.AreEqual("Tax Collector", window.TitleText);
            Assert.AreEqual("Pay", window.GetRowButtonLabel(0));
            Assert.IsTrue(window.GetRowLabel(0).Contains("Pay 100"));
            Assert.AreEqual(100, _economy.Money, "Opening the window does not pay the tax.");
            Assert.IsFalse(_economy.RoundPaid);

            window.ClickRow(0);
            yield return WaitUntil(() => _economy.RoundPaid && _economy.Money == 0, 3f);
            yield return null;
            Assert.AreEqual(0, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.IsTrue(_economy.RoundPaid);
            Assert.IsFalse(window.IsRowEnabled(0), "Nothing due after paying -> Pay button disabled.");
            Assert.IsTrue(window.GetRowLabel(0).Contains("Nothing due"));
            window.ClickClose();
            yield return WaitUntil(() => !_interactor.IsShopOpen, 2f);
        }

        [UnityTest]
        public IEnumerator Interact_RiceBuyer_SellsAllRice()
        {
            StartHost();
            yield return WaitForPlayer();
            ulong actor = _manager.LocalClientId;
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // sow
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // water
            Assert.AreEqual(1, _farm.ServerStartNewDay());
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, actor)); // harvest -> 4 rice
            Assert.AreEqual(4, _farm.RiceStock);

            _station.Configure(EconomyStationKind.RiceBuyer);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(EconomyStationKind.RiceBuyer, prompt.Station);
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Rice buyer: [E] Sell 4 rice (+40)", prompt.Text);

            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(0, _farm.RiceStock);
            Assert.AreEqual(80, _economy.Money);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.NoRice, prompt.Status);
            Assert.AreEqual("Rice buyer: No rice to sell", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
        }

        [UnityTest]
        public IEnumerator Interact_TaxCollector_PaysTax()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(EconomyStationKind.TaxCollector);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.AreEqual(EconomyStationKind.TaxCollector, prompt.Station);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.InsufficientFunds, prompt.Status);
            Assert.AreEqual("Tax collector: Not enough money (need 100)", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(40, _economy.Money);

            Assert.AreEqual(EconomyActionResult.Ok, _economy.ServerAddMoney(60));
            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Tax collector: [E] Pay 100", prompt.Text);
            Assert.IsTrue(_interactor.TryInteract());
            Assert.AreEqual(0, _economy.Money);
            Assert.IsTrue(_economy.RoundPaid);
            Assert.AreEqual(0, _economy.Debt);

            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.NothingDue, prompt.Status);
            Assert.AreEqual("Tax collector: Nothing due", prompt.Text);
        }

        [UnityTest]
        public IEnumerator Interact_OutOfRange_ReturnsNone_AndRangeClamps()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 9f), 180f, 5f);
            yield return null;
            EconomyPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "The station is ~9 m away, beyond the default 4 m range.");
            Assert.IsFalse(_interactor.TryInteract());

            _interactor.InteractRange = 11f;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.AreEqual(EconomyStationKind.SeedShop, prompt.Station);
            _interactor.InteractRange = 1f;
            Assert.AreEqual(1f, _interactor.InteractRange, 0.0001f);
            _interactor.InteractRange = 0f;
            Assert.AreEqual(0.1f, _interactor.InteractRange, 0.0001f, "InteractRange clamps to a positive minimum.");
        }

        [UnityTest]
        public IEnumerator EvaluatePrompt_SkipsOwnCapsule_AndRespectsObstacles()
        {
            StartHost();
            yield return WaitForPlayer();
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            Assert.IsNotNull(_player.GetComponent<CharacterController>());
            EconomyPrompt prompt = _interactor.EvaluatePrompt();
            Assert.IsTrue(prompt.HasTarget, "The local player's own CharacterController must never block the economy raycast.");
            Assert.AreEqual(EconomyStationKind.SeedShop, prompt.Station);

            _obstacleGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _obstacleGo.name = "TestObstacle";
            _obstacleGo.transform.position = new Vector3(0f, 0.8f, 1.5f);
            _obstacleGo.transform.localScale = new Vector3(2.5f, 2.5f, 0.5f);
            Physics.SyncTransforms();
            yield return null;
            prompt = _interactor.EvaluatePrompt();
            Assert.IsFalse(prompt.HasTarget, "A solid obstacle between the camera and the station blocks the prompt.");
            Assert.IsFalse(_interactor.TryInteract());
        }

        [UnityTest]
        public IEnumerator RefreshPrompt_WritesPromptToHud_AndClearsWhenLookingAway()
        {
            var hudGo = new GameObject("EconomyHud");
            EconomyHud hud = hudGo.AddComponent<EconomyHud>();
            StartHost();
            yield return WaitForPlayer();
            hud.Bind(_economy);
            yield return null;

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;
            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", hud.PromptText);
            Assert.IsTrue(hud.IsPromptVisible);

            PlacePlayer(new Vector3(0f, 0.05f, 3f), 0f, 0f); // turn away
            yield return null;
            prompt = _interactor.RefreshPrompt();
            Assert.IsFalse(prompt.HasTarget);
            Assert.AreEqual("", _interactor.CurrentPrompt.Text);
            Assert.AreEqual("", hud.PromptText);
            Assert.IsFalse(hud.IsPromptVisible);
            UnityEngine.Object.Destroy(hudGo);
        }

        [UnityTest]
        public IEnumerator GameOver_BlocksInteract_AndRKey_DoesNotRestart()
        {
            StartHost();
            yield return WaitForPlayer();
            _station.Configure(EconomyStationKind.SeedShop);
            PlacePlayer(new Vector3(0f, 0.05f, 3f), 180f, 20f);
            yield return null;

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, _economy.GameOverReason);
            Assert.IsTrue(_farm.IsSeized);

            EconomyPrompt prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.HasTarget);
            Assert.IsFalse(prompt.IsActionable);
            Assert.AreEqual(EconomyActionResult.GameOver, prompt.Status);
            Assert.AreEqual("Farm seized - game over", prompt.Text);
            Assert.IsFalse(_interactor.TryInteract());
            Assert.AreEqual(0, _economy.Money);

            Press(_keyboard.eKey);
            yield return null;
            Release(_keyboard.eKey);
            yield return null;
            Assert.IsTrue(_economy.IsGameOver, "E must not do anything while the farm is seized.");

            Press(_keyboard.rKey);
            float end = Time.time + 0.3f;
            while (Time.time < end) yield return null;
            Release(_keyboard.rKey);
            yield return null;
            Assert.IsTrue(_economy.IsGameOver, "R-key restart from Plan 4 is replaced by the lobby flow.");
            Assert.AreEqual(0, _economy.Money);
            Assert.IsTrue(_farm.IsSeized);

            Assert.IsTrue(_economy.ServerRestartRun(), "Server API stays available for the lobby round reset.");
            Assert.IsFalse(_economy.IsGameOver);
            Assert.AreEqual(40, _economy.Money);
            Assert.AreEqual(0, _economy.Debt);
            Assert.AreEqual(1, _economy.Round);
            Assert.AreEqual(0, _economy.OverdueRounds);
            Assert.IsFalse(_farm.IsSeized);
            Assert.IsTrue(_farm.IsFarmOpen);

            prompt = _interactor.RefreshPrompt();
            Assert.IsTrue(prompt.IsActionable);
            Assert.AreEqual("Seed stall: [E] Buy 4 seeds (20)", prompt.Text);
        }
    }
}

