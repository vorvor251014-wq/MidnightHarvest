using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// DisplayText / DisplayTextLabel runtime font helper: glyph rendering from the Midnight Harvest
    /// display font, syncing with the original legacy Text (text + colour), fitting inside the
    /// label's existing frame without resizing it, vertical centring, fallback to the original Text
    /// when the atlas is missing or a character is unsupported, enable/disable restore, and glyphs
    /// never blocking raycasts.
    /// </summary>
    public class DisplayTextTests
    {
        private readonly List<GameObject> _roots = new List<GameObject>();
        private Font _font;

        [SetUp]
        public void SetUp()
        {
            DisplayText.GlyphProvider = null;
            DisplayText.ResetGlyphCache();
            _roots.Clear();
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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

        private DisplayTextLabel CreateLabel(string text, float width, float height, int fontSize = 28, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var canvasGo = new GameObject("DisplayTextTestCanvas", typeof(RectTransform));
            canvasGo.AddComponent<Canvas>();
            _roots.Add(canvasGo);

            var labelGo = new GameObject("OriginalLabel", typeof(RectTransform));
            labelGo.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)labelGo.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(width, height);
            rt.anchoredPosition = Vector2.zero;

            Text label = labelGo.AddComponent<Text>();
            label.font = _font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = Color.white;
            label.alignment = anchor;
            label.raycastTarget = true;

            return labelGo.AddComponent<DisplayTextLabel>();
        }

        private static List<Image> VisibleGlyphs(DisplayTextLabel adapter)
        {
            var list = new List<Image>();
            if (adapter == null || adapter.Display == null) return list;
            foreach (Image img in adapter.Display.GetComponentsInChildren<Image>(true))
            {
                if (img.enabled) list.Add(img);
            }
            return list;
        }

        /// <summary>Glyph cell horizontal span and capital-letter vertical span in DisplayText local space (centre = 0).</summary>
        private static void MeasureGlyphBox(DisplayTextLabel adapter, out float cellMinX, out float cellMaxX, out float capMinY, out float capMaxY)
        {
            float scale = adapter.Display.LayoutScale;
            float minX = float.MaxValue, maxX = float.MinValue, minY = float.MaxValue, maxY = float.MinValue;
            bool any = false;
            foreach (Image img in VisibleGlyphs(adapter))
            {
                any = true;
                RectTransform grt = img.rectTransform;
                float x = grt.anchoredPosition.x;
                float y = grt.anchoredPosition.y;
                float w = grt.sizeDelta.x;
                minX = Mathf.Min(minX, x);
                maxX = Mathf.Max(maxX, x + w);
                minY = Mathf.Min(minY, y + DisplayText.BaselineY * scale);
                maxY = Mathf.Max(maxY, y + (DisplayText.BaselineY + DisplayText.NativeCap) * scale);
            }
            if (!any) { minX = 0f; maxX = 0f; minY = 0f; maxY = 0f; }
            cellMinX = minX; cellMaxX = maxX; capMinY = minY; capMaxY = maxY;
        }

        [UnityTest]
        public IEnumerator Adapter_RendersGlyphs_KeepsOriginalLabel_AndSyncsTextAndColor()
        {
            DisplayTextLabel adapter = CreateLabel("Gold 12", 400f, 60f, 28, TextAnchor.MiddleCenter);
            yield return null;

            Text label = adapter.Label;
            RectTransform rt = (RectTransform)label.transform;

            Assert.AreEqual("OriginalLabel", label.gameObject.name, "Original object name is kept.");
            Assert.AreEqual("OriginalLabel", adapter.OriginalName);
            Assert.AreEqual("Gold 12", adapter.OriginalText, "Original message is remembered.");
            Assert.AreEqual("Gold 12", adapter.Text);
            Assert.AreEqual("Gold 12", label.text, "Original Text still holds the message.");

            Assert.IsFalse(adapter.IsFallback, "Atlas present and all characters supported.");
            Assert.IsTrue(adapter.UsingGlyphs);
            Assert.AreEqual(6, adapter.Display.VisibleGlyphCount, "G,o,l,d,1,2 drawn; the space is skipped.");
            Assert.IsFalse(label.enabled, "Legacy Text is hidden while glyphs are shown.");

            Assert.AreEqual(new Vector2(400f, 60f), rt.sizeDelta, "The label rect is never resized.");
            Assert.AreEqual(400f, rt.rect.width, 0.01f);
            Assert.AreEqual(60f, rt.rect.height, 0.01f);

            List<Image> glyphs = VisibleGlyphs(adapter);
            Assert.AreEqual(6, glyphs.Count);
            foreach (Image g in glyphs)
            {
                Assert.IsNotNull(g.sprite, "Every glyph has a display-font sprite.");
                Assert.IsFalse(g.raycastTarget, "Glyph images never block raycasts.");
            }
            Assert.IsTrue(label.raycastTarget, "The original label's raycast setting is untouched.");

            // Vertically centred capitals inside the frame (frame centre = 0).
            float cellMinX, cellMaxX, capMinY, capMaxY;
            MeasureGlyphBox(adapter, out cellMinX, out cellMaxX, out capMinY, out capMaxY);
            Assert.AreEqual(0f, (capMinY + capMaxY) * 0.5f, 0.05f, "Capitals are centred vertically.");
            Assert.GreaterOrEqual(cellMinX, -200.01f);
            Assert.LessOrEqual(cellMaxX, 200.01f);

            Sprite firstSprite = glyphs[0].sprite;

            // External change to Text.text is picked up automatically.
            label.text = "Midnight 99";
            yield return null;
            Assert.AreEqual(10, adapter.Display.VisibleGlyphCount, "M,i,d,n,i,g,h,t,9,9 = 10 glyphs.");
            Assert.AreEqual("Midnight 99", adapter.Text);
            Assert.AreEqual("Midnight 99", label.text);
            Assert.IsFalse(adapter.IsFallback);
            Assert.AreNotEqual(firstSprite, VisibleGlyphs(adapter)[0].sprite, "Glyphs are rebuilt for the new text.");

            // External change to Text.color syncs to the tintable mono glyphs.
            Color warm = new Color(0.95f, 0.77f, 0.40f, 0.9f);
            label.color = warm;
            yield return null;
            foreach (Image g in VisibleGlyphs(adapter))
            {
                Assert.AreEqual(warm, g.color, "Mono atlas glyphs take the label colour.");
            }
            Assert.AreEqual(warm, label.color, "Adapter never overwrites the Text colour.");

            // Programmatic API keeps the original Text in sync too.
            adapter.SetText("A");
            Assert.AreEqual("A", label.text);
            Assert.AreEqual(1, adapter.Display.VisibleGlyphCount);
            adapter.SetColor(Color.white);
            Assert.AreEqual(Color.white, label.color);
        }

        [UnityTest]
        public IEnumerator NarrowFrame_ShrinksToFit_WithoutResizingRect_AndAligns()
        {
            DisplayTextLabel adapter = CreateLabel("MIDNIGHT HARVEST", 120f, 48f, 36, TextAnchor.MiddleLeft);
            yield return null;

            RectTransform rt = (RectTransform)adapter.Label.transform;
            Assert.AreEqual(new Vector2(120f, 48f), rt.sizeDelta, "Original rect size is not changed.");
            Assert.AreEqual(120f, rt.rect.width, 0.01f);
            Assert.AreEqual(48f, rt.rect.height, 0.01f);

            DisplayText display = adapter.Display;
            Assert.AreEqual(120f, ((RectTransform)display.transform).rect.width, 0.01f, "Glyph container fills the label rect.");
            Assert.Less(display.LayoutScale, 36f / DisplayText.NativeCap, "Text shrinks to fit the narrow frame.");
            Assert.LessOrEqual(display.LayoutWidth, 120.01f, "Layout never exceeds the frame width.");
            Assert.LessOrEqual(display.LayoutHeight, 48.01f, "Layout never exceeds the frame height.");

            float cellMinX, cellMaxX, capMinY, capMaxY;
            MeasureGlyphBox(adapter, out cellMinX, out cellMaxX, out capMinY, out capMaxY);
            Assert.GreaterOrEqual(cellMinX, -60.01f);
            Assert.LessOrEqual(cellMaxX, 60.01f);
            Assert.AreEqual(-60f, cellMinX, 0.05f, "Left alignment starts at the left edge.");
            Assert.AreEqual(0f, (capMinY + capMaxY) * 0.5f, 0.05f, "Still vertically centred.");

            // Centred alignment centres the fitted text in the frame.
            adapter.Label.alignment = TextAnchor.MiddleCenter;
            yield return null;
            MeasureGlyphBox(adapter, out cellMinX, out cellMaxX, out capMinY, out capMaxY);
            Assert.AreEqual(0f, (cellMinX + cellMaxX) * 0.5f, 0.05f, "Centred horizontally.");
            Assert.GreaterOrEqual(cellMinX, -60.01f);
            Assert.LessOrEqual(cellMaxX, 60.01f);

            // Right alignment ends at the right edge.
            adapter.Label.alignment = TextAnchor.MiddleRight;
            yield return null;
            MeasureGlyphBox(adapter, out cellMinX, out cellMaxX, out capMinY, out capMaxY);
            Assert.AreEqual(60f, cellMaxX, 0.05f, "Right alignment ends at the right edge.");
            Assert.GreaterOrEqual(cellMinX, -60.01f);

            Assert.AreEqual(new Vector2(120f, 48f), rt.sizeDelta, "Rect still untouched after realignments.");
        }

        [UnityTest]
        public IEnumerator ShortFrame_ShrinksByHeight_AndKeepsCapitalsInside()
        {
            DisplayTextLabel adapter = CreateLabel("HI", 300f, 20f, 40, TextAnchor.MiddleCenter);
            yield return null;

            RectTransform rt = (RectTransform)adapter.Label.transform;
            Assert.AreEqual(new Vector2(300f, 20f), rt.sizeDelta, "Original rect size is not changed.");
            DisplayText display = adapter.Display;
            Assert.LessOrEqual(display.LayoutScale, 20f / 88f + 0.0001f, "Height limits the scale.");
            Assert.LessOrEqual(display.LayoutHeight, 20.01f);

            float cellMinX, cellMaxX, capMinY, capMaxY;
            MeasureGlyphBox(adapter, out cellMinX, out cellMaxX, out capMinY, out capMaxY);
            Assert.GreaterOrEqual(capMinY, -10.01f);
            Assert.LessOrEqual(capMaxY, 10.01f);
            Assert.AreEqual(0f, (capMinY + capMaxY) * 0.5f, 0.05f, "Capitals are centred vertically.");
        }

        [UnityTest]
        public IEnumerator MissingAtlas_FallsBack_ToOriginalText_AndRecovers()
        {
            DisplayTextLabel adapter = CreateLabel("Hello", 200f, 40f, 24, TextAnchor.MiddleCenter);
            yield return null;
            Assert.IsFalse(adapter.IsFallback);
            Assert.IsFalse(adapter.Label.enabled);

            DisplayText.GlyphProvider = mono => new Dictionary<char, Sprite>();
            adapter.Refresh();
            yield return null;

            Assert.IsTrue(adapter.IsFallback, "No atlas -> fallback to legacy Text.");
            Assert.IsTrue(adapter.Label.enabled, "Original Text is shown again.");
            Assert.AreEqual("Hello", adapter.Label.text);
            Assert.AreEqual(0, adapter.Display.VisibleGlyphCount);
            foreach (Image img in adapter.Display.GetComponentsInChildren<Image>(true))
            {
                Assert.IsFalse(img.enabled, "No glyph is visible during fallback.");
            }

            DisplayText.GlyphProvider = null;
            adapter.Refresh();
            yield return null;

            Assert.IsFalse(adapter.IsFallback, "Atlas back -> glyphs again.");
            Assert.IsFalse(adapter.Label.enabled);
            Assert.AreEqual(5, adapter.Display.VisibleGlyphCount);
        }

        [UnityTest]
        public IEnumerator UnsupportedGlyph_FallsBack_AndRecoversWhenTextChanges()
        {
            DisplayTextLabel adapter = CreateLabel("Zebra", 240f, 50f, 26, TextAnchor.MiddleCenter);
            yield return null;
            Assert.IsFalse(adapter.IsFallback);
            Assert.AreEqual(5, adapter.Display.VisibleGlyphCount);

            Dictionary<char, Sprite> partial = new Dictionary<char, Sprite>(DisplayText.GetGlyphMap(true));
            Assert.IsTrue(partial.ContainsKey('Z'), "Atlas has Z before we remove it.");
            partial.Remove('Z');
            DisplayText.GlyphProvider = mono => partial;
            adapter.Refresh();
            yield return null;

            Assert.IsTrue(adapter.IsFallback, "Missing glyph -> fallback to legacy Text.");
            Assert.IsTrue(adapter.Label.enabled);
            Assert.AreEqual("Zebra", adapter.Label.text);
            Assert.AreEqual(0, adapter.Display.VisibleGlyphCount);

            adapter.Label.text = "Bear";
            yield return null;
            Assert.IsFalse(adapter.IsFallback, "Changing the text re-checks glyph support.");
            Assert.IsFalse(adapter.Label.enabled);
            Assert.AreEqual(4, adapter.Display.VisibleGlyphCount);

            adapter.Label.text = "ข้าว"; // Thai text: not in the atlas
            yield return null;
            Assert.IsTrue(adapter.IsFallback, "Characters outside the atlas fall back.");
            Assert.IsTrue(adapter.Label.enabled);
            Assert.AreEqual("ข้าว", adapter.Label.text);
            Assert.AreEqual(0, adapter.Display.VisibleGlyphCount);
        }

        [UnityTest]
        public IEnumerator DisableEnable_RestoresOriginalLabel_AndGlyphs()
        {
            DisplayTextLabel adapter = CreateLabel("Gold 12", 300f, 50f, 28, TextAnchor.MiddleCenter);
            yield return null;
            GameObject root = adapter.gameObject;
            Text label = adapter.Label;
            Assert.IsTrue(adapter.UsingGlyphs);
            Assert.IsFalse(label.enabled);
            Assert.AreEqual(6, adapter.Display.VisibleGlyphCount);

            adapter.enabled = false;
            yield return null;
            Assert.IsTrue(label.enabled, "Disabling the adapter shows the original Text.");
            Assert.AreEqual("Gold 12", label.text);
            Assert.AreEqual(0, adapter.Display.VisibleGlyphCount);
            foreach (Image img in adapter.Display.GetComponentsInChildren<Image>(true))
            {
                Assert.IsFalse(img.enabled, "Glyphs are hidden while the adapter is disabled.");
            }

            adapter.enabled = true;
            yield return null;
            Assert.IsTrue(adapter.UsingGlyphs);
            Assert.IsFalse(label.enabled, "Enabling the adapter hides the Text again.");
            Assert.AreEqual(6, adapter.Display.VisibleGlyphCount);

            root.SetActive(false);
            yield return null;
            Assert.IsTrue(label.enabled, "Deactivating the label restores its Text.");
            Assert.AreEqual("Gold 12", label.text);

            root.SetActive(true);
            yield return null;
            Assert.IsFalse(label.enabled, "Reactivating shows glyphs again.");
            Assert.AreEqual(6, adapter.Display.VisibleGlyphCount);
            Assert.AreEqual("Gold 12", adapter.Text);
            Assert.AreEqual("OriginalLabel", root.name, "Object name never changes.");
        }

        [UnityTest]
        public IEnumerator StandaloneDisplayText_FitsInsideRect_WithoutResizingIt()
        {
            var canvasGo = new GameObject("DisplayTextStandaloneCanvas", typeof(RectTransform));
            canvasGo.AddComponent<Canvas>();
            _roots.Add(canvasGo);

            var go = new GameObject("Standalone", typeof(RectTransform));
            go.transform.SetParent(canvasGo.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(90f, 40f);

            DisplayText display = go.AddComponent<DisplayText>();
            display.SetText("MIDNIGHT HARVEST");
            display.FontSize = 40f;
            yield return null;

            Assert.AreEqual(new Vector2(90f, 40f), rt.sizeDelta, "DisplayText never resizes its own RectTransform.");
            Assert.AreEqual(90f, rt.rect.width, 0.01f);
            Assert.Greater(display.VisibleGlyphCount, 0);
            Assert.LessOrEqual(display.LayoutWidth, 90.01f, "Text fits the rect width.");
            Assert.LessOrEqual(display.LayoutHeight, 40.01f, "Text fits the rect height.");

            var rects = go.GetComponentsInChildren<Image>(true);
            Assert.AreEqual(display.VisibleGlyphCount, rects.Length);
            foreach (Image img in rects)
            {
                Assert.IsFalse(img.raycastTarget, "Standalone glyphs never block raycasts.");
            }
        }
    }
}
