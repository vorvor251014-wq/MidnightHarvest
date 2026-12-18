using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>One clickable row inside the shop window (offer label + Buy/Sell/Pay button).</summary>
    public sealed class ShopWindowRow
    {
        public string Label;
        public string ButtonLabel = "Buy";
        public bool Enabled;
        public Action OnClick;
    }

    /// <summary>What the shop window renders on a given frame (computed from live game state).</summary>
    public sealed class ShopWindowState
    {
        public string Title;
        public string Info;
        public ShopWindowRow[] Rows;
    }

    /// <summary>
    /// Local-only uGUI shop/trade window. Pressing E at any vendor station opens it instead of
    /// buying/selling immediately; the window shows the shop title, the player's money, one row per
    /// offer (label + Buy/Sell/Pay button) and a Close button (Esc also closes). The opener supplies
    /// a provider delegate that is re-evaluated every frame, so prices/affordability update live.
    /// Row callbacks call the existing server-authoritative request RPCs (nothing is trusted here).
    /// </summary>
    public sealed class ShopWindow : MonoBehaviour
    {
        public const string CanvasName = "ShopCanvas";
        public const string PanelName = "ShopPanel";
        public const string TitleTextName = "ShopTitleText";
        public const string InfoTextName = "ShopInfoText";
        public const string RowsName = "ShopRows";
        public const string CloseButtonName = "ShopCloseButton";
        public const int MaxRows = 4;

        private sealed class RowWidgets
        {
            public GameObject Go;
            public Text Label;
            public Button Button;
            public Text ButtonLabel;
        }

        private Font _font;
        private GameObject _panel;
        private Text _titleText;
        private Text _infoText;
        private Button _closeButton;
        private readonly List<RowWidgets> _rowWidgets = new List<RowWidgets>();
        private Func<ShopWindowState> _provider;
        private ShopWindowRow[] _rows = new ShopWindowRow[0];
        private bool _open;

        public bool IsOpen => _open;

        public string TitleText => _titleText != null ? _titleText.text : string.Empty;

        public string InfoText => _infoText != null ? _infoText.text : string.Empty;

        public int RowCount { get; private set; }

        /// <summary>Finds the scene's shop window or creates one on demand.</summary>
        public static ShopWindow Ensure()
        {
            ShopWindow existing = FindFirstObjectByType<ShopWindow>(FindObjectsInactive.Include);
            if (existing != null)
            {
                return existing;
            }

            var go = new GameObject("ShopWindow");
            return go.AddComponent<ShopWindow>();
        }

        public void Open(string title, Func<ShopWindowState> provider)
        {
            _provider = provider;
            _open = true;
            if (_titleText != null)
            {
                _titleText.text = title ?? string.Empty;
            }

            if (_panel != null && !_panel.activeSelf)
            {
                _panel.SetActive(true);
            }

            RefreshNow();
        }

        public void Close()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            _provider = null;
            _rows = new ShopWindowRow[0];
            RowCount = 0;
            if (_panel != null)
            {
                _panel.SetActive(false);
            }

            Sfx.Play2D(SfxId.UiBack);
        }

        public string GetRowLabel(int index)
        {
            return index >= 0 && index < _rows.Length && _rows[index] != null ? _rows[index].Label ?? string.Empty : string.Empty;
        }

        public string GetRowButtonLabel(int index)
        {
            return index >= 0 && index < _rows.Length && _rows[index] != null ? _rows[index].ButtonLabel ?? string.Empty : string.Empty;
        }

        public bool IsRowEnabled(int index)
        {
            return index >= 0 && index < _rows.Length && _rows[index] != null && _rows[index].Enabled;
        }

        /// <summary>Clicks the row's action button (same path as the UI button).</summary>
        public void ClickRow(int index)
        {
            if (!_open || index < 0 || index >= _rows.Length || _rows[index] == null || !_rows[index].Enabled)
            {
                return;
            }

            ShopWindowRow row = _rows[index];
            Sfx.Play2D(SfxId.UiClick);
            Action click = row.OnClick;
            if (click != null)
            {
                click();
            }

            RefreshNow();
        }

        /// <summary>Clicks the Close button (same path as the UI button).</summary>
        public void ClickClose()
        {
            Close();
        }

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void Update()
        {
            if (!_open)
            {
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Close();
                return;
            }

            RefreshNow();
        }

        private void RefreshNow()
        {
            if (!_open || _provider == null)
            {
                return;
            }

            ShopWindowState state = _provider();
            if (state == null)
            {
                return;
            }

            if (_titleText != null && state.Title != null)
            {
                _titleText.text = state.Title;
            }

            if (_infoText != null)
            {
                _infoText.text = state.Info ?? string.Empty;
            }

            _rows = state.Rows ?? new ShopWindowRow[0];
            RowCount = Mathf.Min(_rows.Length, MaxRows);
            for (int i = 0; i < _rowWidgets.Count; i++)
            {
                RowWidgets widgets = _rowWidgets[i];
                bool active = i < RowCount && _rows[i] != null;
                if (widgets.Go.activeSelf != active)
                {
                    widgets.Go.SetActive(active);
                }

                if (!active)
                {
                    continue;
                }

                ShopWindowRow row = _rows[i];
                widgets.Label.text = row.Label ?? string.Empty;
                widgets.ButtonLabel.text = string.IsNullOrEmpty(row.ButtonLabel) ? "Buy" : row.ButtonLabel;
                widgets.Button.interactable = row.Enabled;
            }
        }

        private void HandleRowClicked(int index)
        {
            ClickRow(index);
        }

        private void BuildUi()
        {
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystemGo = new GameObject("ShopEventSystem");
                eventSystemGo.transform.SetParent(transform, false);
                eventSystemGo.AddComponent<EventSystem>();
                InputSystemUIInputModule inputModule = eventSystemGo.AddComponent<InputSystemUIInputModule>();
                inputModule.AssignDefaultActions();
            }

            _panel = CreateUiObject(PanelName, canvasGo.transform);
            RectTransform panelRect = (RectTransform)_panel.transform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(560f, 388f);
            Image panelImage = _panel.AddComponent<Image>();
            panelImage.color = new Color(0.05f, 0.06f, 0.11f, 0.94f);

            _titleText = CreateText(TitleTextName, _panel.transform, string.Empty, 24, FontStyle.Bold);
            SetTopLeft((RectTransform)_titleText.transform, 24f, 16f, 512f, 34f);
            _titleText.color = new Color(1f, 0.87f, 0.58f, 1f);

            _infoText = CreateText(InfoTextName, _panel.transform, string.Empty, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)_infoText.transform, 24f, 54f, 512f, 26f);

            GameObject rowsGo = CreateUiObject(RowsName, _panel.transform);
            SetTopLeft((RectTransform)rowsGo.transform, 24f, 88f, 512f, MaxRows * 62f);
            for (int i = 0; i < MaxRows; i++)
            {
                int index = i;
                var rowGo = CreateUiObject("Row_" + i, rowsGo.transform);
                SetTopLeft((RectTransform)rowGo.transform, 0f, i * 62f, 512f, 56f);
                Image rowImage = rowGo.AddComponent<Image>();
                rowImage.color = new Color(0.10f, 0.12f, 0.18f, 0.85f);

                Text label = CreateText("Label", rowGo.transform, string.Empty, 17, FontStyle.Normal);
                SetTopLeft((RectTransform)label.transform, 12f, 6f, 340f, 44f);
                label.alignment = TextAnchor.MiddleLeft;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.verticalOverflow = VerticalWrapMode.Overflow;

                var buttonGo = CreateUiObject("Button", rowGo.transform);
                SetTopLeft((RectTransform)buttonGo.transform, 362f, 8f, 138f, 40f);
                Image buttonImage = buttonGo.AddComponent<Image>();
                buttonImage.color = new Color(0.22f, 0.3f, 0.42f, 0.95f);
                Button button = buttonGo.AddComponent<Button>();
                button.targetGraphic = buttonImage;
                button.onClick.AddListener(() => HandleRowClicked(index));
                Text buttonLabel = CreateText("Label", buttonGo.transform, "Buy", 18, FontStyle.Bold);
                buttonLabel.alignment = TextAnchor.MiddleCenter;
                StretchFull((RectTransform)buttonLabel.transform, 0f, 0f);

                _rowWidgets.Add(new RowWidgets { Go = rowGo, Label = label, Button = button, ButtonLabel = buttonLabel });
            }

            var closeGo = CreateUiObject(CloseButtonName, _panel.transform);
            SetTopLeft((RectTransform)closeGo.transform, 24f, 334f, 512f, 40f);
            Image closeImage = closeGo.AddComponent<Image>();
            closeImage.color = new Color(0.22f, 0.24f, 0.3f, 0.95f);
            _closeButton = closeGo.AddComponent<Button>();
            _closeButton.targetGraphic = closeImage;
            _closeButton.onClick.AddListener(ClickClose);
            Text closeLabel = CreateText("Label", closeGo.transform, "Close (Esc)", 16, FontStyle.Normal);
            closeLabel.alignment = TextAnchor.MiddleCenter;
            StretchFull((RectTransform)closeLabel.transform, 0f, 0f);

            UiTheme.Restyle(canvasGo.transform);
            UiTheme.ApplyDisplayFont(_titleText, 28f, 1.5f);
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style)
        {
            GameObject go = CreateUiObject(name, parent);
            Text text = go.AddComponent<Text>();
            text.font = _font;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            text.raycastTarget = false;
            return text;
        }

        private static GameObject CreateUiObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void SetTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void StretchFull(RectTransform rect, float paddingX, float paddingY)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(paddingX, paddingY);
            rect.offsetMax = new Vector2(-paddingX, -paddingY);
        }
    }
}
