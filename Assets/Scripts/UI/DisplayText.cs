using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Renders a single line of text with the Midnight Harvest bitmap display font
    /// (Resources/UI/font_display_atlas.png or font_display_mono.png — sliced sprites named by
    /// character, 64x80 cells, cap height 56 px, baseline 8 px, advances match font_display_map.json).
    ///
    /// Put it on a GameObject with a RectTransform (child of a Canvas) instead of a legacy Text:
    /// it creates one child Image per glyph and re-lays them out whenever the text / size / rect
    /// changes. The text is aligned inside (and, if needed, shrunk to fit) the RectTransform
    /// frame; DisplayText never resizes its own RectTransform. Capitals are vertically centred
    /// in the frame (verticalCenter = true, default).
    ///
    /// Fallback: when the atlas is missing or a character has no glyph, the glyphs are hidden and
    /// the optional fallbackText (a legacy UnityEngine.UI.Text) is shown again — unless
    /// allowFallback is off, in which case unsupported characters are simply skipped.
    /// Glyph images never block raycasts (raycastTarget = false).
    ///
    /// New runtime helper (Dr.animal); does not modify any existing UI script.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class DisplayText : MonoBehaviour
    {
        public enum Align { Left, Center, Right }

        public const float NativeCap = 56f;
        public const float CellW = 64f;
        public const float CellH = 80f;
        public const float BaselineY = 8f;

        // Capitals centre: baseline is NativeCap/2 above the centre, so a cell sits 36 below / 44 above.
        private const float NativeCenterFromBaseline = BaselineY + NativeCap * 0.5f; // 36

        [SerializeField] private string text = "";
        [Tooltip("Cap height in UI pixels (native glyph cap height is 56 px). Shrinks to fit the RectTransform if needed.")]
        [SerializeField] private float fontSize = 28f;
        [Tooltip("Extra letter spacing in native glyph pixels (at fontSize 56).")]
        [SerializeField] private float tracking = 1f;
        [SerializeField] private Align alignment = Align.Left;
        [Tooltip("Use the white mono atlas so 'color' tints the glyphs. Off = full-colour gold glyphs.")]
        [SerializeField] private bool useMonoAtlas = false;
        [SerializeField] private Color color = Color.white;
        [Tooltip("Extra vertical offset in UI pixels: from the vertical centre when verticalCenter is on, from the bottom edge (scaled) when off.")]
        [SerializeField] private float baselineOffset = 0f;
        [Tooltip("Centre the capitals vertically inside the RectTransform (default). Off = baseline sits on the bottom edge (legacy behaviour).")]
        [SerializeField] private bool verticalCenter = true;
        [Tooltip("Optional legacy Text shown instead when the atlas is missing or a character is unsupported. Hidden while glyphs are shown.")]
        [SerializeField] private Text fallbackText;
        [Tooltip("When on, a missing atlas / unsupported character shows fallbackText (or hides the line if none). Off = unsupported characters are skipped.")]
        [SerializeField] private bool allowFallback = true;

        private static readonly Dictionary<char, Sprite> EmptyMap = new Dictionary<char, Sprite>();
        private static Dictionary<char, Sprite> _fullMap;
        private static Dictionary<char, Sprite> _monoMap;

        /// <summary>
        /// Test / tool hook: (mono) => character -> glyph sprite. Null (default) loads
        /// Resources/UI/font_display_atlas (mono = false) or font_display_mono (mono = true).
        /// Set back to null (and optionally call ResetGlyphCache) when done.
        /// </summary>
        public static Func<bool, Dictionary<char, Sprite>> GlyphProvider;

        private readonly List<Image> _glyphs = new List<Image>();
        private string _builtText;
        private float _builtSize = -1f, _builtTracking = float.NaN, _builtBaseline = float.NaN;
        private float _builtRectW = float.NaN, _builtRectH = float.NaN;
        private Align _builtAlign;
        private bool _builtMono, _builtVCenter, _builtAllowFallback;
        private Color _builtColor;
        private Text _builtFallback;
        private RectTransform _rt;
        private int _visibleGlyphs;

        public string Text
        {
            get => text;
            set => SetText(value);
        }

        public float FontSize
        {
            get => fontSize;
            set { fontSize = Mathf.Max(0.01f, value); Rebuild(); }
        }

        public Color Color
        {
            get => color;
            set => SetColor(value);
        }

        public float Tracking
        {
            get => tracking;
            set { tracking = value; Rebuild(); }
        }

        public Align Alignment
        {
            get => alignment;
            set { alignment = value; Rebuild(); }
        }

        public bool UseMonoAtlas
        {
            get => useMonoAtlas;
            set { useMonoAtlas = value; Rebuild(); }
        }

        public bool VerticalCenter
        {
            get => verticalCenter;
            set { verticalCenter = value; Rebuild(); }
        }

        public Text FallbackText
        {
            get => fallbackText;
            set { fallbackText = value; Rebuild(); }
        }

        public bool AllowFallback
        {
            get => allowFallback;
            set { allowFallback = value; Rebuild(); }
        }

        /// <summary>True when the last layout fell back to fallbackText (missing atlas / unsupported character).</summary>
        public bool IsFallback { get; private set; }

        /// <summary>Number of glyph Images currently enabled.</summary>
        public int VisibleGlyphCount => _visibleGlyphs;

        /// <summary>Final glyph scale (cap px / 56) after shrinking to fit the RectTransform.</summary>
        public float LayoutScale { get; private set; }

        /// <summary>Widest glyph-cell edge measured from the alignment origin, in UI pixels (never exceeds the rect width).</summary>
        public float LayoutWidth { get; private set; }

        /// <summary>Glyph cell height (80 * scale) in UI pixels (never exceeds the rect height).</summary>
        public float LayoutHeight { get; private set; }

        /// <summary>All glyph Image children (enabled or pooled/hidden).</summary>
        public IReadOnlyList<Image> GlyphImages => _glyphs;

        public void SetText(string value)
        {
            text = value ?? "";
            Rebuild();
        }

        public void SetColor(Color c)
        {
            color = c;
            Rebuild();
        }

        public void Configure(string value, float capHeight, Color tint, bool mono, Align align)
        {
            Configure(value, capHeight, tint, mono, align, tracking, verticalCenter);
        }

        public void Configure(string value, float capHeight, Color tint, bool mono, Align align, float trackingPx, bool centerVertically)
        {
            text = value ?? "";
            fontSize = Mathf.Max(1f, capHeight);
            color = tint;
            useMonoAtlas = mono;
            alignment = align;
            tracking = trackingPx;
            verticalCenter = centerVertically;
            Rebuild();
        }

        /// <summary>Force a rebuild (useful after swapping GlyphProvider or changing the RectTransform in the same frame).</summary>
        public void Refresh()
        {
            Rebuild();
        }

        private void Awake()
        {
            _rt = (RectTransform)transform;
            Rebuild();
        }

        private void OnEnable()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            Rebuild();
        }

        private void OnDisable()
        {
            HideGlyphsFrom(0);
            LayoutScale = 0f;
            LayoutWidth = 0f;
            LayoutHeight = 0f;
            // Hand the line back to the legacy Text while we are off.
            if (fallbackText != null) fallbackText.enabled = true;
        }

        private void Update()
        {
            if (_builtText != text || !Mathf.Approximately(_builtSize, fontSize) || !Mathf.Approximately(_builtTracking, tracking)
                || _builtAlign != alignment || _builtMono != useMonoAtlas || _builtColor != color
                || !Mathf.Approximately(_builtBaseline, baselineOffset) || _builtVCenter != verticalCenter
                || _builtAllowFallback != allowFallback || _builtFallback != fallbackText || RectChanged())
            {
                Rebuild();
            }
        }

        private bool RectChanged()
        {
            Rect r = _rt.rect;
            return !Mathf.Approximately(_builtRectW, r.width) || !Mathf.Approximately(_builtRectH, r.height);
        }

        // ---- glyph lookup ----

        public static void ResetGlyphCache()
        {
            _fullMap = null;
            _monoMap = null;
        }

        /// <summary>Character -> glyph sprite map (never null). Uses GlyphProvider when set, otherwise Resources/UI.</summary>
        public static Dictionary<char, Sprite> GetGlyphMap(bool mono)
        {
            if (GlyphProvider != null)
            {
                Dictionary<char, Sprite> supplied = GlyphProvider(mono);
                return supplied ?? EmptyMap;
            }
            if (mono && _monoMap != null) return _monoMap;
            if (!mono && _fullMap != null) return _fullMap;

            var map = new Dictionary<char, Sprite>();
            Sprite[] sprites = Resources.LoadAll<Sprite>(mono ? "UI/font_display_mono" : "UI/font_display_atlas");
            if (sprites != null)
            {
                for (int i = 0; i < sprites.Length; i++)
                {
                    Sprite s = sprites[i];
                    if (s == null || string.IsNullOrEmpty(s.name)) continue;
                    map[s.name[0]] = s;
                }
            }
            if (mono) _monoMap = map; else _fullMap = map;
            return map;
        }

        /// <summary>Native advance (at cap height 56) — identical to font_display_map.json "advance".</summary>
        public static float AdvanceUnits(char c)
        {
            if (c == ' ') return 30f * CellW / NativeCap;
            bool lower = c >= 'a' && c <= 'z';
            if (lower) return 45f * CellW / NativeCap;
            switch (c)
            {
                case '.': case ',': case ':': case ';': return 24f * CellW / NativeCap;
                case '!': case '\'': return 26f * CellW / NativeCap;
                case '"': return 34f * CellW / NativeCap;
                case '(': case ')': return 32f * CellW / NativeCap;
                case '-': return 42f * CellW / NativeCap;
                case '/': case '*': case '@': return 46f * CellW / NativeCap;
                case 'I': case '1': return 34f * CellW / NativeCap;
                case 'M': case 'W': return 62f * CellW / NativeCap;
                default: return 56f * CellW / NativeCap;
            }
        }

        /// <summary>Total advance width in native units (cap height 56) including letter spacing.</summary>
        public static float MeasureUnits(string s, float trackingPx)
        {
            if (string.IsNullOrEmpty(s)) return 0f;
            float w = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                w += AdvanceUnits(s[i]);
                if (i < s.Length - 1) w += trackingPx;
            }
            return w;
        }

        // ---- layout ----

        private static bool HasGlyph(Dictionary<char, Sprite> map, char c, out Sprite sprite)
        {
            sprite = null;
            if (c == ' ') return false;
            return map != null && map.TryGetValue(c, out sprite) && sprite != null;
        }

        private void Rebuild()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            Rect rect = _rt.rect;

            _builtText = text; _builtSize = fontSize; _builtTracking = tracking; _builtAlign = alignment;
            _builtMono = useMonoAtlas; _builtColor = color; _builtBaseline = baselineOffset;
            _builtVCenter = verticalCenter; _builtAllowFallback = allowFallback; _builtFallback = fallbackText;
            _builtRectW = rect.width; _builtRectH = rect.height;

            string s = text ?? "";
            Dictionary<char, Sprite> map = GetGlyphMap(useMonoAtlas);

            bool unsupported = false;
            for (int i = 0; i < s.Length; i++)
            {
                Sprite probe;
                if (s[i] == ' ') continue;
                if (!HasGlyph(map, s[i], out probe)) { unsupported = true; break; }
            }

            bool useFallback = unsupported && allowFallback;
            IsFallback = useFallback;
            if (useFallback)
            {
                HideGlyphsFrom(0);
                LayoutScale = 0f;
                LayoutWidth = 0f;
                LayoutHeight = 0f;
                if (fallbackText != null) fallbackText.enabled = true;
                return;
            }
            if (fallbackText != null) fallbackText.enabled = false;

            // Pass 1: glyph positions in native units (cap height 56) -> visual cell span.
            float xUnits = 0f;
            float spanLeft = float.MaxValue, spanRight = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                Sprite probe;
                if (HasGlyph(map, c, out probe))
                {
                    if (xUnits < spanLeft) spanLeft = xUnits;
                    if (xUnits + CellW > spanRight) spanRight = xUnits + CellW;
                }
                xUnits += AdvanceUnits(c);
                if (i < s.Length - 1) xUnits += tracking;
            }
            bool hasGlyphs = spanRight > 0f && spanLeft < float.MaxValue;
            if (!hasGlyphs) { spanLeft = 0f; spanRight = 0f; }

            // Pass 2: scale — cap height first, then shrink to fit inside the RectTransform.
            float scale = Mathf.Max(0.01f, fontSize) / NativeCap;
            float availW = Mathf.Abs(rect.width), availH = Mathf.Abs(rect.height);
            if (hasGlyphs)
            {
                if (availW > 0.01f && spanRight * scale > availW) scale = availW / spanRight;
                if (availH > 0.01f)
                {
                    // Vertical centre: the cell reaches 44 above / 36 below the centre (cap top 28 + 16 cell
                    // margin), so symmetric half-height needs 44 units -> 2*44 = 88 native units.
                    float neededUnits = verticalCenter ? 2f * (CellH - NativeCenterFromBaseline) : CellH;
                    if (neededUnits * scale > availH) scale = Mathf.Min(scale, availH / neededUnits);
                }
            }
            scale = Mathf.Max(0.0001f, scale);

            float halfW = rect.width * 0.5f;
            float startX;
            if (!hasGlyphs) startX = 0f;
            else if (alignment == Align.Center) startX = -(spanLeft + spanRight) * 0.5f * scale;
            else if (alignment == Align.Right) startX = halfW - spanRight * scale;
            else startX = -halfW;

            float cellBottom;
            if (verticalCenter) cellBottom = -NativeCenterFromBaseline * scale + baselineOffset;
            else cellBottom = -rect.height * 0.5f + baselineOffset * scale;

            // Pass 3: place glyphs.
            float x = startX;
            int used = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                Sprite sprite;
                if (HasGlyph(map, c, out sprite))
                {
                    Image img = GetGlyph(used++);
                    img.sprite = sprite;
                    img.color = useMonoAtlas ? color : Color.white;
                    img.raycastTarget = false;
                    img.enabled = true;
                    RectTransform grt = img.rectTransform;
                    grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
                    grt.pivot = new Vector2(0f, 0f);
                    grt.anchoredPosition = new Vector2(x, cellBottom);
                    grt.sizeDelta = new Vector2(CellW * scale, CellH * scale);
                }
                x += AdvanceUnits(c) * scale;
                if (i < s.Length - 1) x += tracking * scale;
            }
            HideGlyphsFrom(used);
            _visibleGlyphs = used;
            LayoutScale = scale;
            LayoutWidth = spanRight * scale;
            LayoutHeight = CellH * scale;
        }

        private void HideGlyphsFrom(int first)
        {
            for (int i = first; i < _glyphs.Count; i++)
            {
                if (_glyphs[i] != null) _glyphs[i].enabled = false;
            }
            if (first <= 0) _visibleGlyphs = 0;
        }

        private Image GetGlyph(int index)
        {
            while (_glyphs.Count <= index)
            {
                var go = new GameObject("Glyph_" + _glyphs.Count, typeof(RectTransform));
                go.layer = gameObject.layer;
                go.transform.SetParent(transform, false);
                var img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.type = Image.Type.Simple;
                img.enabled = false;
                _glyphs.Add(img);
            }
            return _glyphs[index];
        }
    }
}
