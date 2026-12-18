using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class EconomyHudTests
    {
        private const ushort TestPort = 47904;
        private GameObject _hudGo;
        private EconomyHud _hud;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;

        private void StartEconomy()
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

            _farmGo = Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(EconomyRules.StartingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) Object.Destroy(_economyGo);
            if (_farmGo != null) Object.Destroy(_farmGo);
            if (_managerGo != null) Object.Destroy(_managerGo);
            if (_hudGo != null) Object.Destroy(_hudGo);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("EconomyHud");
            _hud = _hudGo.AddComponent<EconomyHud>();
            yield return null;

            Assert.AreEqual("Money: 40", EconomyHud.FormatMoney(40));
            Assert.AreEqual("Debt: 75", EconomyHud.FormatDebt(75));
            Assert.AreEqual("Tax: 100 (due Day 3)", EconomyHud.FormatTax(100, false, 3));
            Assert.AreEqual("Tax: Paid (due Day 3)", EconomyHud.FormatTax(100, true, 3));
            Assert.AreEqual("Special: 5", EconomyHud.FormatSpecial(5));

            Transform canvasTransform = _hudGo.transform.Find("EconomyCanvas");
            Assert.IsNotNull(canvasTransform, "EconomyCanvas must be a child of EconomyHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "Economy HUD must be hidden until bound to an active economy.");

            const string panel = "EconomyCanvas/EconomyPanel/";
            Assert.IsNotNull(_hudGo.transform.Find(panel + "MoneyText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + EconomyHud.EconomyExtrasName + "/DebtText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + EconomyHud.EconomyExtrasName + "/TaxText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + EconomyHud.EconomyExtrasName + "/SpecialText").GetComponent<Text>());
            Transform promptPanel = _hudGo.transform.Find("EconomyCanvas/EconomyPromptPanel");
            Assert.IsNotNull(promptPanel);
            Assert.IsNotNull(promptPanel.Find("PromptText").GetComponent<Text>());
            Assert.IsFalse(promptPanel.gameObject.activeSelf, "Prompt panel starts hidden.");
            Transform gameOverPanel = _hudGo.transform.Find("EconomyCanvas/GameOverPanel");
            Assert.IsNotNull(gameOverPanel);
            Assert.IsNotNull(gameOverPanel.Find("GameOverText").GetComponent<Text>());
            Assert.IsFalse(gameOverPanel.gameObject.activeSelf, "Game over panel starts hidden.");
            Assert.AreEqual("", _hud.PromptText);
            Assert.AreEqual("", _hud.GameOverText);
            Assert.IsFalse(_hud.IsPromptVisible);
            Assert.IsFalse(_hud.IsGameOverVisible);
            Assert.IsNull(_hud.BoundEconomy);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToEconomy_ShowsAndUpdatesLines_Prompt_GameOver_AndHidesOnUnbind()
        {
            _hudGo = new GameObject("EconomyHud");
            _hud = _hudGo.AddComponent<EconomyHud>();
            StartEconomy();
            yield return null;
            yield return null;

            _hud.Bind(_economy);
            yield return null;
            Canvas canvas = _hudGo.transform.Find("EconomyCanvas").GetComponent<Canvas>();
            Text moneyText = _hudGo.transform.Find("EconomyCanvas/EconomyPanel/MoneyText").GetComponent<Text>();
            Text debtText = _hudGo.transform.Find("EconomyCanvas/EconomyPanel/EconomyExtras/DebtText").GetComponent<Text>();
            Text taxText = _hudGo.transform.Find("EconomyCanvas/EconomyPanel/EconomyExtras/TaxText").GetComponent<Text>();
            Text specialText = _hudGo.transform.Find("EconomyCanvas/EconomyPanel/EconomyExtras/SpecialText").GetComponent<Text>();
            Text promptText = _hudGo.transform.Find("EconomyCanvas/EconomyPromptPanel/PromptText").GetComponent<Text>();
            Text gameOverText = _hudGo.transform.Find("EconomyCanvas/GameOverPanel/GameOverText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(_economy, _hud.BoundEconomy);
            Assert.AreEqual("Money: 40", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 100 (due Day 3)", taxText.text);
            Assert.AreEqual("Special: 0", specialText.text);

            _hud.SetPrompt("Rice buyer: [E] Sell 4 rice (+40)");
            Assert.AreEqual("Rice buyer: [E] Sell 4 rice (+40)", promptText.text);
            Assert.AreEqual("Rice buyer: [E] Sell 4 rice (+40)", _hud.PromptText);
            Assert.IsTrue(_hud.IsPromptVisible);
            _hud.SetPrompt(null);
            Assert.AreEqual("", promptText.text);
            Assert.IsFalse(_hud.IsPromptVisible);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            yield return null;
            Assert.AreEqual("Money: 0", moneyText.text);
            Assert.AreEqual("Debt: 75", debtText.text);
            Assert.AreEqual("Tax: 220 (due Day 6)", taxText.text);

            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.IsTrue(_economy.IsGameOver);
            Assert.AreEqual(GameOverReason.OverdueRounds, _economy.GameOverReason);
            yield return null;
            Assert.AreEqual("Debt: 962", debtText.text);
            Assert.IsTrue(_hud.IsGameOverVisible);
            Assert.AreEqual(EconomyRules.GameOverMessage(GameOverReason.OverdueRounds), gameOverText.text);
            Assert.IsTrue(_hud.GameOverText.Contains("GAME OVER - Farm seized (tax overdue)"));
            Assert.IsFalse(_hud.GameOverText.Contains("[R]"), "Legacy [R] hint is replaced by the lobby flow.");

            Assert.IsTrue(_economy.ServerRestartRun());
            yield return null;
            Assert.IsFalse(_hud.IsGameOverVisible);
            Assert.AreEqual("", gameOverText.text);
            Assert.AreEqual("Money: 40", moneyText.text);
            Assert.AreEqual("Debt: 0", debtText.text);
            Assert.AreEqual("Tax: 100 (due Day 3)", taxText.text);

            _hud.SetPrompt("Seed stall: [E] Buy 4 seeds (20)");
            _hud.Unbind();
            yield return null;
            Assert.IsFalse(canvas.enabled, "HUD must hide after unbind.");
            Assert.IsNull(_hud.BoundEconomy);
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
        }

        [UnityTest]
        public IEnumerator SuppressGameOverPanel_HidesPanel_AndRestoresWhenCleared()
        {
            _hudGo = new GameObject("EconomyHud");
            _hud = _hudGo.AddComponent<EconomyHud>();
            StartEconomy();
            yield return null;
            yield return null;
            _hud.Bind(_economy);
            yield return null;
            Assert.AreEqual(1, _economy.ServerAdvanceDay(4));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(7));
            Assert.AreEqual(1, _economy.ServerAdvanceDay(10));
            Assert.IsTrue(_economy.IsGameOver);
            yield return null;
            Assert.IsTrue(_hud.IsGameOverVisible);
            _hud.SuppressGameOverPanel = true;
            yield return null;
            Assert.IsFalse(_hud.IsGameOverVisible, "Lobby HUD owns the game-over overlay when suppression is on.");
            Assert.AreEqual("", _hud.GameOverText);
            _hud.SuppressGameOverPanel = false;
            yield return null;
            Assert.IsTrue(_hud.IsGameOverVisible);
            Assert.AreEqual(EconomyRules.GameOverMessage(GameOverReason.OverdueRounds), _hud.GameOverText);
        }
    }
}
