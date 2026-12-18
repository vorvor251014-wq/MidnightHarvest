using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class PlayerHudTests
    {
        private const ushort TestPort = 47913;
        private GameObject _hudGo;
        private PlayerHud _hud;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _inventoryGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private PlayerInventory _inventory;

        private void StartHost(int startingMoney = 100, float startingMana = 10f)
        {
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject inventoryPrefab = Resources.Load<GameObject>("Network/PlayerInventory");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(inventoryPrefab, "Missing Resources/Network/PlayerInventory.prefab");
            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(inventoryPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(startingMoney, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _inventoryGo = Object.Instantiate(inventoryPrefab);
            _inventory = _inventoryGo.GetComponent<PlayerInventory>();
            _inventory.ConfigureServer(startingMana, ItemRules.MaxStamina, 0);
            _inventoryGo.GetComponent<NetworkObject>().Spawn(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_hud != null) _hud.Unbind();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) Object.Destroy(_economyGo);
            if (_inventoryGo != null) Object.Destroy(_inventoryGo);
            if (_managerGo != null) Object.Destroy(_managerGo);
            if (_hudGo != null) Object.Destroy(_hudGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                Object.Destroy(leftover.gameObject);
            }
            EconomyManager leftoverEconomy = Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
        }

        private static int ParsedFirstNumber(string line)
        {
            int start = line.IndexOf(": ", System.StringComparison.Ordinal) + 2;
            int slash = line.IndexOf('/', start);
            return int.Parse(line.Substring(start, slash - start), System.Globalization.CultureInfo.InvariantCulture);
        }

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("PlayerHud");
            _hud = _hudGo.AddComponent<PlayerHud>();
            yield return null;

            Assert.AreEqual("Mana: 45/100", PlayerHud.FormatMana(45.4f, 100f));
            Assert.AreEqual("Stamina: 100/100", PlayerHud.FormatStamina(99.6f, 100f));
            Assert.AreEqual("Weight: 8.5/10.0", PlayerHud.FormatWeight(8.5f, 10f));
            Assert.AreEqual("Hand: (none)", PlayerHud.FormatHand(null));
            Assert.AreEqual("Potions: 2", PlayerHud.FormatPotions(2));
            Assert.AreEqual("No items", PlayerHud.FormatHint(null, 100f, 0));

            Transform canvasTransform = _hudGo.transform.Find("PlayerCanvas");
            Assert.IsNotNull(canvasTransform, "PlayerCanvas must be a child of PlayerHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "Player HUD must be hidden until bound to an inventory.");

            const string panel = "PlayerCanvas/PlayerPanel/";
            Assert.IsNotNull(_hudGo.transform.Find(panel + "ManaText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "StaminaText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "WeightText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "HandText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "PotionText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find(panel + "HintText").GetComponent<Text>());
            Transform promptPanel = _hudGo.transform.Find("PlayerCanvas/PlayerPromptPanel");
            Assert.IsNotNull(promptPanel);
            Assert.IsNotNull(promptPanel.Find("PromptText").GetComponent<Text>());
            Assert.IsFalse(promptPanel.gameObject.activeSelf, "Prompt panel starts hidden.");
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
            Assert.IsNull(_hud.BoundInventory);
        }

        [UnityTest]
        public IEnumerator Hud_BoundToInventory_ShowsAndUpdatesLines_Prompt_Hint_AndHidesOnUnbind()
        {
            _hudGo = new GameObject("PlayerHud");
            _hud = _hudGo.AddComponent<PlayerHud>();
            StartHost(startingMoney: 100, startingMana: 10f);
            yield return null;
            yield return null;

            _hud.Bind(_inventory);
            yield return null;
            Canvas canvas = _hudGo.transform.Find("PlayerCanvas").GetComponent<Canvas>();
            Text manaText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/ManaText").GetComponent<Text>();
            Text staminaText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/StaminaText").GetComponent<Text>();
            Text weightText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/WeightText").GetComponent<Text>();
            Text handText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/HandText").GetComponent<Text>();
            Text potionText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/PotionText").GetComponent<Text>();
            Text hintText = _hudGo.transform.Find("PlayerCanvas/PlayerPanel/HintText").GetComponent<Text>();
            Text promptText = _hudGo.transform.Find("PlayerCanvas/PlayerPromptPanel/PromptText").GetComponent<Text>();
            Assert.IsTrue(canvas.enabled);
            Assert.AreSame(_inventory, _hud.BoundInventory);
            Assert.AreEqual(PlayerHud.FormatMana(_inventory.Mana, _inventory.MaxMana), manaText.text);
            Assert.AreEqual(PlayerHud.FormatStamina(_inventory.Stamina, _inventory.MaxStamina), staminaText.text);
            Assert.AreEqual("Weight: 0.0/10.0", weightText.text);
            Assert.AreEqual("Hand: (none)", handText.text);
            Assert.AreEqual("Potions: 0", potionText.text);
            Assert.AreEqual("No items", hintText.text);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff")); // 30 -> 70, 8 kg
            yield return null;
            Assert.AreEqual("Weight: 8.0/10.0", weightText.text);
            Assert.AreEqual("Hand: Storm Staff", handText.text);
            Assert.AreEqual("Storm Staff: Not enough mana (need 30)  [Q] Next  [T] Drop", hintText.text);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.ManaPotion)); // 70 -> 60, potions 1, 8.5 kg
            yield return null;
            Assert.AreEqual("Weight: 8.5/10.0", weightText.text);
            Assert.AreEqual("Potions: 1", potionText.text);
            Assert.AreEqual("Storm Staff: Not enough mana (need 30)  [Q] Next  [T] Drop  [G] Drink potion", hintText.text);

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerUseManaPotion()); // 10 + ~0 + 40 = ~50
            yield return null;
            Assert.AreEqual("Potions: 0", potionText.text);
            Assert.That(_inventory.Mana, Is.InRange(49f, 60f));
            Assert.That(ParsedFirstNumber(manaText.text), Is.InRange(ItemRules.RoundToInt(_inventory.Mana) - 1, ItemRules.RoundToInt(_inventory.Mana) + 1));
            Assert.IsTrue(manaText.text.StartsWith("Mana: ") && manaText.text.EndsWith("/100"));
            Assert.AreEqual("Storm Staff: [F] Use (30 mana)  [Q] Next  [T] Drop", hintText.text);

            Assert.IsTrue(_inventory.ServerSetSprinting(true));
            _inventory.ServerTick(1f);
            yield return null;
            Assert.That(ParsedFirstNumber(staminaText.text), Is.InRange(ItemRules.RoundToInt(_inventory.Stamina) - 1, ItemRules.RoundToInt(_inventory.Stamina) + 1));
            Assert.IsTrue(staminaText.text.StartsWith("Stamina: ") && staminaText.text.EndsWith("/100"));
            Assert.That(_inventory.Stamina, Is.LessThan(91f));
            Assert.IsTrue(_inventory.ServerSetSprinting(false));

            _hud.SetPrompt("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)");
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", promptText.text);
            Assert.AreEqual("Mana potion: [E] Buy (10) 0.5 kg (+40 mana)", _hud.PromptText);
            Assert.IsTrue(_hud.IsPromptVisible);
            _hud.SetPrompt(null);
            Assert.AreEqual("", promptText.text);
            Assert.IsFalse(_hud.IsPromptVisible);

            _hud.Unbind();
            yield return null;
            Assert.IsFalse(canvas.enabled, "HUD must hide after unbind.");
            Assert.IsNull(_hud.BoundInventory);
            Assert.AreEqual("", _hud.PromptText);
            Assert.IsFalse(_hud.IsPromptVisible);
        }
    }
}
