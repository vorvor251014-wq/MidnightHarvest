using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Owner feedback: an in-game Settings button on the HUD opens the existing AudioSettingsPanel
    /// overlay while playing. While open it blocks player input and unlocks the cursor; Esc or the
    /// panel's Close button closes it and restores play. Purely local (works the same for host
    /// and client). Also checks the HUD button contract and that the Inventory cannot open on top.
    /// </summary>
    public class GameSettingsWindowTests : InputTestFixture
    {
        private const ushort TestPort = 47973;
        private Keyboard _keyboard;
        private GameObject _managerGo;
        private GameObject _floorGo;
        private GameObject _hudGo;
        private NetworkManager _manager;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private FirstPersonController _fpc;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "SettingsTestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _managerGo = new GameObject("SettingsTestNetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());
        }

        private IEnumerator WaitForPlayer()
        {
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
            Assert.IsNotNull(_inventory);
            Assert.IsNotNull(_fpc);
            yield return WaitUntil(() => _inventory.IsSpawned && _inventory.IsOwner, 3f);
            yield return WaitUntil(() => _fpc.IsCursorLocked && !_fpc.IsInputBlocked, 3f);
            yield return null;
        }

        private static Transform PanelOf(GameSettingsWindow window)
        {
            Assert.IsNotNull(window.Panel, "GameSettingsWindow composes the existing AudioSettingsPanel.");
            Transform panel = window.transform.Find(GameSettingsWindow.CanvasName + "/" + GameSettingsWindow.RootName + "/" + AudioSettingsPanel.PanelName);
            Assert.IsNotNull(panel, "SettingsPanel is built under GameSettingsCanvas/GameSettingsRoot.");
            return panel;
        }

        [UnityTest]
        public IEnumerator HudSettingsButton_OpensSettings_BlocksInput_AndEscClosesRestoringPlay()
        {
            StartHost();
            yield return WaitForPlayer();

            _hudGo = new GameObject("SettingsTestPlayerHud");
            PlayerHud hud = _hudGo.AddComponent<PlayerHud>();
            yield return null;
            hud.Bind(_inventory);
            yield return null;

            Transform hudCanvas = _hudGo.transform.Find(PlayerHud.CanvasName);
            Assert.IsNotNull(hudCanvas);
            Transform buttonTransform = hudCanvas.Find(PlayerHud.SettingsButtonName);
            Assert.IsNotNull(buttonTransform, "Owner feedback: a Settings button lives on the HUD.");
            Assert.IsNotNull(hud.SettingsButton, "PlayerHud exposes the Settings button.");
            Assert.AreEqual("Settings", buttonTransform.Find("Label").GetComponent<Text>().text);
            Assert.IsTrue(hud.SettingsButton.interactable, "The Settings button is clickable once the HUD is bound.");
            RectTransform buttonRect = (RectTransform)buttonTransform;
            Assert.AreEqual(0f, buttonRect.anchorMin.x, 0.001f, "Settings button sits on the left HUD column under the bag button.");
            Assert.AreEqual(1f, buttonRect.anchorMin.y, 0.001f);
            Assert.Greater(buttonTransform.GetComponent<Image>().color.a, 0.9f, "Settings button has a visible themed plate.");

            // Clicking the HUD button opens the in-game settings overlay.
            hud.SettingsButton.onClick.Invoke();
            yield return null;
            yield return null;
            GameSettingsWindow window = GameSettingsWindow.Ensure();
            Assert.AreSame(window, GameSettingsWindow.Instance);
            Assert.IsTrue(window.IsOpen, "HUD Settings button opens the settings window.");
            Assert.IsTrue(window.Panel.IsOpen, "The existing AudioSettingsPanel is opened inside it.");
            Transform panel = PanelOf(window);
            Assert.IsTrue(panel.gameObject.activeSelf, "SettingsPanel is visible in-game.");
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), panel.GetComponent<Image>().sprite, "Same themed AudioSettingsPanel UI.");
            foreach (string row in AudioSettingsPanel.RowNames)
            {
                Assert.IsNotNull(panel.Find(AudioSettingsPanel.RowsName + "/" + row), "Audio settings row kept: " + row);
            }

            Assert.IsNotNull(panel.Find(AudioSettingsPanel.CloseButtonName), "Close button exists.");
            Assert.IsNotNull(panel.Find(AudioSettingsPanel.ResetDefaultsButtonName), "Reset to Defaults kept.");
            Assert.IsNotNull(panel.Find(AudioSettingsPanel.PlaybackToggleButtonName), "Game Sound toggle kept.");
            Assert.IsTrue(_fpc.IsInputBlocked, "Settings blocks player movement/look input while open.");
            Assert.IsFalse(_fpc.IsCursorLocked, "Settings unlocks the cursor while open.");

            // Inventory cannot stack on top while settings owns the cursor.
            Press(_keyboard.tabKey);
            yield return null;
            yield return null;
            Release(_keyboard.tabKey);
            yield return null;
            Assert.IsTrue(InventoryWindow.Instance == null || !InventoryWindow.Instance.IsOpen, "Tab does not open the Inventory while Settings is open.");

            // Esc closes Settings and resumes play (input restored, cursor relocked).
            Press(_keyboard.escapeKey);
            yield return WaitUntil(() => !window.IsOpen, 3f);
            Release(_keyboard.escapeKey);
            yield return null;
            yield return WaitUntil(() => !_fpc.IsInputBlocked && _fpc.IsCursorLocked, 2f);
            Assert.IsFalse(window.Panel.IsOpen, "Esc closes the settings panel.");
            Assert.IsFalse(panel.gameObject.activeSelf, "SettingsPanel hides after closing.");

            // After closing, Tab opens the Inventory again normally.
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => InventoryWindow.Instance != null && InventoryWindow.Instance.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;
            InventoryWindow.Instance.ClickClose();
            yield return null;
            yield return WaitUntil(() => !_fpc.IsInputBlocked && _fpc.IsCursorLocked, 2f);

            // Clicking the HUD button again opens, and the panel's own Close button closes it.
            hud.SettingsButton.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.IsTrue(window.IsOpen);
            Button close = panel.Find(AudioSettingsPanel.CloseButtonName).GetComponent<Button>();
            close.onClick.Invoke();
            yield return null;
            yield return WaitUntil(() => !window.IsOpen && !_fpc.IsInputBlocked && _fpc.IsCursorLocked, 2f);
            Assert.IsFalse(panel.gameObject.activeSelf, "The panel's Close button closes Settings and resumes play.");
            hud.Unbind();
        }

        [UnityTest]
        public IEnumerator Open_WithBoundInventory_WorksForAnyLocalPlayer_AndTogglesClosed()
        {
            StartHost();
            yield return WaitForPlayer();
            GameSettingsWindow window = GameSettingsWindow.Ensure();
            window.Open(_inventory);
            yield return null;
            yield return null;
            Assert.IsTrue(window.IsOpen);
            Assert.AreSame(_fpc, window.BoundController);
            Assert.IsTrue(_fpc.IsInputBlocked && !_fpc.IsCursorLocked);

            // ClickClose uses the same path as the panel Close button; calling it twice is harmless.
            window.ClickClose();
            yield return null;
            yield return WaitUntil(() => !window.IsOpen && !_fpc.IsInputBlocked && _fpc.IsCursorLocked, 2f);
            window.ClickClose();
            yield return null;
            Assert.IsFalse(window.IsOpen);
            Assert.IsFalse(_fpc.IsInputBlocked);
            Assert.IsTrue(_fpc.IsCursorLocked);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (GameSettingsWindow.Instance != null)
            {
                GameSettingsWindow.Instance.ClickClose();
            }

            yield return null;
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            foreach (GameSettingsWindow window in UnityEngine.Object.FindObjectsByType<GameSettingsWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (window != null) UnityEngine.Object.Destroy(window.gameObject);
            }

            foreach (InventoryWindow window in UnityEngine.Object.FindObjectsByType<InventoryWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (window != null) UnityEngine.Object.Destroy(window.gameObject);
            }

            yield return null;
            yield return null;
            foreach (NetworkPlayer leftover in UnityEngine.Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(leftover.gameObject);
            }

            PlayerInventory leftoverInventory = UnityEngine.Object.FindFirstObjectByType<PlayerInventory>();
            if (leftoverInventory != null) UnityEngine.Object.Destroy(leftoverInventory.gameObject);
            yield return null;
        }
    }
}

