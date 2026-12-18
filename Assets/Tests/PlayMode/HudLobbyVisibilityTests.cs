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
    /// <summary>
    /// Owner feedback from the 2-exe run: the LOBBY panel must not overlap the bottom HUD
    /// cluster. The host waits in the lobby (Coop_Test in-memory save store), PlayerHud is bound
    /// to the spawned player but its canvas is hidden while LobbyPanel is visible, and it comes
    /// back automatically when the host presses Start.
    /// </summary>
    public class HudLobbyVisibilityTests
    {
        private const ushort TestPort = 47976;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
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

            foreach (InventoryWindow window in UnityEngine.Object.FindObjectsByType<InventoryWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (window != null) UnityEngine.Object.Destroy(window.gameObject);
            }

            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator HostInLobby_HidesPlayerHud_AndShowsItAgainAfterStart()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
            int isolated = 0;
            foreach (SaveManager save in UnityEngine.Object.FindObjectsByType<SaveManager>(FindObjectsSortMode.None))
            {
                save.ConfigureServer(new MemorySaveStore());
                isolated++;
            }

            Assert.Greater(isolated, 0, "Coop_Test SaveManager configured with an in-memory store.");

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm);
            NetworkSession session = nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(session);
            nm.SetSingleton();
            Assert.IsTrue(session.StartHost(TestPort, true), "Host starts and waits in the lobby.");

            LobbyManager lobby = null;
            PlayerHud hud = null;
            LobbyHud lobbyHud = null;
            yield return WaitUntil(() =>
            {
                lobby = UnityEngine.Object.FindFirstObjectByType<LobbyManager>();
                return lobby != null && lobby.IsSpawned && lobby.Phase == LobbyPhase.Lobby;
            }, 5f);
            yield return WaitUntil(() =>
            {
                hud = UnityEngine.Object.FindFirstObjectByType<PlayerHud>();
                lobbyHud = UnityEngine.Object.FindFirstObjectByType<LobbyHud>();
                return nm.LocalClient != null && nm.LocalClient.PlayerObject != null
                    && hud != null && hud.BoundInventory != null && lobbyHud != null && lobbyHud.IsLobbyPanelVisible;
            }, 5f);
            yield return null;
            yield return null;

            Canvas hudCanvas = hud.transform.Find(PlayerHud.CanvasName).GetComponent<Canvas>();
            Assert.IsTrue(lobbyHud.IsLobbyPanelVisible, "Lobby panel is visible while waiting in the lobby.");
            Assert.IsFalse(hudCanvas.enabled, "PlayerHud cluster is hidden while the LOBBY panel is on screen (no overlap).");

            Transform start = lobbyHud.transform.Find(LobbyHud.CanvasName + "/" + LobbyHud.LobbyPanelName + "/" + LobbyHud.StartButtonName);
            Assert.IsNotNull(start, "Lobby Start button.");
            start.GetComponent<Button>().onClick.Invoke();
            yield return WaitUntil(() => lobby.Phase == LobbyPhase.Playing, 5f);
            yield return null;
            yield return null;

            Assert.IsFalse(lobbyHud.IsLobbyPanelVisible, "Lobby panel hides once the round starts.");
            Assert.IsTrue(hudCanvas.enabled, "PlayerHud appears again when gameplay starts.");
        }
    }
}
