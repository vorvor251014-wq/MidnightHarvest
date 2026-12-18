using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Greybox audio settings panel (Plan 6.5) built in code with legacy uGUI. Follows lusiO's
    /// AudioSettingsStore contract: every slider change writes the store and calls
    /// AudioManager.Instance?.RefreshSettings(); closing/resetting saves PlayerPrefs; Reset to
    /// Defaults writes the Default* values (never AudioSettingsStore.ResetAll, which is a test helper).
    /// Local-only presentation: never networked, never creates or destroys AudioManager.
    /// </summary>
    public sealed class AudioSettingsPanel : MonoBehaviour
    {
        public const string PanelName = "SettingsPanel";
        public const string TitleTextName = "SettingsTitleText";
        public const string RowsName = "Rows";
        public const string SliderName = "Slider";
        public const string LabelName = "Label";
        public const string ValueTextName = "ValueText";
        public const string ResetDefaultsButtonName = "ResetDefaultsButton";
        public const string CloseButtonName = "CloseButton";
        public const string PlaybackToggleButtonName = "PlaybackToggleButton";
        public const string PlaybackOnLabel = "Game Sound: ON";
        public const string PlaybackOffLabel = "Game Sound: OFF (muted)";

        public static readonly string[] RowNames = { "MasterRow", "MusicRow", "AmbienceRow", "SfxRow", "UiRow" };

        private Font _font;
        private GameObject _panel;
        private Slider[] _sliders;
        private Text[] _valueTexts;
        private Text _playbackToggleLabel;

        public bool IsOpen { get; private set; }

        public event Action Opened;
        public event Action Closed;

        private void Awake()
        {
            BuildUi();
            SetVisible(false);
        }

        public void Open()
        {
            RefreshFromStore();
            AudioManager.Instance?.RefreshSettings();
            SetVisible(true);
            IsOpen = true;
            Sfx.Play2D(SfxId.UiClick);
            Opened?.Invoke();
        }

        public void Close()
        {
            PlayerPrefs.Save();
            SetVisible(false);
            IsOpen = false;
            Sfx.Play2D(SfxId.UiBack);
            Closed?.Invoke();
        }

        public void ResetToDefaults()
        {
            LobbyRules.ResetChannelVolumesToDefaults();
            AudioManager.Instance?.RefreshSettings();
            RefreshFromStore();
            PlayerPrefs.Save();
            Sfx.Play2D(SfxId.UiConfirm);
        }

        public void ApplyChannel(int channel, float value)
        {
            if (channel < 0 || channel >= LobbyRules.VolumeChannelCount)
            {
                return;
            }

            float clamped = Mathf.Clamp01(value);
            LobbyRules.SetChannelVolume(channel, clamped);
            AudioManager.Instance?.RefreshSettings();
            if (_sliders != null && channel < _sliders.Length)
            {
                if (_sliders[channel] != null)
                {
                    _sliders[channel].SetValueWithoutNotify(clamped);
                }

                if (_valueTexts[channel] != null)
                {
                    _valueTexts[channel].text = LobbyRules.FormatVolumePercent(clamped);
                }
            }
        }

        /// <summary>
        /// Global kill switch toggle (muted by default): flips AudioSettingsStore.PlaybackEnabled and
        /// applies it immediately through the AudioManager gate. When switched on, plays UiConfirm.
        /// </summary>
        public void TogglePlayback()
        {
            SetPlaybackEnabled(!AudioSettingsStore.PlaybackEnabled);
        }

        public void SetPlaybackEnabled(bool enabled)
        {
            AudioSettingsStore.PlaybackEnabled = enabled;
            AudioManager.Instance?.RefreshSettings();
            RefreshPlaybackToggleLabel();
            PlayerPrefs.Save();
            if (enabled)
            {
                Sfx.Play2D(SfxId.UiConfirm);
            }
        }

        private void RefreshPlaybackToggleLabel()
        {
            if (_playbackToggleLabel != null)
            {
                _playbackToggleLabel.text = AudioSettingsStore.PlaybackEnabled ? PlaybackOnLabel : PlaybackOffLabel;
            }
        }

        private void RefreshFromStore()
        {
            RefreshPlaybackToggleLabel();
            if (_sliders == null)
            {
                return;
            }

            for (int i = 0; i < _sliders.Length; i++)
            {
                float value = LobbyRules.GetChannelVolume(i);
                if (_sliders[i] != null)
                {
                    _sliders[i].SetValueWithoutNotify(value);
                }

                if (_valueTexts[i] != null)
                {
                    _valueTexts[i].text = LobbyRules.FormatVolumePercent(value);
                }
            }
        }

        private void SetVisible(bool visible)
        {
            if (_panel != null && _panel.activeSelf != visible)
            {
                _panel.SetActive(visible);
            }
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _panel = new GameObject(PanelName, typeof(RectTransform));
            _panel.transform.SetParent(transform, false);
            RectTransform panelRect = (RectTransform)_panel.transform;
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(460f, 452f);
            Image panelImage = _panel.AddComponent<Image>();
            panelImage.color = new Color(0.08f, 0.08f, 0.1f, 0.95f);

            Text title = CreateText(TitleTextName, _panel.transform, LobbyRules.SettingsTitleText, 22, FontStyle.Bold);
            SetTopLeft((RectTransform)title.transform, 20f, 14f, 420f, 30f);

            var rowsGo = new GameObject(RowsName, typeof(RectTransform));
            rowsGo.transform.SetParent(_panel.transform, false);
            SetTopLeft((RectTransform)rowsGo.transform, 20f, 56f, 420f, 264f);

            _sliders = new Slider[LobbyRules.VolumeChannelCount];
            _valueTexts = new Text[LobbyRules.VolumeChannelCount];
            for (int i = 0; i < LobbyRules.VolumeChannelCount; i++)
            {
                var rowGo = new GameObject(RowNames[i], typeof(RectTransform));
                rowGo.transform.SetParent(rowsGo.transform, false);
                SetTopLeft((RectTransform)rowGo.transform, 0f, i * 52f, 420f, 44f);

                Text label = CreateText(LabelName, rowGo.transform, LobbyRules.VolumeLabels[i], 16, FontStyle.Normal);
                SetTopLeft((RectTransform)label.transform, 0f, 10f, 110f, 24f);
                label.alignment = TextAnchor.MiddleLeft;

                int channel = i;
                Slider slider = CreateSlider(rowGo.transform, 120f, 11f, 190f, 22f);
                slider.onValueChanged.AddListener(v => ApplyChannel(channel, v));
                _sliders[i] = slider;

                Text valueText = CreateText(ValueTextName, rowGo.transform, string.Empty, 16, FontStyle.Normal);
                SetTopLeft((RectTransform)valueText.transform, 322f, 10f, 90f, 24f);
                valueText.alignment = TextAnchor.MiddleRight;
                _valueTexts[i] = valueText;
            }

            Button playbackToggle = CreateButton(_panel.transform, PlaybackToggleButtonName, PlaybackOffLabel, 20f, 334f, 420f, 38f, TogglePlayback);
            _playbackToggleLabel = playbackToggle.transform.Find("Label").GetComponent<Text>();
            CreateButton(_panel.transform, ResetDefaultsButtonName, LobbyRules.ResetDefaultsLabel, 20f, 394f, 200f, 38f, ResetToDefaults);
            CreateButton(_panel.transform, CloseButtonName, LobbyRules.CloseLabel, 240f, 394f, 200f, 38f, Close);
            UiTheme.Restyle(_panel.transform);
            UiTheme.ApplyDisplayFont(title, 24f, 1.5f);
            RefreshFromStore();
        }

        private Slider CreateSlider(Transform parent, float x, float y, float width, float height)
        {
            GameObject go = CreateUiObject(SliderName, parent);
            SetTopLeft((RectTransform)go.transform, x, y, width, height);

            GameObject backgroundGo = CreateUiObject("Background", go.transform);
            StretchFull((RectTransform)backgroundGo.transform, 0f, 0f);
            Image background = backgroundGo.AddComponent<Image>();
            background.color = new Color(0.22f, 0.22f, 0.26f, 0.95f);
            background.raycastTarget = true;

            GameObject fillAreaGo = CreateUiObject("Fill Area", go.transform);
            StretchFull((RectTransform)fillAreaGo.transform, 0f, 0f);
            GameObject fillGo = CreateUiObject("Fill", fillAreaGo.transform);
            StretchFull((RectTransform)fillGo.transform, 0f, 0f);
            Image fillImage = fillGo.AddComponent<Image>();
            fillImage.color = new Color(0.3f, 0.55f, 0.85f, 1f);
            fillImage.raycastTarget = false;

            GameObject handleAreaGo = CreateUiObject("Handle Slide Area", go.transform);
            StretchFull((RectTransform)handleAreaGo.transform, 8f, 0f);
            GameObject handleGo = CreateUiObject("Handle", handleAreaGo.transform);
            RectTransform handleRect = (RectTransform)handleGo.transform;
            handleRect.anchorMin = new Vector2(0f, 0f);
            handleRect.anchorMax = new Vector2(0f, 1f);
            handleRect.pivot = new Vector2(0.5f, 0.5f);
            handleRect.sizeDelta = new Vector2(16f, 0f);
            handleRect.anchoredPosition = Vector2.zero;
            Image handleImage = handleGo.AddComponent<Image>();
            handleImage.color = UiTheme.Gold;

            Slider slider = go.AddComponent<Slider>();
            slider.fillRect = (RectTransform)fillGo.transform;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            SliderTrackInput trackInput = backgroundGo.AddComponent<SliderTrackInput>();
            trackInput.Configure(slider);
            return slider;
        }

        private Button CreateButton(Transform parent, string name, string label, float x, float y, float width, float height, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUiObject(name, parent);
            SetTopLeft((RectTransform)go.transform, x, y, width, height);
            Image background = go.AddComponent<Image>();
            background.color = new Color(0.22f, 0.3f, 0.42f, 0.95f);

            Button button = go.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(onClick);

            Text text = CreateText("Label", go.transform, label, 15, FontStyle.Normal);
            text.alignment = TextAnchor.MiddleCenter;
            StretchFull((RectTransform)text.transform, 0f, 0f);
            return button;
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

    /// <summary>
    /// Lets a click or drag anywhere on a slider track set the value from the pointer's horizontal
    /// position (the default Slider only drags from its handle). Setting Slider.value raises
    /// onValueChanged, which routes through AudioSettingsPanel.ApplyChannel (store + RefreshSettings).
    /// </summary>
    public sealed class SliderTrackInput : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        private Slider _slider;

        public void Configure(Slider slider)
        {
            _slider = slider;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (eventData == null)
            {
                return;
            }

            ApplyPointerPosition(eventData.pressEventCamera, eventData.position);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (eventData == null)
            {
                return;
            }

            ApplyPointerPosition(eventData.pressEventCamera, eventData.position);
        }

        public void ApplyPointerPosition(Camera eventCamera, Vector2 screenPosition)
        {
            if (_slider == null)
            {
                return;
            }

            RectTransform trackRect = (RectTransform)_slider.transform;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(trackRect, screenPosition, eventCamera, out Vector2 local))
            {
                return;
            }

            Rect rect = trackRect.rect;
            float normalized = rect.width <= 0f ? 0f : Mathf.InverseLerp(rect.xMin, rect.xMax, local.x);
            _slider.value = normalized;
        }
    }
}
