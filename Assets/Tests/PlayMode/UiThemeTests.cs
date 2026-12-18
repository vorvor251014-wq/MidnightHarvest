using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Midnight Harvest UI theme: legacy greybox panels/buttons/sliders are restyled with the
    /// themed 9-slice sprites from Resources/UI (panel_wood / panel_parchment / panel_slot /
    /// button_* / bar_bg / bar_fill) without tinting their baked colours, buttons get hover /
    /// pressed / disabled sprite states with dark ink labels, text turns warm cream, and the pass
    /// is idempotent and runs automatically for every canvas.
    /// </summary>
    public class UiThemeTests
    {
        [UnityTest]
        public IEnumerator Restyle_AppliesThemeSprites_WithButtonStates_AndIsIdempotent()
        {
            var canvasGo = new GameObject("ThemeTestCanvas", typeof(RectTransform));
            Canvas canvas = canvasGo.AddComponent<Canvas>();

            var panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            Image panel = panelGo.AddComponent<Image>();
            panel.color = new Color(0f, 0f, 0f, 0.55f);

            var navyGo = new GameObject("NavyPanel", typeof(RectTransform));
            navyGo.transform.SetParent(canvasGo.transform, false);
            Image navy = navyGo.AddComponent<Image>();
            navy.color = new Color(0.05f, 0.06f, 0.11f, 0.92f);

            var shadeGo = new GameObject("BackdropShade", typeof(RectTransform));
            shadeGo.transform.SetParent(canvasGo.transform, false);
            Image shade = shadeGo.AddComponent<Image>();
            shade.color = new Color(0f, 0f, 0f, 0.28f);

            var rowGo = new GameObject("Row", typeof(RectTransform));
            rowGo.transform.SetParent(canvasGo.transform, false);
            Image row = rowGo.AddComponent<Image>();
            row.color = new Color(0.10f, 0.12f, 0.18f, 0.85f);

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(canvasGo.transform, false);
            Image fill = fillGo.AddComponent<Image>();
            fill.color = new Color(0.3f, 0.55f, 0.85f, 1f);

            var trackGo = new GameObject("Track", typeof(RectTransform));
            trackGo.transform.SetParent(canvasGo.transform, false);
            Image track = trackGo.AddComponent<Image>();
            track.color = new Color(0.42f, 0.24f, 0.11f, 0.95f);

            var buttonGo = new GameObject("Button", typeof(RectTransform));
            buttonGo.transform.SetParent(canvasGo.transform, false);
            Image buttonImage = buttonGo.AddComponent<Image>();
            buttonImage.color = new Color(0.22f, 0.3f, 0.42f, 0.95f);
            Button button = buttonGo.AddComponent<Button>();
            button.targetGraphic = buttonImage;
            var labelGo = new GameObject("Label", typeof(RectTransform));
            labelGo.transform.SetParent(buttonGo.transform, false);
            Text label = labelGo.AddComponent<Text>();
            label.text = "Buy";
            label.color = Color.white;

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(canvasGo.transform, false);
            Text text = textGo.AddComponent<Text>();
            text.text = "Mana";
            text.color = Color.white;

            UiTheme.Restyle(canvasGo.transform);

            Sprite wood = UiTheme.Sprite("panel_wood");
            Sprite slot = UiTheme.Sprite("panel_slot");
            Assert.IsNotNull(wood, "panel_wood sprite ships in Resources/UI.");
            Assert.IsNotNull(slot, "panel_slot sprite ships in Resources/UI.");
            Assert.IsNotNull(UiTheme.Sprite("panel_parchment"), "panel_parchment sprite ships in Resources/UI.");

            Assert.AreEqual(wood, panel.sprite, "Black translucent panel -> panel_wood sprite.");
            Assert.AreEqual(Image.Type.Sliced, panel.type, "Panels use 9-slice borders.");
            Assert.AreEqual(Color.white, panel.color, "Baked wood sprite keeps its colours (no tint).");
            Assert.Greater(panel.pixelsPerUnitMultiplier, 1f, "Panel borders are scaled for small HUD frames.");

            Assert.AreEqual(wood, navy.sprite, "Navy deep panel -> panel_wood sprite.");
            Assert.AreEqual(Image.Type.Sliced, navy.type);
            Assert.AreEqual(Color.white, navy.color);

            Assert.IsNull(shade.sprite, "Backdrop shade over the lobby artwork is not turned into a panel.");
            Assert.AreEqual(new Color(0f, 0f, 0f, 0.28f), shade.color);

            Assert.AreEqual(slot, row.sprite, "Row / input -> panel_slot sprite.");
            Assert.AreEqual(Image.Type.Sliced, row.type);
            Assert.AreEqual(Color.white, row.color, "Row sprite keeps its baked colours.");

            Assert.AreEqual(UiTheme.Sprite("bar_fill"), fill.sprite, "Slider fill -> bar_fill sprite.");
            Assert.AreEqual(UiTheme.Sprite("bar_bg"), track.sprite, "Slider track -> bar_bg sprite.");
            Assert.AreEqual(UiTheme.SliderTint, fill.color, "Neutral bar_fill is tinted gold.");
            Assert.AreEqual(Color.white, track.color);

            Assert.AreEqual(UiTheme.Sprite("button_normal"), buttonImage.sprite, "Blue button -> button_normal sprite.");
            Assert.AreEqual(Image.Type.Sliced, buttonImage.type);
            Assert.AreEqual(Color.white, buttonImage.color);

            Assert.AreEqual(UiTheme.Cream.r, text.color.r, 0.001f, "White text -> warm cream.");
            Assert.AreEqual("Mana", text.text, "Restyle never changes text.");
            Assert.AreEqual(UiTheme.Ink, label.color, "Labels on the gold button plate turn dark ink.");
            Assert.AreEqual("Buy", label.text);

            SpriteState state = button.spriteState;
            Assert.AreEqual(UiTheme.Sprite("button_hover"), state.highlightedSprite, "Hover sprite is wired.");
            Assert.AreEqual(UiTheme.Sprite("button_hover"), state.selectedSprite, "Selected sprite is wired.");
            Assert.AreEqual(UiTheme.Sprite("button_pressed"), state.pressedSprite, "Pressed sprite is wired.");
            Assert.AreEqual(UiTheme.Sprite("button_disabled"), state.disabledSprite, "Disabled sprite is wired.");

            ColorBlock cb = button.colors;
            Assert.AreEqual(Color.white, cb.normalColor, "Sprite buttons are not tinted on normal state.");
            Assert.AreEqual(Color.white, cb.highlightedColor, "Sprite buttons are not tinted on hover.");
            Assert.AreEqual(Color.white, cb.pressedColor, "Sprite buttons are not tinted on press.");
            Assert.AreEqual(UiTheme.ButtonDisabledTint, cb.disabledColor, "Disabled state dims the sprite.");

            Sprite panelSpriteAfter = panel.sprite;
            Color panelColorAfter = panel.color;
            Sprite buttonSpriteAfter = buttonImage.sprite;
            Color buttonColorAfter = buttonImage.color;
            Color labelColorAfter = label.color;
            UiTheme.Restyle(canvasGo.transform);
            Assert.AreEqual(panelSpriteAfter, panel.sprite, "Restyle is idempotent (panel sprite).");
            Assert.AreEqual(panelColorAfter, panel.color, "Restyle is idempotent (panel colour).");
            Assert.AreEqual(buttonSpriteAfter, buttonImage.sprite, "Restyle is idempotent (button sprite).");
            Assert.AreEqual(buttonColorAfter, buttonImage.color, "Restyle is idempotent (button colour).");
            Assert.AreEqual(labelColorAfter, label.color, "Restyle is idempotent (label colour).");

            Object.Destroy(canvasGo);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Applier_AutoStylesNewCanvas()
        {
            var canvasGo = new GameObject("AutoThemeCanvas", typeof(RectTransform));
            canvasGo.AddComponent<Canvas>();
            var panelGo = new GameObject("Panel", typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            Image panel = panelGo.AddComponent<Image>();
            panel.color = new Color(0f, 0f, 0f, 0.55f);

            Sprite wood = UiTheme.Sprite("panel_wood");
            float deadline = Time.realtimeSinceStartup + 2f;
            while (panel.sprite != wood && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.AreEqual(wood, panel.sprite, "UiThemeApplier themes newly created canvases automatically.");
            Object.Destroy(canvasGo);
            yield return null;
        }
    }
}
