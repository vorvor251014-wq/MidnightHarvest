using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class EndingHudTests
    {
        private const ushort TestPort = 47954;
        private const string Canvas = "LobbyCanvas/";
        private readonly List<GameObject> _spawned = new List<GameObject>();
        private NetworkManager _manager;
        private GameObject _managerGo;
        private GameObject _hudGo;
        private LobbyHud _hud;
        private LobbyManager _lobbyMgr;
        private DayNightCycle _cycleMgr;
        private EconomyManager _economyMgr;
        private DungeonManager _dungeonMgr;
        private FarmManager _farmMgr;
        private NetworkSession _session;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [SetUp]
        public void SetUp()
        {
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            foreach (GameObject go in _spawned) if (go != null) UnityEngine.Object.Destroy(go);
            _spawned.Clear();
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            yield return null;
            yield return null;
            foreach (LobbyManager leftover in UnityEngine.Object.FindObjectsByType<LobbyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DayNightCycle leftover in UnityEngine.Object.FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (EconomyManager leftover in UnityEngine.Object.FindObjectsByType<EconomyManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (FarmManager leftover in UnityEngine.Object.FindObjectsByType<FarmManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkPlayer leftover in UnityEngine.Object.FindObjectsByType<NetworkPlayer>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (NetworkManager leftover in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            AudioSettingsStore.ResetAll();
            PlayerPrefs.Save();
        }

        private LobbyHud CreateHud()
        {
            _hudGo = new GameObject("LobbyHud");
            _hud = _hudGo.AddComponent<LobbyHud>();
            return _hud;
        }

        private IEnumerator StartHostWithLobby()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            GameObject lobbyPrefab = Resources.Load<GameObject>("Network/LobbyManager");
            Assert.IsNotNull(playerPrefab);
            Assert.IsNotNull(cyclePrefab);
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(farmPrefab);
            Assert.IsNotNull(dungeonPrefab);
            Assert.IsNotNull(lobbyPrefab, "Missing Resources/Network/LobbyManager.prefab");

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, PlayerPrefab = playerPrefab };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            _manager.AddNetworkPrefab(lobbyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            _session = _managerGo.AddComponent<NetworkSession>();
            Assert.IsTrue(_session.StartHost(TestPort, true));

            GameObject cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _spawned.Add(cycleGo);
            _cycleMgr = cycleGo.GetComponent<DayNightCycle>();
            cycleGo.GetComponent<NetworkObject>().Spawn(true);

            GameObject farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _spawned.Add(farmGo);
            _farmMgr = farmGo.GetComponent<FarmManager>();
            _farmMgr.ConfigureServer(FarmRules.DefaultPlotCount, false, false);
            farmGo.GetComponent<NetworkObject>().Spawn(true);

            GameObject economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _spawned.Add(economyGo);
            _economyMgr = economyGo.GetComponent<EconomyManager>();
            economyGo.GetComponent<NetworkObject>().Spawn(true);

            GameObject dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _spawned.Add(dungeonGo);
            _dungeonMgr = dungeonGo.GetComponent<DungeonManager>();
            dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            GameObject lobbyGo = UnityEngine.Object.Instantiate(lobbyPrefab);
            _spawned.Add(lobbyGo);
            _lobbyMgr = lobbyGo.GetComponent<LobbyManager>();
            _lobbyMgr.ConfigureServer(30f);
            lobbyGo.GetComponent<NetworkObject>().Spawn(true);

            yield return WaitUntil(() =>
                _lobbyMgr.IsSpawned
                && _lobbyMgr.BoundCycle == _cycleMgr
                && _lobbyMgr.BoundEconomy == _economyMgr
                && _lobbyMgr.BoundDungeon == _dungeonMgr
                && _economyMgr.BoundFarm == _farmMgr
                && _manager.LocalClient != null
                && _manager.LocalClient.PlayerObject != null, 5f);
            yield return null;
        }

        private IEnumerator EnterNight()
        {
            _cycleMgr.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => _cycleMgr.CurrentPhase == DayNightPhase.Night && _dungeonMgr.IsActive, 4f);
        }

        [Test]
        public void LobbyRules_EndingCopy_And_PhaseEnumValues()
        {
            Assert.AreEqual((byte)0, (byte)LobbyPhase.Lobby);
            Assert.AreEqual((byte)1, (byte)LobbyPhase.Playing);
            Assert.AreEqual((byte)2, (byte)LobbyPhase.GameOver);
            Assert.AreEqual((byte)3, (byte)LobbyPhase.Ending);
            Assert.AreEqual("ENDING - The Royal Blade is reclaimed", EndingRules.EndingTitleText);
            Assert.AreEqual("Press Return to Lobby to continue.", EndingRules.EndingHostHintText);
            Assert.AreEqual("The host will return everyone to the lobby.", EndingRules.EndingClientHintText);
            Assert.AreEqual(
                "Player 2 raises the Royal Blade. The usurper's curse breaks and the village is free!",
                EndingRules.FormatEndingBody(2));
        }

        [UnityTest]
        public IEnumerator Hud_EndingPanel_ShowsTitleBodyAndHostButton_OnlyInEndingPhase()
        {
            yield return StartHostWithLobby();
            CreateHud();
            yield return null;
            Assert.IsFalse(_hud.IsEndingPanelVisible);
            Assert.IsTrue(_hud.IsLobbyPanelVisible);
            Assert.IsNotNull(_hud.transform.Find(Canvas + "EndingPanel/ReturnToLobbyButton").GetComponent<Button>());
            Assert.IsNotNull(_hud.transform.Find(Canvas + "EndingPanel/EndingTitleText").GetComponent<Text>());

            Assert.AreEqual(LobbyActionResult.Ok, _lobbyMgr.ServerStartRound());
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerDescend(host));
            Assert.IsTrue(_dungeonMgr.ServerMarkBossDefeated());
            Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerClaimRoyalBlade(host));
            yield return null;
            yield return null;

            Assert.AreEqual(LobbyPhase.Ending, _lobbyMgr.Phase);
            Assert.IsTrue(_hud.IsEndingPanelVisible);
            Assert.IsFalse(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(_hud.IsLobbyPanelVisible);
            Assert.AreEqual(EndingRules.EndingTitleText, _hud.EndingTitleText);
            Assert.AreEqual(EndingRules.FormatEndingBody(1), _hud.EndingBodyText);
            Assert.AreEqual(EndingRules.EndingHostHintText, _hud.EndingHintText);
            Assert.IsTrue(_hud.transform.Find(Canvas + "EndingPanel/ReturnToLobbyButton").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator Hud_EndingReturnButton_ReturnsToLobby_AndClearsEnding()
        {
            yield return StartHostWithLobby();
            CreateHud();
            yield return null;
            Assert.AreEqual(LobbyActionResult.Ok, _lobbyMgr.ServerStartRound());
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerDescend(host));
            Assert.IsTrue(_dungeonMgr.ServerMarkBossDefeated());
            Assert.AreEqual(DungeonActionResult.Ok, _dungeonMgr.ServerClaimRoyalBlade(host));
            yield return null;
            yield return null;
            Assert.IsTrue(_hud.IsEndingPanelVisible);

            _hud.transform.Find(Canvas + "EndingPanel/ReturnToLobbyButton").GetComponent<Button>().onClick.Invoke();
            yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.Lobby, 3f);
            Assert.IsFalse(_hud.IsEndingPanelVisible);
            Assert.AreEqual(GameEnding.None, _lobbyMgr.Ending);
            Assert.AreEqual(0, _lobbyMgr.EndingHolderNumber);

            Assert.AreEqual(LobbyActionResult.Ok, _lobbyMgr.ServerStartRound());
            yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.Playing, 3f);
            Assert.AreEqual(GameEnding.None, _lobbyMgr.Ending);
            Assert.IsFalse(_hud.IsEndingPanelVisible);

            // A normal wipe game over still shows GameOverPanel (not the ending panel).
            Assert.AreEqual(EconomyActionResult.Ok, _economyMgr.ServerTriggerWipe());
            yield return WaitUntil(() => _lobbyMgr.Phase == LobbyPhase.GameOver, 3f);
            Assert.IsTrue(_hud.IsGameOverPanelVisible);
            Assert.IsFalse(_hud.IsEndingPanelVisible);
            Assert.AreEqual(GameOverReason.Wipe, _lobbyMgr.GameOverReason);
        }
    }
}
