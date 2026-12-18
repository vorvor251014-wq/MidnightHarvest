using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Co-op connection panel ("CO-OP" sub panel of the main menu): address + port fields,
    /// Create Room / Join / Leave buttons and a single status line driven by NetworkSession.
    /// Hidden until the main-menu COOP button reveals it; hides itself once a session is active
    /// (host goes to the lobby panel, client goes to the lobby panel) and after Leave.
    /// </summary>
    public sealed class ConnectionMenu : MonoBehaviour
    {
        public const string CanvasName = "ConnectionCanvas";
        public const string PanelName = "ConnectionPanel";
        public const string TitleTextName = "CoopTitleText";
        public const string CloseButtonName = "CloseButton";

        [SerializeField] private NetworkSession session;

        private Font _font;
        private GameObject _panelGo;
        private InputField _addressField;
        private InputField _portField;
        private Button _hostButton;
        private Button _joinButton;
        private Button _leaveButton;
        private Text _statusText;

        public bool IsPanelVisible => _panelGo != null && _panelGo.activeSelf;

        private void Awake()
        {
            if (session == null)
            {
                session = FindFirstObjectByType<NetworkSession>();
            }

            BuildUi();
            HidePanel();
        }

        private void Start()
        {
            if (session == null)
            {
                return;
            }

            session.StatusChanged += HandleStatusChanged;
            HandleStatusChanged(session.Status);
        }

        private void OnDestroy()
        {
            if (session != null)
            {
                session.StatusChanged -= HandleStatusChanged;
            }
        }

        private void Update()
        {
            RefreshControls();
        }

        public void ShowPanel()
        {
            if (_panelGo != null)
            {
                _panelGo.SetActive(true);
            }
        }

        public void HidePanel()
        {
            if (_panelGo != null)
            {
                _panelGo.SetActive(false);
            }
        }

        public void TogglePanel()
        {
            if (IsPanelVisible)
            {
                HidePanel();
            }
            else
            {
                ShowPanel();
            }
        }

        /// <summary>Parses the port field; falls back to the default port when the text is invalid.</summary>
        public bool TryGetPort(out ushort port)
        {
            if (_portField != null && ConnectionSettings.TryParsePort(_portField.text, out port))
            {
                return true;
            }

            port = ConnectionSettings.DefaultPort;
            return false;
        }

        public void RequestHost()
        {
            Sfx.Play2D(SfxId.UiClick);
            if (session == null)
            {
                SetStatus("No NetworkSession in scene.");
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            if (!ConnectionSettings.TryParsePort(_portField.text, out ushort port))
            {
                SetStatus(NetworkSession.InvalidPortStatus);
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            session.StartHost(port, true);
        }

        public void RequestJoin()
        {
            Sfx.Play2D(SfxId.UiClick);
            if (session == null)
            {
                SetStatus("No NetworkSession in scene.");
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            if (!ConnectionSettings.TryNormalizeAddress(_addressField.text, out string address))
            {
                SetStatus(NetworkSession.EmptyAddressStatus);
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            if (!ConnectionSettings.TryParsePort(_portField.text, out ushort port))
            {
                SetStatus(NetworkSession.InvalidPortStatus);
                Sfx.Play2D(SfxId.UiError);
                return;
            }

            session.StartClient(address, port);
        }

        public void RequestLeave()
        {
            Sfx.Play2D(SfxId.UiClick);
            if (session != null)
            {
                session.Leave();
            }
        }

        private string _lastStatus;

        private void HandleStatusChanged(string status)
        {
            bool wasActive = !string.IsNullOrEmpty(_lastStatus)
                && (_lastStatus.StartsWith("Hosting") || _lastStatus.StartsWith("Connected"));
            SetStatus(status);
            _lastStatus = status;
            if (string.IsNullOrEmpty(status))
            {
                return;
            }

            bool nowActive = status.StartsWith("Connected") || status.StartsWith("Hosting");
            if (nowActive && !wasActive)
            {
                Sfx.Play2D(SfxId.UiConfirm);
            }
            else if (status.StartsWith("Failed") || status.StartsWith("Connection failed") || status.StartsWith("Disconnected:"))
            {
                Sfx.Play2D(SfxId.UiError);
            }
        }

        private void SetStatus(string status)
        {
            if (_statusText != null)
            {
                _statusText.text = status;
            }
        }

        private void RefreshControls()
        {
            if (_hostButton == null)
            {
                return;
            }

            bool active = session != null && session.IsActive;
            if (active && IsPanelVisible)
            {
                // Session is live: the lobby panel (host) or the lobby view (client) takes over.
                HidePanel();
            }

            _hostButton.interactable = !active;
            _joinButton.interactable = !active;
            _addressField.interactable = !active;
            _portField.interactable = !active;
            _leaveButton.interactable = active;
        }

        private void BuildUi()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystemGo = new GameObject("ConnectionEventSystem");
                eventSystemGo.transform.SetParent(transform, false);
                eventSystemGo.AddComponent<EventSystem>();
                InputSystemUIInputModule inputModule = eventSystemGo.AddComponent<InputSystemUIInputModule>();
                inputModule.AssignDefaultActions();
            }

            _panelGo = CreateUiObject(PanelName, canvasGo.transform);
            RectTransform panelRect = (RectTransform)_panelGo.transform;
            panelRect.anchorMin = new Vector2(1f, 0.5f);
            panelRect.anchorMax = new Vector2(1f, 0.5f);
            panelRect.pivot = new Vector2(1f, 0.5f);
            panelRect.anchoredPosition = new Vector2(-48f, -8f);
            panelRect.sizeDelta = new Vector2(420f, 316f);
            Image panelImage = _panelGo.AddComponent<Image>();
            panelImage.color = new Color(0.05f, 0.06f, 0.11f, 0.92f);

            Text title = CreateText(TitleTextName, _panelGo.transform, LobbyRules.CoopPanelTitleText, 22, FontStyle.Bold);
            SetTopLeft((RectTransform)title.transform, 20f, 14f, 380f, 30f);
            title.color = new Color(1f, 0.87f, 0.58f, 1f);

            _addressField = CreateInputField(_panelGo.transform, "AddressInput", ConnectionSettings.DefaultAddress, 20f, 56f, 240f, 34f);
            _portField = CreateInputField(_panelGo.transform, "PortInput", ConnectionSettings.DefaultPort.ToString(), 272f, 56f, 128f, 34f);

            _hostButton = CreateButton(_panelGo.transform, "HostButton", LobbyRules.CreateRoomLabel, 20f, 102f, 180f, 40f, RequestHost);
            _joinButton = CreateButton(_panelGo.transform, "JoinButton", LobbyRules.JoinLabel, 212f, 102f, 188f, 40f, RequestJoin);
            _leaveButton = CreateButton(_panelGo.transform, "LeaveButton", LobbyRules.LeaveLabel, 20f, 152f, 380f, 38f, RequestLeave);

            _statusText = CreateText("StatusText", _panelGo.transform, NetworkSession.DisconnectedStatus, 15, FontStyle.Normal);
            SetTopLeft((RectTransform)_statusText.transform, 20f, 196f, 380f, 44f);
            _statusText.alignment = TextAnchor.UpperLeft;
            _statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _statusText.verticalOverflow = VerticalWrapMode.Overflow;

            CreateButton(_panelGo.transform, CloseButtonName, LobbyRules.BackLabel, 20f, 262f, 380f, 36f, ClosePanel);
            UiTheme.Restyle(canvasGo.transform);
        }

        private void ClosePanel()
        {
            Sfx.Play2D(SfxId.UiBack);
            HidePanel();
        }

        private InputField CreateInputField(Transform parent, string name, string value, float x, float y, float width, float height)
        {
            GameObject go = CreateUiObject(name, parent);
            SetTopLeft((RectTransform)go.transform, x, y, width, height);
            Image background = go.AddComponent<Image>();
            background.color = new Color(0.12f, 0.12f, 0.14f, 0.95f);

            Text text = CreateText("Text", go.transform, value, 14, FontStyle.Normal);
            text.supportRichText = false;
            StretchFull((RectTransform)text.transform, 6f, 3f);

            Text placeholder = CreateText("Placeholder", go.transform, string.Empty, 14, FontStyle.Normal);
            placeholder.color = new Color(1f, 1f, 1f, 0.35f);
            placeholder.fontStyle = FontStyle.Italic;
            StretchFull((RectTransform)placeholder.transform, 6f, 3f);

            InputField field = go.AddComponent<InputField>();
            field.textComponent = text;
            field.placeholder = placeholder;
            field.lineType = InputField.LineType.SingleLine;
            field.text = value;
            return field;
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
}
