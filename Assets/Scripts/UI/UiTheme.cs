using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Midnight Harvest UI theme (design tokens + sprite helpers + idempotent restyle pass).
    /// Legacy greybox UI is restyled with the themed sprites shipped in Resources/UI:
    /// panel_wood / panel_parchment / panel_slot for frames, button_normal / hover / pressed /
    /// disabled for buttons (dark ink labels on the gold plates), bar_bg / bar_fill for bars and
    /// slider tracks, icon_* for HUD glyphs. No legacy colours, labels, layout or behaviour are
    /// changed beyond the theme mapping; scenes without the sprites fall back to the colour tokens.
    /// </summary>
    public static class UiTheme
    {
        // Design tokens (also colour fallbacks when a sprite is missing)
        public static readonly Color PanelWood = new Color(0.115f, 0.078f, 0.05f, 0.86f);
        public static readonly Color PanelDeep = new Color(0.07f, 0.05f, 0.04f, 0.93f);
        public static readonly Color PanelRow = new Color(0.21f, 0.145f, 0.09f, 0.92f);
        public static readonly Color ButtonWood = new Color(0.44f, 0.31f, 0.15f, 0.97f);
        public static readonly Color ButtonSecondary = new Color(0.28f, 0.2f, 0.12f, 0.96f);
        public static readonly Color InputWood = new Color(0.09f, 0.065f, 0.045f, 0.96f);
        public static readonly Color SliderTrack = new Color(0.17f, 0.12f, 0.085f, 0.96f);
        public static readonly Color SliderFill = new Color(0.92f, 0.70f, 0.30f, 1f);
        public static readonly Color Gold = new Color(0.95f, 0.74f, 0.34f, 1f);
        public static readonly Color Cream = new Color(1f, 0.95f, 0.86f, 1f);
        public static readonly Color Ink = new Color(0.21f, 0.12f, 0.05f, 1f);
        public static readonly Color NightNavy = new Color(0.08f, 0.11f, 0.22f, 0.92f);

        // Neutral bar_fill sprite is light grey; these tints colour the HUD bars.
        // Owner HUD sketch: Stamina = gold/yellow, Mana = cyan, HP = red (wider bar).
        public static readonly Color ManaTint = new Color(0.22f, 0.78f, 0.96f, 1f);
        public static readonly Color StaminaTint = new Color(1.00f, 0.78f, 0.20f, 1f);
        public static readonly Color WeightTint = new Color(0.95f, 0.74f, 0.34f, 1f);
        public static readonly Color HpTint = new Color(0.93f, 0.15f, 0.12f, 1f);
        public static readonly Color SliderTint = new Color(1f, 0.82f, 0.45f, 1f);

        public static readonly Color ButtonHighlightTint = new Color(1f, 0.93f, 0.78f, 1f);
        public static readonly Color ButtonPressedTint = new Color(0.80f, 0.70f, 0.56f, 1f);
        public static readonly Color ButtonDisabledTint = new Color(0.62f, 0.62f, 0.62f, 0.85f);

        private static bool Near(Color c, float r, float g, float b, float tolerance = 0.035f)
        {
            return Mathf.Abs(c.r - r) < tolerance && Mathf.Abs(c.g - g) < tolerance && Mathf.Abs(c.b - b) < tolerance;
        }

        private static readonly Dictionary<string, Sprite> SpriteCache = new Dictionary<string, Sprite>();

        /// <summary>Loads a themed 9-slice / icon sprite from Resources/UI (cached; null if missing).</summary>
        public static Sprite Sprite(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            if (SpriteCache.TryGetValue(name, out Sprite cached))
            {
                return cached;
            }

            Sprite loaded = Resources.Load<Sprite>("UI/" + name);
            SpriteCache[name] = loaded;
            return loaded;
        }

        /// <summary>9-slices the sprite onto the image with the border scaled to about borderUnits canvas units.</summary>
        private static bool TrySetSprite(Image image, string spriteName, float borderUnits)
        {
            Sprite sp = Sprite(spriteName);
            if (sp == null)
            {
                return false;
            }

            if (image.sprite != sp)
            {
                image.sprite = sp;
            }

            image.type = Image.Type.Sliced;
            float border = Mathf.Max(Mathf.Max(sp.border.x, sp.border.y), Mathf.Max(sp.border.z, sp.border.w));
            float ppu = Mathf.Max(1f, sp.pixelsPerUnit);
            float scale = border > 0.5f ? (border * (100f / ppu)) / Mathf.Max(2f, borderUnits) : 1f;
            image.pixelsPerUnitMultiplier = Mathf.Max(0.5f, scale);
            return true;
        }

        /// <summary>Adds a top-left anchored 64x64 UI icon (icon_*) to a HUD panel. Keeps baked colours (white tint).</summary>
        public static Image AddIcon(Transform parent, string name, string iconSprite, float x, float y, float size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(size, size);
            Image image = go.AddComponent<Image>();
            image.sprite = Sprite(iconSprite);
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Adds a top-left anchored bar (bar_bg frame + bar_fill fill) to a HUD panel and returns the
        /// fill image; set its fillAmount (0..1) to drive it. Tint is applied to the neutral fill sprite.
        /// </summary>
        public static Image AddBar(Transform parent, string name, float x, float y, float width, float height, Color tint)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            Image bg = go.AddComponent<Image>();
            Sprite bgSprite = Sprite("bar_bg");
            bg.sprite = bgSprite;
            bg.type = Image.Type.Sliced;
            bg.pixelsPerUnitMultiplier = bgSprite != null ? Mathf.Max(1f, 8f / Mathf.Max(2f, Mathf.Min(height * 0.4f, 5f))) : 1f;
            bg.color = bgSprite != null ? Color.white : SliderTrack;
            bg.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(go.transform, false);
            RectTransform fillRect = (RectTransform)fillGo.transform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.pivot = new Vector2(0.5f, 0.5f);
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            Image fill = fillGo.AddComponent<Image>();
            Sprite fillSprite = Sprite("bar_fill");
            fill.sprite = fillSprite;
            if (fillSprite != null)
            {
                fill.type = Image.Type.Filled;
                fill.fillMethod = Image.FillMethod.Horizontal;
                fill.fillOrigin = (int)Image.OriginHorizontal.Left;
                fill.color = tint;
            }
            else
            {
                fill.color = tint;
            }

            fill.fillAmount = 1f;
            fill.raycastTarget = false;
            return fill;
        }

        /// <summary>
        /// Renders an existing label with the Midnight Harvest Display bitmap font. The original
        /// Text component, its object name and its string stay in place (the adapter mirrors
        /// them into glyph images and falls back to the Text when the atlas is unavailable).
        /// </summary>
        /// <param name="label">Label to restyle; its RectTransform is never resized.</param>
        /// <param name="capHeight">Display-font capital height in UI pixels (shrinks to fit the rect).</param>
        /// <param name="tracking">Extra letter spacing in native glyph pixels.</param>
        public static DisplayTextLabel ApplyDisplayFont(Text label, float capHeight, float tracking = 1.5f)
        {
            if (label == null)
            {
                return null;
            }

            DisplayTextLabel adapter = label.GetComponent<DisplayTextLabel>();
            if (adapter == null)
            {
                adapter = label.gameObject.AddComponent<DisplayTextLabel>();
            }

            adapter.UseMonoAtlas = true;
            adapter.Tracking = tracking;
            adapter.CapHeightOverride = capHeight;
            adapter.Refresh();
            return adapter;
        }

        /// <summary>Restyles every Image / Button / Text under the root. Safe to call repeatedly.</summary>
        public static void Restyle(Transform root)
        {
            if (root == null)
            {
                return;
            }

            var buttonGraphics = new HashSet<Graphic>();
            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button != null && button.targetGraphic != null)
                {
                    buttonGraphics.Add(button.targetGraphic);
                }
            }

            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image == null || buttonGraphics.Contains(image) || image.sprite != null)
                {
                    continue;
                }

                // Full-screen darkening shade over the lobby artwork is not a panel frame.
                if (image.gameObject.name == "BackdropShade")
                {
                    continue;
                }

                Color c = image.color;
                Color mapped = c;
                bool spriteApplied = false;
                if (Near(c, 0f, 0f, 0f) && c.a > 0.02f && c.a < 0.8f)
                {
                    // legacy black translucent HUD / store panel -> wood frame (or warm walnut fallback)
                    spriteApplied = TrySetSprite(image, "panel_wood", 12f);
                    mapped = spriteApplied
                        ? Color.white
                        : new Color(PanelWood.r, PanelWood.g, PanelWood.b, Mathf.Clamp(c.a + 0.18f, 0f, 0.9f));
                }
                else if (Near(c, 0.05f, 0.06f, 0.11f) || Near(c, 0.08f, 0.08f, 0.1f) || Near(c, 0.03f, 0.05f, 0.09f))
                {
                    // legacy deep navy menu panels -> wood frame (or deep walnut fallback)
                    spriteApplied = TrySetSprite(image, "panel_wood", 14f);
                    mapped = spriteApplied ? Color.white : new Color(PanelDeep.r, PanelDeep.g, PanelDeep.b, c.a);
                }
                else if (Near(c, 0.10f, 0.12f, 0.18f) || Near(c, 0.12f, 0.12f, 0.14f) || Near(c, 0.22f, 0.24f, 0.3f))
                {
                    // legacy row / input field -> dark slot frame
                    spriteApplied = TrySetSprite(image, "panel_slot", 9f);
                    mapped = spriteApplied ? Color.white : new Color(PanelRow.r, PanelRow.g, PanelRow.b, c.a);
                }
                else if (Near(c, 0.22f, 0.3f, 0.42f))
                {
                    spriteApplied = TrySetSprite(image, "button_normal", 10f);
                    mapped = spriteApplied ? Color.white : new Color(ButtonWood.r, ButtonWood.g, ButtonWood.b, c.a);
                }
                else if (Near(c, 0.22f, 0.22f, 0.26f) || Near(c, 0.42f, 0.24f, 0.11f) || Near(c, 0.09f, 0.09f, 0.2f))
                {
                    // slider track -> bar_bg frame
                    spriteApplied = TrySetSprite(image, "bar_bg", 8f);
                    mapped = spriteApplied ? Color.white : new Color(SliderTrack.r, SliderTrack.g, SliderTrack.b, c.a);
                }
                else if (Near(c, 0.3f, 0.55f, 0.85f))
                {
                    // slider fill -> neutral bar_fill tinted gold
                    spriteApplied = TrySetSprite(image, "bar_fill", 8f);
                    mapped = spriteApplied ? SliderTint : SliderFill;
                }

                if (mapped != c)
                {
                    image.color = mapped;
                }
            }

            foreach (Button button in root.GetComponentsInChildren<Button>(true))
            {
                if (button == null)
                {
                    continue;
                }

                Image target = button.targetGraphic as Image;
                if (target != null && TrySetSprite(target, "button_normal", 10f))
                {
                    target.color = Color.white;
                }

                SpriteState state = button.spriteState;
                Sprite hover = Sprite("button_hover");
                Sprite pressed = Sprite("button_pressed");
                Sprite disabled = Sprite("button_disabled");
                if (hover != null)
                {
                    state.highlightedSprite = hover;
                    state.selectedSprite = hover;
                }

                if (pressed != null)
                {
                    state.pressedSprite = pressed;
                }

                if (disabled != null)
                {
                    state.disabledSprite = disabled;
                }

                button.spriteState = state;

                ColorBlock cb = button.colors;
                bool hasButtonSprite = target != null && target.sprite == Sprite("button_normal");
                if (hasButtonSprite && hover != null && pressed != null && disabled != null)
                {
                    // SpriteState is ignored by Unity's default ColorTint transition.
                    button.transition = Selectable.Transition.SpriteSwap;
                }
                cb.normalColor = Color.white;
                cb.highlightedColor = hasButtonSprite ? Color.white : ButtonHighlightTint;
                cb.pressedColor = hasButtonSprite ? Color.white : ButtonPressedTint;
                cb.selectedColor = hasButtonSprite ? Color.white : ButtonHighlightTint;
                cb.disabledColor = ButtonDisabledTint;
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.05f;
                button.colors = cb;

                if (hasButtonSprite)
                {
                    // Gold button plates read best with dark ink labels.
                    foreach (Text label in button.GetComponentsInChildren<Text>(true))
                    {
                        if (label != null)
                        {
                            label.color = Ink;
                        }
                    }
                }
            }

            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                if (text == null)
                {
                    continue;
                }

                Color c = text.color;
                if (Near(c, 1f, 1f, 1f) && c.a > 0.9f)
                {
                    text.color = Cream;
                }
            }
        }
    }

    /// <summary>
    /// Runs after every scene load (and survives scene changes) and applies UiTheme.Restyle to all
    /// loaded UI canvases. One tiny throttled pass: ids already styled are skipped, and the restyle
    /// is idempotent, so newly created UI (lobby, shop, HUDs) gets themed automatically.
    /// </summary>
    public sealed class UiThemeApplier : MonoBehaviour
    {
        private static UiThemeApplier _instance;
        private readonly HashSet<int> _styled = new HashSet<int>();
        private float _timer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("UiThemeApplier");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<UiThemeApplier>();
        }

        private void Update()
        {
            _timer += Time.unscaledDeltaTime;
            if (_timer < 0.1f)
            {
                return;
            }

            _timer = 0f;
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            for (int i = 0; i < canvases.Length; i++)
            {
                Canvas canvas = canvases[i];
                if (canvas == null)
                {
                    continue;
                }

                int id = canvas.GetInstanceID();
                if (_styled.Contains(id))
                {
                    continue;
                }

                // Wait until the canvas has children (UI built in Awake/Start); then style once.
                Transform root = canvas.transform;
                if (root.childCount == 0)
                {
                    continue;
                }

                UiTheme.Restyle(root);
                _styled.Add(id);
            }
        }
    }
}
