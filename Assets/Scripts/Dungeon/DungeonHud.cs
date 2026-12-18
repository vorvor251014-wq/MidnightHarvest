using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Minimal dungeon HUD built in code with legacy uGUI (Plan 6): current floor and dungeon
    /// status in a panel under the economy HUD, plus a bottom-centre interact prompt that hides
    /// when empty. Hidden until bound to a spawned DungeonManager.
    /// </summary>
    public sealed class DungeonHud : MonoBehaviour
    {
        public const string CanvasName = "DungeonCanvas";
        public const string PanelName = "DungeonPanel";
        public const string FloorTextName = "FloorText";
        public const string StatusTextName = "StatusText";
        public const string PromptPanelName = "DungeonPromptPanel";
        public const string PromptTextName = "PromptText";

        private Font _font;
        private Canvas _canvas;
        private Text _floorText;
        private Text _statusText;
        private GameObject _promptPanel;
        private Text _promptText;
        private DungeonManager _manager;

        public DungeonManager BoundManager => _manager;

        public string PromptText => _promptText != null ? _promptText.text : string.Empty;

        public bool IsPromptVisible => _promptPanel != null && _promptPanel.activeSelf;

        public static string FormatFloor(DungeonPlayerStatus status, int floor)
        {
            return DungeonRules.FormatFloorLine(status, floor);
        }

        public static string FormatStatus(DungeonPlayerStatus status)
        {
            return DungeonRules.FormatStatusLine(status);
        }

        private void Awake()
        {
            BuildUi();
            SetPrompt(string.Empty);
            SetVisible(false);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(DungeonManager manager)
        {
            _manager = manager;
            if (_manager == null)
            {
                Unbind();
                return;
            }

            SetVisible(true);
            Refresh();
        }

        public void Unbind()
        {
            _manager = null;
            SetPrompt(string.Empty);
            if (_floorText != null) _floorText.text = string.Empty;
            if (_statusText != null) _statusText.text = string.Empty;
            SetVisible(false);
        }

        public void SetPrompt(string text)
        {
            if (_promptText == null)
            {
                return;
            }

            _promptText.text = text ?? string.Empty;
            if (_promptPanel != null)
            {
                _promptPanel.SetActive(!string.IsNullOrEmpty(_promptText.text));
            }
        }

        private void Update()
        {
            if (_manager == null)
            {
                return;
            }

            if (!_manager.IsSpawned)
            {
                Unbind();
                return;
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_manager == null || _floorText == null)
            {
                return;
            }

            DungeonPlayerStatus status = _manager.LocalPlayerStatus;
            _floorText.text = FormatFloor(status, _manager.LocalFloor);
            _statusText.text = FormatStatus(status);
        }

        private void SetVisible(bool visible)
        {
            if (_canvas != null)
            {
                _canvas.enabled = visible;
            }
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = PlayerHud.ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var panelGo = new GameObject(PanelName, typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            // Right column: below DayNight (16..96), Economy (100..200) and Farm stocks (208..308).
            SetTopRight((RectTransform)panelGo.transform, 16f, 314f, 220f, 88f);
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.55f);

            UiTheme.AddIcon(panelGo.transform, "FloorIcon", "icon_floor", 10f, 9f, 22f);
            UiTheme.AddIcon(panelGo.transform, "StatusIcon", "icon_hp", 10f, 37f, 22f);

            _floorText = CreateText(FloorTextName, panelGo.transform, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_floorText.transform, 38f, 8f, 174f, 24f);
            _floorText.alignment = TextAnchor.MiddleLeft;

            _statusText = CreateText(StatusTextName, panelGo.transform, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_statusText.transform, 38f, 36f, 174f, 24f);
            _statusText.alignment = TextAnchor.MiddleLeft;

            _promptPanel = new GameObject(PromptPanelName, typeof(RectTransform));
            _promptPanel.transform.SetParent(canvasGo.transform, false);
            SetBottomCenter((RectTransform)_promptPanel.transform, 256f, 560f, 36f);
            Image promptImage = _promptPanel.AddComponent<Image>();
            promptImage.color = new Color(0f, 0f, 0f, 0.55f);

            _promptText = CreateText(PromptTextName, _promptPanel.transform, 20, FontStyle.Normal);
            RectTransform promptRect = (RectTransform)_promptText.transform;
            promptRect.anchorMin = Vector2.zero;
            promptRect.anchorMax = Vector2.one;
            promptRect.pivot = new Vector2(0.5f, 0.5f);
            promptRect.offsetMin = new Vector2(8f, 4f);
            promptRect.offsetMax = new Vector2(-8f, -4f);
            _promptText.alignment = TextAnchor.MiddleCenter;

            UiTheme.Restyle(canvasGo.transform);
            // Owner HUD feedback: the Floor/status panel is no longer shown on the HUD (tap/status
            // prompts stay; the floor line is still updated for tests/other readers).
            CanvasGroup hiddenPanel = panelGo.AddComponent<CanvasGroup>();
            hiddenPanel.alpha = 0f;
            hiddenPanel.interactable = false;
            hiddenPanel.blocksRaycasts = false;
        }

        private Text CreateText(string name, Transform parent, int fontSize, FontStyle style)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            Text text = go.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.text = string.Empty;
            text.color = Color.white;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        private static void SetTopRight(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(1f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void SetBottomCenter(RectTransform rect, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0f);
            rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, y);
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
