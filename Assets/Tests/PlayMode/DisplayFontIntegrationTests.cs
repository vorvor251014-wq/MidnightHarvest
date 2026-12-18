using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// The Midnight Harvest Display font on the real UI: the text-only lobby title banner, the
    /// primary main-menu buttons, the panel headings (lobby / settings / shop) and dynamic shop
    /// titles. The original Text components and their strings stay in place; no logo is used.
    /// </summary>
    public class DisplayFontIntegrationTests
    {
        private readonly List<GameObject> _roots = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            DisplayText.GlyphProvider = null;
            DisplayText.ResetGlyphCache();
            _roots.Clear();
        }

        [TearDown]
        public void TearDown()
        {
            DisplayText.GlyphProvider = null;
            DisplayText.ResetGlyphCache();
            for (int i = 0; i < _roots.Count; i++)
            {
                if (_roots[i] != null) Object.Destroy(_roots[i]);
            }
            _roots.Clear();
        }

        private static void AssertRenderedWithDisplayFont(Text label, string expectedText, int expectedGlyphs)
        {
            Assert.IsNotNull(label, "Original Text component must stay reachable.");
            DisplayTextLabel adapter = label.GetComponent<DisplayTextLabel>();
            Assert.IsNotNull(adapter, label.name + " should use the Midnight Harvest Display font.");
            Assert.AreSame(label, adapter.Label, "The adapter keeps the original Text component.");
            Assert.IsTrue(adapter.UsingGlyphs, label.name + " should draw glyphs, not the legacy font.");
            Assert.IsFalse(adapter.IsFallback);
            Assert.IsTrue(label.text.StartsWith(expectedText), "Original label text: " + label.text);
            Assert.AreEqual(expectedGlyphs, adapter.Display.VisibleGlyphCount, label.name + " glyph count.");

            int enabled = 0;
            IReadOnlyList<Image> glyphs = adapter.Display.GlyphImages;
            for (int i = 0; i < glyphs.Count; i++)
            {
                Image glyph = glyphs[i];
                if (!glyph.enabled) continue;
                enabled++;
                Assert.IsNotNull(glyph.sprite, "Every visible glyph needs a display-font sprite.");
                Assert.IsFalse(glyph.raycastTarget, "Font glyphs must never block clicks.");
            }
            Assert.AreEqual(expectedGlyphs, enabled, "Enabled glyph images match the visible glyph count.");

            RectTransform rect = (RectTransform)label.transform;
            Assert.LessOrEqual(adapter.Display.LayoutWidth, rect.rect.width + 0.05f, label.name + " fits its frame width.");
            Assert.LessOrEqual(adapter.Display.LayoutHeight, rect.rect.height + 0.05f, label.name + " fits its frame height.");

            Debug.Log("[DisplayFont] " + label.name + " text='" + label.text + "' glyphs=" + enabled
                + " scale=" + adapter.Display.LayoutScale
                + " rect=" + rect.rect.width + "x" + rect.rect.height
                + " layout=" + adapter.Display.LayoutWidth.ToString("F1") + "x" + adapter.Display.LayoutHeight.ToString("F1")
                + " color=" + label.color);
        }

        [UnityTest]
        public IEnumerator Lobby_TitleAndPrimaryButtons_RenderWithDisplayFont_AndKeepOriginalText()
        {
            var go = new GameObject("DisplayFontLobby");
            _roots.Add(go);
            go.AddComponent<LobbyHud>();
            yield return null;

            Transform main = go.transform.Find(LobbyHud.CanvasName + "/" + LobbyHud.MainPanelName);
            Assert.IsNotNull(main);

            Transform banner = main.Find(LobbyHud.TitleBannerName);
            Assert.IsNull(banner.Find("TitleEmblem"), "No logo: the title banner stays text-only.");
            Transform titleTransform = banner.Find(LobbyHud.TitleTextName);
            Text titleText = titleTransform.GetComponent<Text>();
            Assert.AreEqual(UiTheme.Ink, titleText.color, "Title colour is unchanged (dark ink on parchment).");
            AssertRenderedWithDisplayFont(titleText, LobbyRules.MainTitleText, 15);
            Assert.AreEqual("TitleText", titleText.gameObject.name, "Original object name is kept.");
            Assert.IsNotNull(titleTransform.Find("DisplayGlyphs"), "Glyphs live on a generated child so the label stays intact.");
            foreach (Image glyph in titleText.GetComponent<DisplayTextLabel>().Display.GlyphImages)
            {
                if (glyph.enabled) Assert.AreEqual(UiTheme.Ink, glyph.color, "Mono glyphs take the label's ink colour.");
            }

            var primary = new[]
            {
                new { Name = LobbyHud.SoloButtonName, Text = LobbyRules.MainSoloLabel, Glyphs = 4 },
                new { Name = LobbyHud.CoopButtonName, Text = LobbyRules.MainCoopLabel, Glyphs = 4 },
                new { Name = LobbyHud.SettingsButtonName, Text = LobbyRules.MainSettingsLabel, Glyphs = 8 },
                new { Name = LobbyHud.QuitButtonName, Text = LobbyRules.MainQuitLabel, Glyphs = 4 },
            };
            foreach (var entry in primary)
            {
                Transform labelTransform = main.Find(entry.Name + "/Label");
                Text label = labelTransform.GetComponent<Text>();
                Assert.AreEqual(entry.Text, label.text, entry.Name + " label text is unchanged.");
                Assert.AreEqual("Label", label.gameObject.name);
                AssertRenderedWithDisplayFont(label, entry.Text, entry.Glyphs);
                Assert.AreEqual(UiTheme.Ink, label.color);
                foreach (Image glyph in label.GetComponent<DisplayTextLabel>().Display.GlyphImages)
                {
                    if (glyph.enabled) Assert.AreEqual(UiTheme.Ink, glyph.color, entry.Name + " glyphs use the ink label colour.");
                }
            }

            // Lobby panel heading: the panel starts hidden, so open it for a frame (the adapter
            // configures its glyphs in OnEnable) and assert the heading renders with the display font.
            GameObject lobbyPanel = go.transform.Find(LobbyHud.CanvasName + "/" + LobbyHud.LobbyPanelName).gameObject;
            Assert.IsFalse(lobbyPanel.activeSelf, "Lobby panel is hidden on the main menu.");
            lobbyPanel.SetActive(true);
            Text lobbyTitle = lobbyPanel.transform.Find(LobbyHud.LobbyTitleTextName).GetComponent<Text>();
            Assert.AreEqual(LobbyRules.LobbyTitleText, lobbyTitle.text);
            AssertRenderedWithDisplayFont(lobbyTitle, LobbyRules.LobbyTitleText, 5);
            lobbyPanel.SetActive(false);
            yield return null;
            Assert.IsTrue(lobbyTitle.enabled, "Hiding the lobby panel restores the legacy Text label.");
        }

        [UnityTest]
        public IEnumerator SettingsPanel_Title_RendersWithDisplayFont_AndRestoresTextWhenHidden()
        {
            var go = new GameObject("DisplayFontSettings");
            _roots.Add(go);
            go.AddComponent<AudioSettingsPanel>();
            yield return null;

            Transform panel = go.transform.Find(AudioSettingsPanel.PanelName);
            Assert.IsNotNull(panel);
            panel.gameObject.SetActive(true);
            yield return null;

            Text title = panel.Find(AudioSettingsPanel.TitleTextName).GetComponent<Text>();
            Assert.AreEqual(LobbyRules.SettingsTitleText, title.text, "Settings heading text is unchanged.");
            AssertRenderedWithDisplayFont(title, LobbyRules.SettingsTitleText, 13);

            panel.gameObject.SetActive(false);
            yield return null;
            Assert.IsTrue(title.enabled, "Hiding the settings panel hands the label back to the legacy Text.");
            DisplayTextLabel adapter = title.GetComponent<DisplayTextLabel>();
            Assert.IsFalse(adapter.UsingGlyphs);

            panel.gameObject.SetActive(true);
            yield return null;
            AssertRenderedWithDisplayFont(title, LobbyRules.SettingsTitleText, 13);
        }

        [UnityTest]
        public IEnumerator ShopWindow_Title_RendersWithDisplayFont_AndFollowsDynamicTitles()
        {
            var go = new GameObject("DisplayFontShop");
            _roots.Add(go);
            ShopWindow window = go.AddComponent<ShopWindow>();
            yield return null;

            string currentTitle = "RICE BUYER";
            ShopWindowRow[] rows = { new ShopWindowRow { Label = "Sell 1 Rice", ButtonLabel = "Sell", Enabled = false } };
            window.Open(currentTitle, () => new ShopWindowState { Title = currentTitle, Info = "Rice 0", Rows = rows });
            yield return null;

            Transform panel = go.transform.Find(ShopWindow.CanvasName + "/" + ShopWindow.PanelName);
            Assert.IsNotNull(panel);
            Assert.IsTrue(panel.gameObject.activeInHierarchy, "Shop panel opens.");
            Text title = panel.Find(ShopWindow.TitleTextName).GetComponent<Text>();
            DisplayTextLabel adapter = title.GetComponent<DisplayTextLabel>();
            AssertRenderedWithDisplayFont(title, "RICE BUYER", 9);
            Color titleColor = title.color;
            foreach (Image glyph in adapter.Display.GlyphImages)
            {
                if (glyph.enabled) Assert.AreEqual(titleColor, glyph.color, "Shop title glyphs take the title colour.");
            }

            currentTitle = "FARM PLOTS";
            yield return null;
            Assert.AreEqual("FARM PLOTS", title.text, "Provider title change reaches the original Text.");
            AssertRenderedWithDisplayFont(title, "FARM PLOTS", 9);

            window.Close();
            yield return null;
            Assert.IsTrue(title.enabled, "Closing the window restores the original Text while hidden.");
            Assert.IsFalse(adapter.UsingGlyphs);

            currentTitle = "TAX COLLECTOR";
            window.Open(currentTitle, () => new ShopWindowState { Title = currentTitle, Info = "Tax due", Rows = rows });
            yield return null;
            AssertRenderedWithDisplayFont(title, "TAX COLLECTOR", 12);
        }
    }
}
