using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Minimal day/night HUD built in code with legacy uGUI (top-right): day counter, phase label
    /// and clock. Hidden until bound to an active, spawned DayNightCycle.
    /// </summary>
    public sealed class DayNightHud : MonoBehaviour
    {
        public const string CanvasName = "DayNightCanvas";
        public const string DayTextName = "DayText";
        public const string PhaseTextName = "PhaseText";
        public const string TimerTextName = "TimerText";

        private Font _font;
        private Canvas _canvas;
        private Text _dayText;
        private Text _phaseText;
        private Text _timerText;
        private Image _skyIcon;
        private DayNightCycle _cycle;

        public DayNightCycle BoundCycle => _cycle;

        private void Awake()
        {
            BuildUi();
            SetVisible(false);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Bind(DayNightCycle cycle)
        {
            _cycle = cycle;
            if (_cycle == null)
            {
                Unbind();
                return;
            }

            SetVisible(true);
            Refresh();
        }

        public void Unbind()
        {
            _cycle = null;
            SetVisible(false);
        }

        private void Update()
        {
            if (_cycle == null)
            {
                return;
            }

            if (!_cycle.IsSpawned)
            {
                Unbind();
                return;
            }

            Refresh();
        }

        private void Refresh()
        {
            if (_cycle == null || _dayText == null)
            {
                return;
            }

            DayNightPhase phase = _cycle.CurrentPhase;
            _dayText.text = DayNightClock.FormatDayLabel(_cycle.DayNumber);
            _phaseText.text = DayNightClock.FormatPhaseLabel(phase);
            _timerText.text = DayNightClock.FormatClock(phase, _cycle.PhaseRemainingSeconds);
            if (_skyIcon != null)
            {
                Sprite icon = UiTheme.Sprite(phase == DayNightPhase.Night ? "icon_moon" : "icon_sun");
                if (icon != null && _skyIcon.sprite != icon)
                {
                    _skyIcon.sprite = icon;
                }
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

            // Top-right (owner HUD sketch): moon/sun icon + "Day 1" on the first row, phase and
            // clock compact below. EconomyHud's Money row sits directly underneath this panel.
            var panelGo = new GameObject("DayNightPanel", typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            SetTopRight((RectTransform)panelGo.transform, 16f, 16f, 190f, 80f);
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.55f);

            _skyIcon = UiTheme.AddIcon(panelGo.transform, "SkyIcon", "icon_sun", 10f, 8f, 28f);

            _dayText = CreateText(DayTextName, panelGo.transform, 21, FontStyle.Bold);
            SetTopLeft((RectTransform)_dayText.transform, 44f, 8f, 138f, 26f);
            _dayText.alignment = TextAnchor.MiddleLeft;

            _phaseText = CreateText(PhaseTextName, panelGo.transform, 13, FontStyle.Normal);
            SetTopLeft((RectTransform)_phaseText.transform, 12f, 44f, 74f, 22f);
            _phaseText.alignment = TextAnchor.MiddleLeft;

            _timerText = CreateText(TimerTextName, panelGo.transform, 20, FontStyle.Normal);
            SetTopLeft((RectTransform)_timerText.transform, 88f, 40f, 92f, 28f);
            _timerText.alignment = TextAnchor.MiddleRight;

            UiTheme.Restyle(canvasGo.transform);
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
    }
}
