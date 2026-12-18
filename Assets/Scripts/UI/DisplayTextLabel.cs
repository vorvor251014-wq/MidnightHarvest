using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Non-destructive adapter that lets an existing legacy UnityEngine.UI.Text label render with
    /// the Midnight Harvest bitmap display font (see DisplayText).
    ///
    /// Attach it next to the label's Text component (AddComponent&lt;DisplayTextLabel&gt;() or from the
    /// builder / inspector). It keeps the original GameObject name, the original Text component and
    /// its message: the Text stays the single source of truth (scripts keep reading / writing
    /// label.text and label.color). A child "DisplayGlyphs" object holds a DisplayText that mirrors
    /// the Text every frame:
    ///   - text / colour / fontSize / alignment changes on the Text are picked up automatically
    ///     (LateUpdate), or immediately through Text / SetText / SetColor / Refresh;
    ///   - glyphs are laid out inside the label's existing RectTransform and shrink to fit it —
    ///     neither the label rect nor the glyph container is ever resized;
    ///   - capitals are vertically centred inside the rect;
    ///   - when the atlas is missing or any character has no glyph, the original Text is simply
    ///     shown again (fallback), and hidden again once the text becomes renderable;
    ///   - generated glyph Images have raycastTarget = false and never block clicks; the original
    ///     Text keeps its own raycastTarget setting.
    ///   - disabling this component (or its GameObject) restores the original Text; enabling it
    ///     hides the Text again and rebuilds the glyphs.
    ///
    /// Limitations: single line, no rich-text parsing / word wrap / best-fit (Text with tags or
    /// unsupported characters falls back to the legacy Text); vertical alignment is always centred
    /// (Upper/Lower variants are ignored); horizontal alignment follows TextAnchor Left/Center/Right;
    /// colour tint only works with the mono atlas (full-colour atlas keeps its baked gold).
    ///
    /// New runtime helper (Dr.animal); does not modify any existing UI script.
    /// </summary>
    [RequireComponent(typeof(Text))]
    [DisallowMultipleComponent]
    [AddComponentMenu("ChromaDemo/UI/Display Text Label")]
    public sealed class DisplayTextLabel : MonoBehaviour
    {
        [Tooltip("Use the white mono atlas so the label's Text.color tints the glyphs. Off = full-colour gold atlas (colour ignored).")]
        [SerializeField] private bool useMonoAtlas = true;
        [Tooltip("Cap height in UI pixels. 0 = derive from Text.fontSize * capHeightRatio.")]
        [SerializeField] private float capHeightOverride = 0f;
        [Tooltip("Display-font cap height relative to the legacy Text.fontSize (em).")]
        [SerializeField] private float capHeightRatio = 0.72f;
        [Tooltip("Extra letter spacing in native glyph pixels (at cap height 56).")]
        [SerializeField] private float tracking = 1f;
        [Tooltip("Name of the child object that holds the generated glyph Images.")]
        [SerializeField] private string glyphRootName = "DisplayGlyphs";

        private Text _label;
        private DisplayText _display;
        private RectTransform _glyphRoot;
        private bool _initialized;

        private string _originalText;
        private string _originalName;
        private int _originalFontSize;
        private Color _originalColor;
        private TextAnchor _originalAlignment;

        private string _lastText;
        private Color _lastColor;
        private int _lastFontSize;
        private TextAnchor _lastAlignment;
        private float _lastCap = float.NaN, _lastTracking = float.NaN;
        private bool _lastMono;

        /// <summary>The original legacy Text component (kept, never removed).</summary>
        public Text Label => _label;

        /// <summary>The generated DisplayText that draws the glyphs (child "DisplayGlyphs").</summary>
        public DisplayText Display => _display;

        /// <summary>The GameObject name captured when the adapter first initialised.</summary>
        public string OriginalName => _originalName;

        /// <summary>The label's text captured when the adapter first initialised.</summary>
        public string OriginalText => _originalText;

        /// <summary>True when the glyphs cannot be drawn and the original Text is shown instead.</summary>
        public bool IsFallback => _display != null && _display.IsFallback;

        /// <summary>True while the adapter is enabled and the DisplayText is drawing glyphs (not in fallback).</summary>
        public bool UsingGlyphs => _display != null && _display.enabled && !_display.IsFallback;

        public bool UseMonoAtlas
        {
            get => useMonoAtlas;
            set { useMonoAtlas = value; Sync(true); }
        }

        public float CapHeightOverride
        {
            get => capHeightOverride;
            set { capHeightOverride = value; Sync(true); }
        }

        public float CapHeightRatio
        {
            get => capHeightRatio;
            set { capHeightRatio = value; Sync(true); }
        }

        public float Tracking
        {
            get => tracking;
            set { tracking = value; Sync(true); }
        }

        /// <summary>Reads / writes the original Text's string (the Text stays the source of truth).</summary>
        public string Text
        {
            get { return _label != null ? _label.text : ""; }
            set
            {
                EnsureInitialized();
                if (_label == null) return;
                _label.text = value ?? "";
                Sync(true);
            }
        }

        /// <summary>Reads / writes the original Text's colour (tint source for the mono atlas).</summary>
        public Color Color
        {
            get { return _label != null ? _label.color : Color.white; }
            set { SetColor(value); }
        }

        public void SetText(string value)
        {
            EnsureInitialized();
            if (_label == null) return;
            _label.text = value ?? "";
            Sync(true);
        }

        public void SetColor(Color color)
        {
            EnsureInitialized();
            if (_label == null) return;
            _label.color = color;
            Sync(true);
        }

        /// <summary>Force an immediate re-sync (e.g. after swapping DisplayText.GlyphProvider or resizing the rect).</summary>
        public void Refresh()
        {
            EnsureInitialized();
            Sync(true);
        }

        /// <summary>Maps a legacy TextAnchor to the horizontal DisplayText alignment (vertical is always centred).</summary>
        public static DisplayText.Align ToAlign(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperCenter:
                case TextAnchor.MiddleCenter:
                case TextAnchor.LowerCenter:
                    return DisplayText.Align.Center;
                case TextAnchor.UpperRight:
                case TextAnchor.MiddleRight:
                case TextAnchor.LowerRight:
                    return DisplayText.Align.Right;
                default:
                    return DisplayText.Align.Left;
            }
        }

        private void Awake()
        {
            Initialize();
        }

        private void OnEnable()
        {
            Initialize();
            if (_display != null) _display.enabled = true;
            Sync(true);
        }

        private void OnDisable()
        {
            // DisplayText.OnDisable hides the glyphs and re-enables its fallbackText (our label).
            if (_display != null) _display.enabled = false;
            else if (_label != null) _label.enabled = true;
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            Sync(false);
        }

        private void EnsureInitialized()
        {
            if (!_initialized) Initialize();
        }

        private void Initialize()
        {
            if (_initialized) return;
            _label = GetComponent<Text>();
            if (_label == null) return;

            _originalName = gameObject.name;
            _originalText = _label.text;
            _originalFontSize = _label.fontSize;
            _originalColor = _label.color;
            _originalAlignment = _label.alignment;

            string childName = string.IsNullOrEmpty(glyphRootName) ? "DisplayGlyphs" : glyphRootName;
            var go = new GameObject(childName, typeof(RectTransform));
            go.layer = gameObject.layer;
            _glyphRoot = (RectTransform)go.transform;
            _glyphRoot.SetParent(transform, false);
            _glyphRoot.anchorMin = Vector2.zero;
            _glyphRoot.anchorMax = Vector2.one;
            _glyphRoot.offsetMin = Vector2.zero;
            _glyphRoot.offsetMax = Vector2.zero;
            _glyphRoot.pivot = new Vector2(0.5f, 0.5f);

            _display = go.AddComponent<DisplayText>();
            _display.FallbackText = _label;
            _display.AllowFallback = true;
            _display.VerticalCenter = true;

            _initialized = true;
            Sync(true);
        }

        private float CurrentCapHeight()
        {
            if (capHeightOverride > 0.01f) return capHeightOverride;
            if (_label == null) return 1f;
            return Mathf.Max(1f, _label.fontSize * Mathf.Max(0.1f, capHeightRatio));
        }

        private void Sync(bool force)
        {
            if (!_initialized || _label == null || _display == null) return;
            if (!isActiveAndEnabled) return;

            float cap = CurrentCapHeight();
            bool changed = force
                || _lastText != _label.text
                || _lastColor != _label.color
                || _lastFontSize != _label.fontSize
                || _lastAlignment != _label.alignment
                || !Mathf.Approximately(_lastCap, cap)
                || !Mathf.Approximately(_lastTracking, tracking)
                || _lastMono != useMonoAtlas;
            if (!changed) return;

            _lastText = _label.text;
            _lastColor = _label.color;
            _lastFontSize = _label.fontSize;
            _lastAlignment = _label.alignment;
            _lastCap = cap;
            _lastTracking = tracking;
            _lastMono = useMonoAtlas;

            if (!_display.enabled) _display.enabled = true;
            _display.Configure(_label.text ?? "", cap, _label.color, useMonoAtlas, ToAlign(_label.alignment), tracking, true);
        }
    }
}
