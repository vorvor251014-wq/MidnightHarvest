using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Owner HUD sketch layout: big red TAX number top-centre, Day above Money top-right, a bag +
    /// "Tab" button on the left (opens the Inventory window), and a bottom-centre stack with
    /// Stamina (gold) / Mana (cyan) / wider HP (red) bars and two Hand slots underneath, with the
    /// prompt above the cluster.
    /// </summary>
    public class HudLayoutTests
    {
        private const ushort TestPort = 47975;
        private GameObject _hudGo;
        private PlayerHud _hud;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _inventoryGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private PlayerInventory _inventory;

        private static IEnumerator WaitUntil(System.Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static Transform Child(Transform root, string path)
        {
            Transform t = root.Find(path);
            Assert.IsNotNull(t, "Missing HUD object: " + path);
            return t;
        }

        [Test]
        public void EconomyHud_FormatTaxDue_IsUnpaidTaxPlusDebt_ZeroWhenSettled()
        {
            Assert.AreEqual("100", EconomyHud.FormatTaxDue(100, false, 0), "Round 1 tax due with no debt.");
            Assert.AreEqual("295", EconomyHud.FormatTaxDue(220, false, 75), "Unpaid tax + carried debt.");
            Assert.AreEqual("30", EconomyHud.FormatTaxDue(100, true, 30), "Paid round tax leaves only debt.");
            Assert.AreEqual("0", EconomyHud.FormatTaxDue(100, true, 0), "Paid with no debt shows 0.");
        }

        [UnityTest]
        public IEnumerator EconomyHud_BigRedTaxNumber_IsTopCentre_AndTracksTaxDue()
        {
            GameObject economyGo = null;
            GameObject managerGo = null;
            NetworkManager manager = null;
            try
            {
                GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
                Assert.IsNotNull(economyPrefab);
                managerGo = new GameObject("HudLayoutEconomyNetworkManager");
                managerGo.SetActive(false);
                manager = managerGo.AddComponent<NetworkManager>();
                UnityTransport transport = managerGo.AddComponent<UnityTransport>();
                manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
                managerGo.SetActive(true);
                manager.AddNetworkPrefab(economyPrefab);
                transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
                manager.SetSingleton();
                Assert.IsTrue(manager.StartHost());
                economyGo = Object.Instantiate(economyPrefab);
                EconomyManager economy = economyGo.GetComponent<EconomyManager>();
                economy.ConfigureServer(40, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
                economyGo.GetComponent<NetworkObject>().Spawn(true);

                var hudGo = new GameObject("HudLayoutEconomyHud");
                EconomyHud hud = hudGo.AddComponent<EconomyHud>();
                yield return null;
                hud.Bind(economy);
                yield return null;

                Transform canvas = hudGo.transform.Find(EconomyHud.CanvasName);
                Assert.IsNotNull(canvas);
                Transform bigT = Child(canvas, EconomyHud.BigTaxTextName);
                Text big = bigT.GetComponent<Text>();
                Assert.IsNotNull(big, "BigTaxText must be a Text (original text component kept).");
                RectTransform rect = (RectTransform)bigT;
                Assert.AreEqual(0.5f, rect.anchorMin.x, 0.001f, "TAX number is horizontally centred.");
                Assert.AreEqual(0.5f, rect.anchorMax.x, 0.001f);
                Assert.AreEqual(1f, rect.anchorMin.y, 0.001f, "TAX number is anchored to the top edge.");
                Assert.AreEqual(1f, rect.anchorMax.y, 0.001f);
                Assert.LessOrEqual(Mathf.Abs(rect.anchoredPosition.y), 30f, "TAX number sits at the top of the screen.");
                Assert.GreaterOrEqual(big.fontSize, 40, "TAX number is big.");
                Assert.Greater(big.color.r, 0.7f, "TAX number is red (r).");
                Assert.Less(big.color.g, 0.35f, "TAX number is red (g).");
                Assert.Less(big.color.b, 0.35f, "TAX number is red (b).");
                DisplayTextLabel font = bigT.GetComponent<DisplayTextLabel>();
                Assert.IsNotNull(font, "Big TAX number uses the display font.");
                Assert.IsTrue(font.UsingGlyphs);
                Assert.AreEqual("100", big.text, "Round 1 tax due 100 with no debt.");

                Assert.AreEqual("TAX", Child(canvas, EconomyHud.TaxCaptionName).GetComponent<Text>().text);
                // The original detailed tax line is still there (small, in the top-right panel).
                Transform economyPanel = Child(canvas, EconomyHud.PanelName);
                Assert.AreEqual("Tax: 100 (due Day 3)", Child(Child(economyPanel, EconomyHud.EconomyExtrasName), EconomyHud.TaxTextName).GetComponent<Text>().text);

                Assert.AreEqual(1, economy.ServerAdvanceDay(4));
                yield return null;
                string expected = EconomyHud.FormatTaxDue(economy.CurrentTax, economy.RoundPaid, economy.Debt);
                Assert.AreEqual("295", expected, "After the missed settlement: 220 tax + 75 debt.");
                Assert.AreEqual(expected, big.text, "Big number follows unpaid tax + debt.");
                Assert.AreEqual(0f, rect.anchoredPosition.x, 0.01f, "Horizontally centred on the canvas.");
                hud.Unbind();
                Object.Destroy(hudGo);
            }
            finally
            {
                if (manager != null && manager.IsListening) manager.Shutdown();
                if (economyGo != null) Object.Destroy(economyGo);
                if (managerGo != null) Object.Destroy(managerGo);
            }

            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator HudLayout_TopRight_DayAboveMoney_AndBottomCentre_BarsAndHandSlots()
        {
            var playerGo = new GameObject("HudLayoutPlayerHud");
            var combatGo = new GameObject("HudLayoutCombatHud");
            var dayNightGo = new GameObject("HudLayoutDayNightHud");
            var economyGo = new GameObject("HudLayoutEconomyHud");
            var farmGo = new GameObject("HudLayoutFarmHud");
            var dungeonGo = new GameObject("HudLayoutDungeonHud");
            playerGo.AddComponent<PlayerHud>();
            combatGo.AddComponent<CombatHud>();
            dayNightGo.AddComponent<DayNightHud>();
            economyGo.AddComponent<EconomyHud>();
            farmGo.AddComponent<FarmHud>();
            dungeonGo.AddComponent<DungeonHud>();
            yield return null;

            // ---- Owner request B: Money is shown again on the HUD (top-right under DayNight);
            // Debt/Tax detail/Special stay hidden (shown in the Inventory header). Farm-stock and
            // dungeon panels remain hidden from the HUD. ----
            CanvasGroup economyGroup = Child(economyGo.transform, "EconomyCanvas/EconomyPanel").GetComponent<CanvasGroup>();
            Assert.IsNull(economyGroup, "EconomyPanel (Money row) is visible again on the HUD.");
            Transform economyExtras = Child(economyGo.transform, "EconomyCanvas/EconomyPanel/" + EconomyHud.EconomyExtrasName);
            CanvasGroup extrasGroup = economyExtras.GetComponent<CanvasGroup>();
            Assert.IsNotNull(extrasGroup, "Debt/Tax/Special extras group is hidden via CanvasGroup.");
            Assert.AreEqual(0f, extrasGroup.alpha, "Debt/Tax/Special rows are not displayed on the HUD.");
            Transform hiddenMoney = Child(economyGo.transform, "EconomyCanvas/EconomyPanel/" + EconomyHud.MoneyTextName);
            Assert.IsTrue(hiddenMoney.gameObject.activeInHierarchy, "Money row is visible on the HUD.");
            Assert.IsNotNull(hiddenMoney.GetComponentInParent<CanvasGroup>() == null || hiddenMoney.GetComponentInParent<CanvasGroup>().alpha > 0.99f ? hiddenMoney : null, "Money row is not hidden by a CanvasGroup.");
            CanvasGroup farmGroup = Child(farmGo.transform, "FarmCanvas/FarmStockPanel").GetComponent<CanvasGroup>();
            Assert.IsNotNull(farmGroup, "FarmStockPanel hidden group exists.");
            Assert.AreEqual(0f, farmGroup.alpha, "Seeds/Fertilizer/Rice stock panel is not displayed on the HUD.");
            CanvasGroup dungeonGroup = Child(dungeonGo.transform, "DungeonCanvas/DungeonPanel").GetComponent<CanvasGroup>();
            Assert.IsNotNull(dungeonGroup, "DungeonPanel hidden group exists.");
            Assert.AreEqual(0f, dungeonGroup.alpha, "Floor / Not in dungeon panel is not displayed on the HUD.");
            Assert.IsNull(Child(dayNightGo.transform, "DayNightCanvas/DayNightPanel").GetComponent<CanvasGroup>(), "DayNightPanel stays visible on the HUD.");
            Assert.IsNull(Child(economyGo.transform, "EconomyCanvas/" + EconomyHud.BigTaxTextName).GetComponentInParent<CanvasGroup>(), "Big red TAX number stays visible.");

            // ---- Top-right: DayNightPanel, then EconomyPanel directly below with Money on top ----
            Transform dayPanel = Child(dayNightGo.transform, "DayNightCanvas/DayNightPanel");
            RectTransform dayRect = (RectTransform)dayPanel;
            Assert.AreEqual(new Vector2(1f, 1f), dayRect.anchorMin, "Day panel is anchored top-right.");
            Assert.AreEqual(new Vector2(1f, 1f), dayRect.anchorMax);
            Assert.AreEqual(new Vector2(1f, 1f), dayRect.pivot);
            RectTransform dayIcon = (RectTransform)Child(dayPanel, "SkyIcon");
            Assert.IsNotNull(dayPanel.Find("SkyIcon").GetComponent<Image>().sprite, "Sky icon uses icon_sun/icon_moon sprite.");
            Assert.Greater(Child(dayPanel, "DayText").GetComponent<Text>().fontSize, Child(dayPanel, "PhaseText").GetComponent<Text>().fontSize);

            Transform economyPanel = Child(economyGo.transform, "EconomyCanvas/EconomyPanel");
            RectTransform economyRect = (RectTransform)economyPanel;
            Assert.AreEqual(new Vector2(1f, 1f), economyRect.anchorMin, "Money/economy panel is anchored top-right.");
            Assert.AreEqual(new Vector2(1f, 1f), economyRect.anchorMax);
            float dayBottomOffset = -dayRect.anchoredPosition.y + dayRect.rect.height;
            float economyTopOffset = -economyRect.anchoredPosition.y;
            Assert.GreaterOrEqual(economyTopOffset, dayBottomOffset - 0.01f, "Money panel starts below the Day panel.");
            Assert.LessOrEqual(economyTopOffset - dayBottomOffset, 16f, "Money sits right under Day (small gap).");

            RectTransform moneyRect = (RectTransform)Child(economyPanel, EconomyHud.MoneyTextName);
            RectTransform debtRect = (RectTransform)Child(economyExtras, EconomyHud.DebtTextName);
            RectTransform taxRect = (RectTransform)Child(economyExtras, EconomyHud.TaxTextName);
            RectTransform specialRect = (RectTransform)Child(economyExtras, EconomyHud.SpecialTextName);
            Assert.Less(-debtRect.anchoredPosition.y, -taxRect.anchoredPosition.y, "Debt above Tax detail.");
            Assert.Less(-taxRect.anchoredPosition.y, -specialRect.anchoredPosition.y, "Tax above Special.");
            Assert.Greater(moneyRect.anchoredPosition.y, -38f, "Money row is the top row of the Economy panel, right under Day.");
            Assert.IsNotNull(economyPanel.Find("MoneyIcon")?.GetComponent<Image>().sprite, "Coin icon next to Money.");
            Assert.AreEqual(UiTheme.Sprite("icon_coin"), economyPanel.Find("MoneyIcon").GetComponent<Image>().sprite);

            // Right column stays ordered: DayNight 16..96, Economy 100..200, Farm 208.., Dungeon 314..
            Assert.GreaterOrEqual(economyTopOffset + economyRect.rect.height, dayBottomOffset);
            Assert.LessOrEqual(economyRect.anchoredPosition.y, -100f);
            Assert.GreaterOrEqual(dayRect.anchoredPosition.y, -16f - 0.01f, "Day panel stays at the very top.");
            Assert.GreaterOrEqual(economyRect.anchoredPosition.y, -100.01f, "Economy panel is directly under Day.");

            // ---- Left: bag + Tab button ----
            Transform playerCanvas = playerGo.transform.Find(PlayerHud.CanvasName);
            Assert.IsNotNull(playerCanvas);
            Transform tabButton = Child(playerCanvas, PlayerHud.InventoryButtonName);
            Button button = tabButton.GetComponent<Button>();
            Assert.IsNotNull(button, "Inventory button is clickable.");
            Assert.IsNotNull(tabButton.GetComponent<Image>(), "Inventory button has a themed plate.");
            Image bagIcon = Child(tabButton, "BagIcon").GetComponent<Image>();
            Assert.AreEqual(UiTheme.Sprite("icon_bag"), bagIcon.sprite, "Bag icon points at icon_bag.");
            Text tabLabel = Child(tabButton, "Label").GetComponent<Text>();
            Assert.AreEqual("Tab", tabLabel.text, "The badge says Tab.");
            RectTransform tabRect = (RectTransform)tabButton;
            Assert.AreEqual(0f, tabRect.anchorMin.x, 0.001f, "Inventory button is anchored on the left.");
            Assert.AreEqual(1f, tabRect.anchorMin.y, 0.001f, "Inventory button is in the upper-left area.");
            Assert.Less(tabRect.anchoredPosition.x, 80f);

            // ---- Bottom-centre: PlayerPanel cluster ----
            Transform panel = Child(playerCanvas, PlayerHud.PanelName);
            RectTransform panelRect = (RectTransform)panel;
            Assert.AreEqual(new Vector2(0.5f, 0f), panelRect.anchorMin, "Player cluster anchored bottom-centre.");
            Assert.AreEqual(new Vector2(0.5f, 0f), panelRect.anchorMax);
            Assert.AreEqual(new Vector2(0.5f, 0f), panelRect.pivot);
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), panel.GetComponent<Image>().sprite, "Sprite token kept on the container.");
            Assert.AreEqual(0f, panel.GetComponent<Image>().color.a, "PlayerPanel stays an invisible carrier; the visible frame is BarsFrame.");

            // Owner feedback (HUD v4): a visible 9-slice panel_wood rectangle frame sits behind
            // the compact Stamina/Mana/HP bar group (220x62, centred on the cluster).
            Transform barsFrame = Child(panel, PlayerHud.BarsFrameName);
            RectTransform frameRect = (RectTransform)barsFrame;
            Image frameImage = barsFrame.GetComponent<Image>();
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), frameImage.sprite, "BarsFrame uses the panel_wood 9-slice sprite.");
            Assert.AreEqual(Image.Type.Sliced, frameImage.type, "BarsFrame is a 9-slice frame.");
            Assert.Greater(frameImage.color.a, 0.95f, "BarsFrame is visibly opaque (wood frame shown again).");
            Assert.AreEqual(220f, frameRect.rect.width, 0.01f, "Frame width wraps the compact bars.");
            Assert.AreEqual(62f, frameRect.rect.height, 0.01f, "Frame height wraps the 3 compact bars.");
            float frameCentre = frameRect.anchoredPosition.x + frameRect.rect.width * 0.5f;
            Assert.AreEqual(220f, frameCentre, 0.01f, "Wood frame is centred on the 440-wide cluster.");
            float frameTopEdge = panelRect.anchoredPosition.y + panelRect.rect.height + frameRect.anchoredPosition.y;
            float frameBottomEdge = frameTopEdge - frameRect.rect.height;

            Transform staminaBar = Child(panel, "StaminaBar");
            Transform manaBar = Child(panel, "ManaBar");
            RectTransform staminaRect = (RectTransform)staminaBar;
            RectTransform manaRect = (RectTransform)manaBar;
            Assert.Less(-staminaRect.anchoredPosition.y, -manaRect.anchoredPosition.y, "Stamina is the top bar, Mana in the middle.");
            Assert.That(staminaRect.rect.width, Is.InRange(180f, 200f), "Owner feedback: bars shrink to ~180-200 wide.");
            Assert.AreEqual(190f, staminaRect.rect.width, 0.01f, "Stamina bar width (compact).");
            Assert.AreEqual(190f, manaRect.rect.width, 0.01f, "Mana bar width (compact).");
            Assert.AreEqual(12f, staminaRect.rect.height, 0.01f, "Stamina bar height (compact).");
            Assert.AreEqual(12f, manaRect.rect.height, 0.01f, "Mana bar height (compact).");
            Assert.AreEqual(staminaRect.anchoredPosition.x + staminaRect.rect.width * 0.5f,
                manaRect.anchoredPosition.x + manaRect.rect.width * 0.5f, 0.01f, "Stamina and Mana bars share the centre line.");
            Assert.AreEqual(frameCentre, staminaRect.anchoredPosition.x + staminaRect.rect.width * 0.5f, 0.01f, "Bars are centred inside the wood frame.");
            Color staminaTint = Child(staminaBar, "Fill").GetComponent<Image>().color;
            Color manaTint = Child(manaBar, "Fill").GetComponent<Image>().color;
            Assert.AreEqual(UiTheme.StaminaTint, staminaTint);
            Assert.AreEqual(UiTheme.ManaTint, manaTint);
            Assert.Greater(staminaTint.r, 0.85f, "Stamina tint is gold (r).");
            Assert.Greater(staminaTint.g, 0.6f, "Stamina tint is gold (g).");
            Assert.Less(staminaTint.b, 0.45f, "Stamina tint is gold (b).");
            Assert.Greater(manaTint.b, 0.8f, "Mana tint is cyan (b).");
            Assert.Greater(manaTint.g, 0.6f, "Mana tint is cyan (g).");
            Assert.Less(manaTint.r, 0.45f, "Mana tint is cyan (r).");

            // ---- Bottom-centre: compact red HP bar from CombatHud, same size as Stamina/Mana ----
            Transform combatPanel = Child(combatGo.transform, "CombatCanvas/CombatPanel");
            Transform combatCanvas = combatGo.transform.Find("CombatCanvas");
            Assert.IsNotNull(combatCanvas);
            RectTransform combatPanelRect = (RectTransform)combatPanel;
            Assert.AreEqual(new Vector2(0.5f, 0f), combatPanelRect.anchorMin, "Combat HUD carrier shares the bottom-centre anchor.");
            Assert.AreEqual(new Vector2(0.5f, 0f), combatPanelRect.anchorMax);
            Transform hpBar = Child(combatPanel, "HpBar");
            RectTransform hpRect = (RectTransform)hpBar;
            Assert.AreEqual(190f, hpRect.rect.width, 0.01f, "Owner feedback: HP bar matches the compact Stamina/Mana width (190).");
            Assert.AreEqual(manaRect.rect.width, hpRect.rect.width, 0.01f, "HP bar width equals Stamina/Mana width.");
            Assert.AreEqual(12f, hpRect.rect.height, 0.01f, "HP bar height equals Stamina/Mana height (12).");
            Assert.LessOrEqual(hpRect.rect.width, staminaRect.rect.width + 0.01f, "HP is not wider than Stamina.");
            Color hpTint = Child(hpBar, "Fill").GetComponent<Image>().color;
            Assert.AreEqual(UiTheme.HpTint, hpTint);
            Assert.Greater(hpTint.r, 0.7f, "HP tint is red (r).");
            Assert.Less(hpTint.g, 0.35f, "HP tint is red (g).");
            Assert.AreEqual(125f + 190f * 0.5f, hpRect.anchoredPosition.x + hpRect.rect.width * 0.5f, 0.01f,
                "HP bar shares the same centre line as Stamina/Mana (both carriers are 440 wide, bottom-centre).");
            // Top-left anchors: anchoredPosition.y = -topOffset, the rect extends downward, so an
            // edge measured from the screen bottom is panelBottom + panelHeight - topOffset (- height).
            float staminaTopEdge = panelRect.anchoredPosition.y + panelRect.rect.height + staminaRect.anchoredPosition.y;
            float staminaBottomEdge = staminaTopEdge - staminaRect.rect.height;
            float manaTopEdge = panelRect.anchoredPosition.y + panelRect.rect.height + manaRect.anchoredPosition.y;
            float manaBottomEdge = manaTopEdge - manaRect.rect.height;
            float hpTopEdge = combatPanelRect.anchoredPosition.y + combatPanelRect.rect.height + hpRect.anchoredPosition.y;
            float hpBottomEdge = hpTopEdge - hpRect.rect.height;
            Assert.LessOrEqual(manaTopEdge, staminaBottomEdge + 0.01f, "Mana sits below Stamina.");
            Assert.LessOrEqual(staminaBottomEdge - manaTopEdge, 8f, "Stamina and Mana are tightly stacked (compact group).");
            Assert.LessOrEqual(hpTopEdge, manaBottomEdge + 0.01f, "HP bar sits below Mana.");
            Assert.LessOrEqual(manaBottomEdge - hpTopEdge, 8f, "HP bar is stacked tightly under Mana.");
            Assert.GreaterOrEqual(manaBottomEdge - hpTopEdge, 0f);
            Assert.GreaterOrEqual(hpBottomEdge, panelRect.anchoredPosition.y, "HP bar stays above the screen bottom.");
            // All three bars live inside the visible wood frame.
            Assert.LessOrEqual(staminaTopEdge, frameTopEdge + 0.01f, "Stamina top stays inside the wood frame.");
            Assert.GreaterOrEqual(hpBottomEdge, frameBottomEdge - 0.01f, "HP bottom stays inside the wood frame.");
            Assert.GreaterOrEqual(staminaRect.anchoredPosition.x, frameRect.anchoredPosition.x, "Bars are horizontally inside the frame.");
            Assert.LessOrEqual(staminaRect.anchoredPosition.x + staminaRect.rect.width, frameRect.anchoredPosition.x + frameRect.rect.width + 0.01f);
            Assert.AreEqual(16f, ((RectTransform)Child(panel, "StaminaIcon")).rect.width, 0.01f, "Icons shrink with the compact bars.");
            Assert.AreEqual(16f, ((RectTransform)Child(combatPanel, "HpIcon")).rect.width, 0.01f);

            // ---- Hand: two gray slots under the HP bar, in the bottom cluster ----
            Transform handSlots = Child(panel, PlayerHud.HandSlotsRootName);
            RectTransform handRootRect = (RectTransform)handSlots;
            Transform slot0 = Child(handSlots, PlayerHud.HandSlotPrefix + "0");
            Transform slot1 = Child(handSlots, PlayerHud.HandSlotPrefix + "1");
            Assert.AreEqual(2, handSlots.childCount, "Hand has exactly two slots.");
            Image slot0Image = slot0.GetComponent<Image>();
            Assert.AreEqual(UiTheme.Sprite("panel_slot"), slot0Image.sprite, "Hand slots use the themed slot sprite.");
            RectTransform slot0Rect = (RectTransform)slot0;
            float handTopEdge = panelRect.anchoredPosition.y + panelRect.rect.height + handRootRect.anchoredPosition.y;
            Assert.LessOrEqual(handTopEdge, hpBottomEdge + 0.01f, "Hand slots sit below the HP bar.");
            Assert.GreaterOrEqual(hpBottomEdge - handTopEdge, -0.01f);
            Assert.Less(hpBottomEdge - handTopEdge, 24f, "Hand slots sit right under the HP bar.");
            Assert.AreEqual(slot0Rect.sizeDelta.x, ((RectTransform)slot1).sizeDelta.x, 0.01f);
            Assert.Less(slot0Rect.anchoredPosition.x, ((RectTransform)slot1).anchoredPosition.x, "Two hand slots side by side.");

            // Owner feedback (HUD v2): the whole cluster hugs the bottom edge — Hand slots lowest
            // (~14–18 px bottom margin), bars stacked just above (HP↔Hand gap ~10–14 px), and no
            // weight / potions / hint / hand text rows stretching below the slots.
            float handBottomEdge = handTopEdge - slot0Rect.sizeDelta.y;
            Assert.That(handBottomEdge, Is.InRange(10f, 24f), "Hand slots sit ~14–18 px above the bottom edge.");
            Assert.That(hpBottomEdge - handTopEdge, Is.InRange(8f, 16f), "Only a small ~10–14 px gap between the HP bar and the Hand slots.");
            Assert.LessOrEqual(staminaTopEdge, 176f, "Bars stack sits in the lower part of the 540-high reference screen.");
            Assert.GreaterOrEqual(staminaTopEdge, 120f);
            Assert.LessOrEqual(panelRect.anchoredPosition.y + panelRect.rect.height, 176f, "No tall cluster extending into mid-screen.");
            foreach (string hiddenName in new[] { PlayerHud.WeightTextName, PlayerHud.PotionTextName, PlayerHud.HintTextName, PlayerHud.HandTextName, "WeightBar" })
            {
                Transform hidden = panel.Find(hiddenName);
                Assert.IsNotNull(hidden, hiddenName + " object is kept for the old tests/contract.");
                Assert.IsFalse(hidden.gameObject.activeSelf, hiddenName + " is hidden on the HUD (data lives in the Inventory window).");
            }

            // The Mana/Stamina labels stay overlaid on their bars.
            Assert.IsTrue(Child(panel, PlayerHud.ManaTextName).gameObject.activeSelf);
            Assert.IsTrue(Child(panel, PlayerHud.StaminaTextName).gameObject.activeSelf);

            // ---- Prompt just above the bottom cluster ----
            Transform promptPanel = Child(playerCanvas, PlayerHud.PromptPanelName);
            RectTransform promptRect = (RectTransform)promptPanel;
            Assert.AreEqual(new Vector2(0.5f, 0f), promptRect.anchorMin, "Prompt is bottom-centre.");
            Assert.GreaterOrEqual(promptRect.anchoredPosition.y, panelRect.anchoredPosition.y + panelRect.rect.height,
                "Prompt sits above the HUD cluster.");

            // Cluster fits in the 960x540 reference layout and does not cover the big TAX number.
            Assert.LessOrEqual(panelRect.anchoredPosition.y + panelRect.rect.height, 270f, "Cluster stays in the lower half.");

            Object.Destroy(playerGo);
            Object.Destroy(combatGo);
            Object.Destroy(dayNightGo);
            Object.Destroy(economyGo);
            Object.Destroy(farmGo);
            Object.Destroy(dungeonGo);
        }

        [UnityTest]
        public IEnumerator PlayerHud_HandSlots_ShowSelectedAndNextItem_AndTabButton_OpensInventory()
        {
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject inventoryPrefab = Resources.Load<GameObject>("Network/PlayerInventory");
            Assert.IsNotNull(economyPrefab);
            Assert.IsNotNull(inventoryPrefab);
            _managerGo = new GameObject("HudLayoutNetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport };
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(inventoryPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());
            _economyGo = Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(100, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
            _inventoryGo = Object.Instantiate(inventoryPrefab);
            _inventory = _inventoryGo.GetComponent<PlayerInventory>();
            _inventory.ConfigureServer(ItemRules.MaxMana, ItemRules.MaxStamina, 0);
            _inventoryGo.GetComponent<NetworkObject>().Spawn(true);
            yield return null;

            _hudGo = new GameObject("HudLayoutPlayerHud");
            _hud = _hudGo.AddComponent<PlayerHud>();
            yield return null;
            _hud.Bind(_inventory);
            yield return null;

            Transform panel = Child(_hudGo.transform, PlayerHud.CanvasName + "/" + PlayerHud.PanelName);
            Transform slots = Child(panel, PlayerHud.HandSlotsRootName);
            Text slot0Name = Child(slots, PlayerHud.HandSlotPrefix + "0/Name").GetComponent<Text>();
            Text slot1Name = Child(slots, PlayerHud.HandSlotPrefix + "1/Name").GetComponent<Text>();
            Image slot0Icon = Child(slots, PlayerHud.HandSlotPrefix + "0/Icon").GetComponent<Image>();
            Assert.AreEqual("Empty", slot0Name.text, "Empty hand slot before any gear is owned.");
            Assert.AreEqual("Empty", slot1Name.text);
            Assert.IsFalse(slot0Icon.enabled, "Empty slot hides its icon.");

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "storm_staff"));
            yield return null;
            Assert.AreEqual("Storm Staff", slot0Name.text, "Slot 1 shows the held/selected item.");
            Assert.IsTrue(slot0Icon.enabled);
            Assert.AreEqual(UiTheme.Sprite(InventoryWindow.IconFor(ItemDatabase.Find("storm_staff"))), slot0Icon.sprite);
            Assert.AreEqual("Empty", slot1Name.text, "Second slot empty with a single item.");

            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "mana_root_ring"));
            yield return null;
            Assert.AreEqual("Storm Staff", slot0Name.text, "Slot 1 keeps the selected item.");
            Assert.AreEqual("Mana Root Ring", slot1Name.text, "Slot 2 previews the next item in [Q] cycle order.");
            Assert.AreEqual("Hand: Storm Staff", Child(panel, PlayerHud.HandTextName).GetComponent<Text>().text);

            Assert.IsTrue(_hud.InventoryButton.interactable, "Tab button is enabled once bound.");
            _hud.InventoryButton.onClick.Invoke();
            yield return null;
            InventoryWindow window = InventoryWindow.Instance;
            Assert.IsNotNull(window, "Clicking the Tab button opens the Inventory window.");
            Assert.IsTrue(window.IsOpen, "Inventory window is open after clicking the Tab button.");
            Assert.AreSame(_inventory, window.BoundInventory, "The window shows the bound player's real inventory.");
            Assert.AreEqual(2, window.VisibleGearSlotCount, "Inventory lists both carried items.");

            _hud.InventoryButton.onClick.Invoke();
            yield return null;
            Assert.IsFalse(window.IsOpen, "Clicking the Tab button again closes the Inventory window.");

            _hud.Unbind();
            yield return null;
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
            foreach (InventoryWindow window in Object.FindObjectsByType<InventoryWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (window != null) Object.Destroy(window.gameObject);
            }

            foreach (PlayerInventory leftover in Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                Object.Destroy(leftover.gameObject);
            }

            EconomyManager leftoverEconomy = Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) Object.Destroy(leftoverEconomy.gameObject);
            yield return null;
            yield return null;
        }
    }
}
