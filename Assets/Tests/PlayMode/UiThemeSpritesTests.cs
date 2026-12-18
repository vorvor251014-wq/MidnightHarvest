using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Verifies the themed sprites from Resources/UI are wired into the real HUDs and windows:
    /// wood frames + icons + bars in every HUD, and button/panel sprites with hover/pressed/
    /// disabled states in the ShopWindow and CraftingHud — while the existing object names stay
    /// intact so the rest of the test suite keeps finding them.
    /// </summary>
    public class UiThemeSpritesTests
    {
        private static Image ImageAt(Transform root, string path)
        {
            Transform t = root.Find(path);
            Assert.IsNotNull(t, "Missing UI object: " + path);
            Image image = t.GetComponent<Image>();
            Assert.IsNotNull(image, "No Image on: " + path);
            return image;
        }

        private static void AssertIcon(Transform root, string path, string spriteName)
        {
            Image icon = ImageAt(root, path);
            Assert.AreEqual(UiTheme.Sprite(spriteName), icon.sprite, path + " uses " + spriteName + ".");
            Assert.AreEqual(Color.white, icon.color, path + " keeps the baked icon colours.");
            Assert.IsFalse(icon.raycastTarget, path + " does not block clicks.");
        }

        [UnityTest]
        public IEnumerator PlayerHud_UsesWoodPanel_Icons_AndBars()
        {
            var go = new GameObject("ThemePlayerHud");
            go.AddComponent<PlayerHud>();
            yield return null;

            Transform panel = go.transform.Find(PlayerHud.CanvasName + "/" + PlayerHud.PanelName);
            Assert.IsNotNull(panel, "PlayerPanel still exists.");
            Image panelImage = panel.GetComponent<Image>();
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), panelImage.sprite, "PlayerPanel keeps the wood sprite token.");
            Assert.AreEqual(Image.Type.Sliced, panelImage.type);
            Assert.AreEqual(0f, panelImage.color.a, "Owner feedback: no brown wood frame around the bottom HUD cluster (plate hidden).");

            AssertIcon(panel, "ManaIcon", "icon_mana");
            AssertIcon(panel, "StaminaIcon", "icon_stamina");
            AssertIcon(panel, "WeightIcon", "icon_weight");
            AssertIcon(panel, "HandIcon", "icon_bag");
            AssertIcon(panel, "PotionIcon", "icon_potion");

            AssertBar(panel, "ManaBar", UiTheme.ManaTint);
            AssertBar(panel, "StaminaBar", UiTheme.StaminaTint);
            AssertBar(panel, "WeightBar", UiTheme.WeightTint);

            // Contract: original text object names and paths stay untouched.
            Assert.IsNotNull(panel.Find("ManaText")?.GetComponent<Text>());
            Assert.IsNotNull(panel.Find("StaminaText")?.GetComponent<Text>());
            Assert.IsNotNull(panel.Find("WeightText")?.GetComponent<Text>());
            Assert.IsNotNull(panel.Find("HandText")?.GetComponent<Text>());
            Assert.IsNotNull(panel.Find("PotionText")?.GetComponent<Text>());
            Assert.IsNotNull(panel.Find("HintText")?.GetComponent<Text>());

            Object.Destroy(go);
        }

        private static void AssertBar(Transform panel, string name, Color tint)
        {
            Image bg = ImageAt(panel, name);
            Assert.AreEqual(UiTheme.Sprite("bar_bg"), bg.sprite, name + " uses the bar_bg frame.");
            Assert.AreEqual(Image.Type.Sliced, bg.type);

            Transform fillTransform = panel.Find(name + "/Fill");
            Assert.IsNotNull(fillTransform, name + " has a Fill child.");
            Image fill = fillTransform.GetComponent<Image>();
            Assert.AreEqual(UiTheme.Sprite("bar_fill"), fill.sprite, name + " fill uses bar_fill.");
            Assert.AreEqual(Image.Type.Filled, fill.type, name + " fill is a Filled image for fillAmount.");
            Assert.AreEqual(Image.FillMethod.Horizontal, fill.fillMethod);
            Assert.AreEqual(tint, fill.color, name + " fill tint.");
        }

        [UnityTest]
        public IEnumerator OtherHuds_UseWoodPanels_AndIcons()
        {
            var dayNightGo = new GameObject("ThemeDayNightHud");
            dayNightGo.AddComponent<DayNightHud>();
            var economyGo = new GameObject("ThemeEconomyHud");
            economyGo.AddComponent<EconomyHud>();
            var farmGo = new GameObject("ThemeFarmHud");
            farmGo.AddComponent<FarmHud>();
            var dungeonGo = new GameObject("ThemeDungeonHud");
            dungeonGo.AddComponent<DungeonHud>();
            var combatGo = new GameObject("ThemeCombatHud");
            combatGo.AddComponent<CombatHud>();
            yield return null;

            Transform dayPanel = dayNightGo.transform.Find("DayNightCanvas/DayNightPanel");
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), dayPanel.GetComponent<Image>().sprite);
            AssertIcon(dayPanel, "SkyIcon", "icon_sun");
            Assert.IsNotNull(dayPanel.Find("DayText")?.GetComponent<Text>());
            Assert.IsNotNull(dayPanel.Find("PhaseText")?.GetComponent<Text>());
            Assert.IsNotNull(dayPanel.Find("TimerText")?.GetComponent<Text>());

            Transform economyPanel = economyGo.transform.Find("EconomyCanvas/EconomyPanel");
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), economyPanel.GetComponent<Image>().sprite);
            AssertIcon(economyPanel, "MoneyIcon", "icon_coin");
            Transform economyExtras = economyPanel.Find(EconomyHud.EconomyExtrasName);
            Assert.IsNotNull(economyExtras, "Hidden Debt/Tax/Special extras group exists.");
            AssertIcon(economyExtras, "DebtIcon", "icon_weight");
            AssertIcon(economyExtras, "TaxIcon", "icon_clock");
            AssertIcon(economyExtras, "SpecialIcon", "icon_special");
            Assert.IsNotNull(economyPanel.Find("MoneyText")?.GetComponent<Text>());
            Assert.IsNotNull(economyExtras.Find("SpecialText")?.GetComponent<Text>());

            Transform farmPanel = farmGo.transform.Find("FarmCanvas/FarmStockPanel");
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), farmPanel.GetComponent<Image>().sprite);
            AssertIcon(farmPanel, "SeedsIcon", "icon_seeds");
            AssertIcon(farmPanel, "FertilizerIcon", "icon_bag");
            AssertIcon(farmPanel, "RiceIcon", "icon_rice");
            Assert.IsNotNull(farmPanel.Find("SeedsText")?.GetComponent<Text>());
            Assert.IsNotNull(farmPanel.Find("RiceText")?.GetComponent<Text>());

            Transform dungeonPanel = dungeonGo.transform.Find("DungeonCanvas/DungeonPanel");
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), dungeonPanel.GetComponent<Image>().sprite);
            AssertIcon(dungeonPanel, "FloorIcon", "icon_floor");
            AssertIcon(dungeonPanel, "StatusIcon", "icon_hp");
            Assert.IsNotNull(dungeonPanel.Find("FloorText")?.GetComponent<Text>());
            Assert.IsNotNull(dungeonPanel.Find("StatusText")?.GetComponent<Text>());

            Transform combatPanel = combatGo.transform.Find("CombatCanvas/CombatPanel");
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), combatPanel.GetComponent<Image>().sprite);
            AssertIcon(combatPanel, "HpIcon", "icon_hp");
            AssertIcon(combatPanel, "StateIcon", "icon_special");
            AssertBar(combatPanel, "HpBar", UiTheme.HpTint);
            Assert.IsNotNull(combatPanel.Find("HpText")?.GetComponent<Text>());
            Assert.IsNotNull(combatPanel.Find("StateText")?.GetComponent<Text>());

            Object.Destroy(dayNightGo);
            Object.Destroy(economyGo);
            Object.Destroy(farmGo);
            Object.Destroy(dungeonGo);
            Object.Destroy(combatGo);
        }

        [UnityTest]
        public IEnumerator ShopWindow_UsesWoodFrame_SlotRows_AndGoldButtons()
        {
            var go = new GameObject("ThemeShopWindow");
            go.AddComponent<ShopWindow>();
            yield return null;

            Transform canvas = go.transform.Find(ShopWindow.CanvasName);
            Assert.IsNotNull(canvas, "ShopCanvas built.");
            Transform panel = canvas.Find(ShopWindow.PanelName);
            Assert.IsNotNull(panel, "ShopPanel built.");
            Image panelImage = panel.GetComponent<Image>();
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), panelImage.sprite, "ShopPanel uses the wood frame.");
            Assert.AreEqual(Image.Type.Sliced, panelImage.type);

            Transform row = panel.Find("ShopRows/Row_0");
            Assert.IsNotNull(row, "Row_0 built.");
            Assert.AreEqual(UiTheme.Sprite("panel_slot"), row.GetComponent<Image>().sprite, "Shop rows use the slot frame.");
            Assert.IsNotNull(row.Find("Label")?.GetComponent<Text>());

            Transform buyButton = row.Find("Button");
            Button button = buyButton.GetComponent<Button>();
            Assert.AreEqual(UiTheme.Sprite("button_normal"), buyButton.GetComponent<Image>().sprite, "Buy button uses button_normal.");
            Assert.AreEqual(UiTheme.Sprite("button_hover"), button.spriteState.highlightedSprite);
            Assert.AreEqual(UiTheme.Sprite("button_pressed"), button.spriteState.pressedSprite);
            Assert.AreEqual(UiTheme.Sprite("button_disabled"), button.spriteState.disabledSprite);
            Text buyLabel = buyButton.Find("Label").GetComponent<Text>();
            Assert.AreEqual("Buy", buyLabel.text, "Default button label unchanged.");
            Assert.AreEqual(UiTheme.Ink, buyLabel.color, "Label on the gold plate is dark ink.");

            Transform close = panel.Find(ShopWindow.CloseButtonName);
            Assert.AreEqual(UiTheme.Sprite("button_normal"), close.GetComponent<Image>().sprite, "Close button uses button_normal.");
            Assert.AreEqual("Close (Esc)", close.Find("Label").GetComponent<Text>().text);

            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator Lobby_MainMenu_UsesParchmentBanner_WithoutLogo_AndGoldButtons()
        {
            var go = new GameObject("ThemeLobbyHud");
            go.AddComponent<LobbyHud>();
            yield return null;

            Transform main = go.transform.Find("LobbyCanvas/MainPanel");
            Assert.IsNotNull(main, "MainPanel built.");
            Image shade = main.Find("BackdropShade").GetComponent<Image>();
            Assert.IsNull(shade.sprite, "BackdropShade stays a plain shade (no panel sprite).");

            Transform banner = main.Find("TitleBanner");
            Image bannerImage = banner.GetComponent<Image>();
            Assert.AreEqual(UiTheme.Sprite("panel_parchment"), bannerImage.sprite, "TitleBanner uses the parchment plaque.");
            Assert.AreEqual(Image.Type.Sliced, bannerImage.type);
            Assert.AreEqual(Color.white, bannerImage.color, "Baked parchment colours are not tinted.");

            Text title = banner.Find("TitleText").GetComponent<Text>();
            Assert.AreEqual(LobbyRules.MainTitleText, title.text, "Title text is unchanged.");
            Assert.AreEqual(UiTheme.Ink, title.color, "Dark ink title on the parchment plaque.");

            Assert.IsNull(banner.Find("TitleEmblem"), "The title stays text-only; no logo was requested.");

            Transform solo = main.Find("SoloButton");
            Button soloButton = solo.GetComponent<Button>();
            Assert.AreEqual(UiTheme.Sprite("button_normal"), solo.GetComponent<Image>().sprite, "Menu button uses button_normal.");
            Assert.AreEqual(Selectable.Transition.SpriteSwap, soloButton.transition, "Hover, pressed and disabled sprites must actually be used.");
            Assert.AreEqual(UiTheme.Sprite("button_hover"), soloButton.spriteState.highlightedSprite);
            Assert.AreEqual(UiTheme.Sprite("button_pressed"), soloButton.spriteState.pressedSprite);
            Assert.AreEqual(UiTheme.Sprite("button_disabled"), soloButton.spriteState.disabledSprite);
            Assert.AreEqual(UiTheme.Ink, solo.Find("Label").GetComponent<Text>().color);
            Assert.AreEqual(LobbyRules.MainSoloLabel, solo.Find("Label").GetComponent<Text>().text);

            Object.Destroy(go);
        }

        [UnityTest]
        public IEnumerator CraftingHud_UsesWoodPanel_AndGoldButtons()
        {
            var go = new GameObject("ThemeCraftingHud");
            go.AddComponent<CraftingHud>();
            yield return null;

            Transform canvas = go.transform.Find(CraftingHud.CanvasName);
            Transform panel = canvas.Find(CraftingHud.PanelName);
            Assert.IsNotNull(panel, "CraftingPanel built.");
            Assert.AreEqual(UiTheme.Sprite("panel_wood"), panel.GetComponent<Image>().sprite, "CraftingPanel uses the wood frame.");
            Assert.IsNotNull(panel.Find(CraftingHud.TitleTextName)?.GetComponent<Text>());

            Transform close = panel.Find(CraftingHud.CloseButtonName);
            Button button = close.GetComponent<Button>();
            Assert.AreEqual(UiTheme.Sprite("button_normal"), close.GetComponent<Image>().sprite, "Close button uses button_normal.");
            Assert.AreEqual(UiTheme.Sprite("button_hover"), button.spriteState.highlightedSprite);
            Assert.AreEqual(UiTheme.Sprite("button_pressed"), button.spriteState.pressedSprite);
            Assert.AreEqual(UiTheme.Sprite("button_disabled"), button.spriteState.disabledSprite);
            Assert.AreEqual(UiTheme.Ink, close.Find("Label").GetComponent<Text>().color);

            Object.Destroy(go);
        }
    }
}
