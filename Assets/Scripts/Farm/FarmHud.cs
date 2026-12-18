using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Minimal farm HUD built in code with legacy uGUI: team stocks (Seeds / Fertilizer / Rice)
    /// in a panel under the day/night HUD and a bottom-centre interact prompt. Hidden until bound
    /// to a spawned FarmManager.
    /// </summary>
    public sealed class FarmHud : MonoBehaviour
    {
        public const string CanvasName = "FarmCanvas";
        public const string StockPanelName = "FarmStockPanel";
        public const string SeedsTextName = "SeedsText";
        public const string FertilizerTextName = "FertilizerText";
        public const string RiceTextName = "RiceText";
        public const string PromptPanelName = "FarmPromptPanel";
        public const string PromptTextName = "PromptText";

        private Font _font;
        private Canvas _canvas;
        private Text _seedsText;
        private Text _fertilizerText;
        private Text _riceText;
        private Text _promptText;
        private GameObject _promptPanel;
        private FarmManager _farm;

        public FarmManager BoundFarm => _farm;

        public string PromptText => _promptText != null ? _promptText.text : string.Empty;

        public static string FormatSeeds(int count)
        {
            return $"Seeds: {count}";
        }

        public static string FormatFertilizer(int count)
        {
            return $"Fertilizer: {count}";
        }

        public static string FormatRice(int count)
        {
            return $"Rice: {count}";
        }

        private void Awake()
        {
            BuildUi();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(FarmManager farm)
        {
            _farm = farm;
            if (_farm == null)
            {
                Unbind();
                return;
            }

            SetVisible(true);
            Refresh();
        }

        public void Unbind()
        {
            _farm = null;
            SetPrompt(string.Empty);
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
                bool show = !string.IsNullOrEmpty(_promptText.text);
                if (_promptPanel.activeSelf != show)
                {
                    _promptPanel.SetActive(show);
                }
            }
        }

        private void Update()
        {
            if (_farm == null)
            {
                return;
            }

            if (!_farm.IsSpawned)
            {
                Unbind();
                return;
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_farm == null || _seedsText == null)
            {
                return;
            }

            _seedsText.text = FormatSeeds(_farm.SeedStock);
            _fertilizerText.text = FormatFertilizer(_farm.FertilizerStock);
            _riceText.text = FormatRice(_farm.RiceStock);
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

            var stockGo = new GameObject(StockPanelName, typeof(RectTransform));
            stockGo.transform.SetParent(canvasGo.transform, false);
            // Right column: below DayNight (16..96) and Economy (100..200).
            SetTopRight((RectTransform)stockGo.transform, 16f, 208f, 200f, 100f);
            Image stockImage = stockGo.AddComponent<Image>();
            stockImage.color = new Color(0f, 0f, 0f, 0.55f);

            UiTheme.AddIcon(stockGo.transform, "SeedsIcon", "icon_seeds", 10f, 9f, 22f);
            UiTheme.AddIcon(stockGo.transform, "FertilizerIcon", "icon_bag", 10f, 37f, 22f);
            UiTheme.AddIcon(stockGo.transform, "RiceIcon", "icon_rice", 10f, 65f, 22f);

            _seedsText = CreateText(SeedsTextName, stockGo.transform, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_seedsText.transform, 38f, 8f, 152f, 24f);
            _seedsText.alignment = TextAnchor.MiddleLeft;

            _fertilizerText = CreateText(FertilizerTextName, stockGo.transform, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_fertilizerText.transform, 38f, 36f, 152f, 24f);
            _fertilizerText.alignment = TextAnchor.MiddleLeft;

            _riceText = CreateText(RiceTextName, stockGo.transform, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_riceText.transform, 38f, 64f, 152f, 24f);
            _riceText.alignment = TextAnchor.MiddleLeft;

            var promptGo = new GameObject(PromptPanelName, typeof(RectTransform));
            promptGo.transform.SetParent(canvasGo.transform, false);
            SetBottomCenter((RectTransform)promptGo.transform, 256f, 560f, 36f);
            Image promptImage = promptGo.AddComponent<Image>();
            promptImage.color = new Color(0f, 0f, 0f, 0.55f);
            _promptPanel = promptGo;

            _promptText = CreateText(PromptTextName, promptGo.transform, 20, FontStyle.Normal);
            RectTransform promptRect = (RectTransform)_promptText.transform;
            promptRect.anchorMin = Vector2.zero;
            promptRect.anchorMax = Vector2.one;
            promptRect.pivot = new Vector2(0.5f, 0.5f);
            promptRect.offsetMin = new Vector2(8f, 4f);
            promptRect.offsetMax = new Vector2(-8f, -4f);
            _promptText.alignment = TextAnchor.MiddleCenter;

            UiTheme.Restyle(canvasGo.transform);
            // Owner HUD feedback: the Seeds/Fertilizer/Rice stock panel is no longer shown on the
            // HUD (team farm stocks are shown in the Inventory window instead).
            CanvasGroup hiddenStock = stockGo.AddComponent<CanvasGroup>();
            hiddenStock.alpha = 0f;
            hiddenStock.interactable = false;
            hiddenStock.blocksRaycasts = false;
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
