using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Economy HUD built in code with legacy uGUI (owner HUD sketch):
    /// - top-centre: the amount of tax due / owed as one big red number (Midnight Harvest Display
    ///   numerals) with a small TAX caption;
    /// - top-right: the compact economy panel directly under the day/night panel (money first,
    ///   then debt, tax due day and special money);
    /// - bottom-centre interact prompt above the HUD cluster, and a centred game-over panel.
    /// Hidden until bound to a spawned EconomyManager. Original texts/names stay intact.
    /// </summary>
    public sealed class EconomyHud : MonoBehaviour
    {
        public const string CanvasName = "EconomyCanvas";
        public const string PanelName = "EconomyPanel";
        public const string MoneyTextName = "MoneyText";
        public const string DebtTextName = "DebtText";
        public const string TaxTextName = "TaxText";
        public const string SpecialTextName = "SpecialText";
        public const string BigTaxTextName = "BigTaxText";
        public const string TaxCaptionName = "TaxCaption";
        public const string PromptPanelName = "EconomyPromptPanel";
        public const string PromptTextName = "PromptText";
        public const string EconomyExtrasName = "EconomyExtras";
        public const string GameOverPanelName = "GameOverPanel";
        public const string GameOverTextName = "GameOverText";

        private Font _font;
        private Canvas _canvas;
        private GameObject _promptPanel;
        private Text _moneyText;
        private Text _debtText;
        private Text _taxText;
        private Text _specialText;
        private Text _bigTaxText;
        private Text _promptText;
        private GameObject _gameOverPanel;
        private Text _gameOverText;
        private EconomyManager _economy;

        public EconomyManager BoundEconomy => _economy;

        /// <summary>When true the lobby HUD owns the game-over overlay; this panel stays hidden.</summary>
        public bool SuppressGameOverPanel { get; set; }

        public string PromptText => _promptText != null ? _promptText.text : string.Empty;

        public bool IsPromptVisible => _promptPanel != null && _promptPanel.activeSelf;

        public string GameOverText => _gameOverText != null ? _gameOverText.text : string.Empty;

        public bool IsGameOverVisible => _gameOverPanel != null && _gameOverPanel.activeSelf;

        public static string FormatMoney(int money)
        {
            return EconomyRules.FormatMoneyLine(money);
        }

        public static string FormatDebt(int debt)
        {
            return EconomyRules.FormatDebtLine(debt);
        }

        public static string FormatTax(int roundTax, bool roundPaid, int dueDay)
        {
            return EconomyRules.FormatTaxLine(roundTax, roundPaid, dueDay);
        }

        public static string FormatSpecial(int special)
        {
            return EconomyRules.FormatSpecialLine(special);
        }

        /// <summary>
        /// Big top-centre TAX number: the total still owed this round (unpaid tax + debt). Zero
        /// once the round tax is paid and no debt remains.
        /// </summary>
        public static string FormatTaxDue(int roundTax, bool roundPaid, int debt)
        {
            int due = EconomyRules.TotalObligation(roundTax, roundPaid, debt);
            return Mathf.Max(0, due).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private void Awake()
        {
            BuildUi();
            SetPrompt(string.Empty);
            SetGameOverPanel(false);
            SetVisible(false);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(EconomyManager economy)
        {
            _economy = economy;
            if (_economy == null)
            {
                Unbind();
                return;
            }

            SetVisible(true);
            Refresh();
        }

        public void Unbind()
        {
            _economy = null;
            SetPrompt(string.Empty);
            if (_gameOverText != null)
            {
                _gameOverText.text = string.Empty;
            }

            SetGameOverPanel(false);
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
            if (_economy == null)
            {
                return;
            }

            if (!_economy.IsSpawned)
            {
                Unbind();
                return;
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_economy == null || _moneyText == null)
            {
                return;
            }

            _moneyText.text = FormatMoney(_economy.Money);
            _debtText.text = FormatDebt(_economy.Debt);
            _taxText.text = FormatTax(_economy.CurrentTax, _economy.RoundPaid, _economy.DueDay);
            _specialText.text = FormatSpecial(_economy.SpecialMoney);
            if (_bigTaxText != null)
            {
                _bigTaxText.text = FormatTaxDue(_economy.CurrentTax, _economy.RoundPaid, _economy.Debt);
            }
            bool showGameOver = _economy.IsGameOver && !SuppressGameOverPanel;
            if (showGameOver)
            {
                _gameOverText.text = EconomyRules.GameOverMessage(_economy.GameOverReason);
                SetGameOverPanel(true);
            }
            else
            {
                _gameOverText.text = string.Empty;
                SetGameOverPanel(false);
            }
        }

        private void SetGameOverPanel(bool visible)
        {
            if (_gameOverPanel != null && _gameOverPanel.activeSelf != visible)
            {
                _gameOverPanel.SetActive(visible);
            }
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

            // Top-centre: the amount of tax still owed, one big red number (owner sketch).
            var bigTaxGo = new GameObject(BigTaxTextName, typeof(RectTransform));
            bigTaxGo.transform.SetParent(canvasGo.transform, false);
            RectTransform bigTaxRect = (RectTransform)bigTaxGo.transform;
            bigTaxRect.anchorMin = new Vector2(0.5f, 1f);
            bigTaxRect.anchorMax = new Vector2(0.5f, 1f);
            bigTaxRect.pivot = new Vector2(0.5f, 1f);
            bigTaxRect.anchoredPosition = new Vector2(0f, -8f);
            bigTaxRect.sizeDelta = new Vector2(460f, 64f);
            _bigTaxText = bigTaxGo.AddComponent<Text>();
            _bigTaxText.font = _font;
            _bigTaxText.fontSize = 56;
            _bigTaxText.fontStyle = FontStyle.Bold;
            _bigTaxText.raycastTarget = false;
            _bigTaxText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _bigTaxText.verticalOverflow = VerticalWrapMode.Overflow;
            _bigTaxText.alignment = TextAnchor.MiddleCenter;
            _bigTaxText.color = new Color(0.95f, 0.13f, 0.10f, 1f);
            _bigTaxText.text = "0";

            Text taxCaption = CreateText(TaxCaptionName, canvasGo.transform, 15, FontStyle.Bold);
            RectTransform captionRect = (RectTransform)taxCaption.transform;
            captionRect.anchorMin = new Vector2(0.5f, 1f);
            captionRect.anchorMax = new Vector2(0.5f, 1f);
            captionRect.pivot = new Vector2(0.5f, 1f);
            captionRect.anchoredPosition = new Vector2(0f, -72f);
            captionRect.sizeDelta = new Vector2(200f, 20f);
            taxCaption.alignment = TextAnchor.MiddleCenter;
            taxCaption.text = "TAX";
            taxCaption.color = new Color(1f, 0.90f, 0.72f, 1f);

            // Top-right, directly under DayNightPanel (Day): the Money row is shown on the HUD
            // (owner request B). Debt / Tax detail / Special live in the hidden EconomyExtras child
            // (values still updated; shown in the Inventory header instead).
            var panelGo = new GameObject(PanelName, typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            // The visible plate is just the compact Money row (40 px); the hidden extras overflow
            // below it (no mask) and never show on the HUD.
            SetTopRight((RectTransform)panelGo.transform, 16f, 100f, 204f, 40f);
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.55f);

            UiTheme.AddIcon(panelGo.transform, "MoneyIcon", "icon_coin", 10f, 8f, 20f);

            _moneyText = CreateText(MoneyTextName, panelGo.transform, 15, FontStyle.Bold);
            SetTopLeft((RectTransform)_moneyText.transform, 36f, 6f, 162f, 24f);
            _moneyText.alignment = TextAnchor.MiddleLeft;

            var extrasGo = new GameObject(EconomyExtrasName, typeof(RectTransform));
            extrasGo.transform.SetParent(panelGo.transform, false);
            SetTopLeft((RectTransform)extrasGo.transform, 0f, 38f, 204f, 66f);

            UiTheme.AddIcon(extrasGo.transform, "DebtIcon", "icon_weight", 10f, 2f, 16f);
            UiTheme.AddIcon(extrasGo.transform, "TaxIcon", "icon_clock", 10f, 24f, 16f);
            UiTheme.AddIcon(extrasGo.transform, "SpecialIcon", "icon_special", 10f, 46f, 16f);

            _debtText = CreateText(DebtTextName, extrasGo.transform, 12, FontStyle.Normal);
            SetTopLeft((RectTransform)_debtText.transform, 32f, 0f, 164f, 20f);
            _debtText.alignment = TextAnchor.MiddleLeft;

            _taxText = CreateText(TaxTextName, extrasGo.transform, 12, FontStyle.Normal);
            SetTopLeft((RectTransform)_taxText.transform, 32f, 22f, 164f, 20f);
            _taxText.alignment = TextAnchor.MiddleLeft;

            _specialText = CreateText(SpecialTextName, extrasGo.transform, 12, FontStyle.Normal);
            SetTopLeft((RectTransform)_specialText.transform, 32f, 44f, 164f, 20f);
            _specialText.alignment = TextAnchor.MiddleLeft;

            _promptPanel = new GameObject(PromptPanelName, typeof(RectTransform));
            _promptPanel.transform.SetParent(canvasGo.transform, false);
            SetBottomCenter((RectTransform)_promptPanel.transform, 256f, 560f, 36f);
            Image promptImage = _promptPanel.AddComponent<Image>();
            promptImage.color = new Color(0f, 0f, 0f, 0.55f);

            _promptText = CreateText(PromptTextName, _promptPanel.transform, 18, FontStyle.Normal);
            RectTransform promptRect = (RectTransform)_promptText.transform;
            promptRect.anchorMin = Vector2.zero;
            promptRect.anchorMax = Vector2.one;
            promptRect.pivot = new Vector2(0.5f, 0.5f);
            promptRect.offsetMin = new Vector2(8f, 4f);
            promptRect.offsetMax = new Vector2(-8f, -4f);
            _promptText.alignment = TextAnchor.MiddleCenter;
            _promptText.horizontalOverflow = HorizontalWrapMode.Wrap;

            _gameOverPanel = new GameObject(GameOverPanelName, typeof(RectTransform));
            _gameOverPanel.transform.SetParent(canvasGo.transform, false);
            SetCenter((RectTransform)_gameOverPanel.transform, 760f, 150f);
            Image gameOverImage = _gameOverPanel.AddComponent<Image>();
            gameOverImage.color = new Color(0.35f, 0.03f, 0.03f, 0.8f);

            _gameOverText = CreateText(GameOverTextName, _gameOverPanel.transform, 24, FontStyle.Bold);
            RectTransform gameOverRect = (RectTransform)_gameOverText.transform;
            gameOverRect.anchorMin = Vector2.zero;
            gameOverRect.anchorMax = Vector2.one;
            gameOverRect.pivot = new Vector2(0.5f, 0.5f);
            gameOverRect.offsetMin = new Vector2(12f, 8f);
            gameOverRect.offsetMax = new Vector2(-12f, -8f);
            _gameOverText.alignment = TextAnchor.MiddleCenter;

            UiTheme.Restyle(canvasGo.transform);
            // Big red tax digits in the Midnight Harvest Display font (tinted red via the mono atlas).
            UiTheme.ApplyDisplayFont(_bigTaxText, 54f, 2f);
            // Owner request B: Money stays visible on the HUD; the Debt/Tax/Special rows are
            // hidden (they are shown in the Inventory header instead).
            CanvasGroup hiddenExtras = extrasGo.AddComponent<CanvasGroup>();
            hiddenExtras.alpha = 0f;
            hiddenExtras.interactable = false;
            hiddenExtras.blocksRaycasts = false;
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

        private static void SetCenter(RectTransform rect, float width, float height)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(width, height);
        }
    }
}
