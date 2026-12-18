using UnityEngine;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Player HUD built in code with legacy uGUI (owner HUD sketch):
    /// - left: bag button with the "Tab" label that opens the Inventory window;
    /// - bottom-centre wood cluster: Stamina bar (gold), Mana bar (cyan) and — aligned from the
    ///   CombatHud canvas — the wider red HP bar, followed by two Hand slots and the small
    ///   weight / potions / hint footer;
    /// - prompt panel just above the cluster.
    /// The original object names and text formats (ManaText, StaminaText, WeightText, HandText,
    /// PotionText, HintText, ManaBar, StaminaBar, WeightBar, icons) stay in place for the tests.
    /// Hidden until bound to a spawned PlayerInventory.
    /// </summary>
    public sealed class PlayerHud : MonoBehaviour
    {
        public const string CanvasName = "PlayerCanvas";
        public const string PanelName = "PlayerPanel";
        public const string ManaTextName = "ManaText";
        public const string StaminaTextName = "StaminaText";
        public const string WeightTextName = "WeightText";
        public const string HandTextName = "HandText";
        public const string PotionTextName = "PotionText";
        public const string HintTextName = "HintText";
        public const string PromptPanelName = "PlayerPromptPanel";
        public const string PromptTextName = "PromptText";
        public const string InventoryButtonName = "InventoryButton";
        public const string SettingsButtonName = "SettingsButton";
        public const string BarsFrameName = "BarsFrame";
        public const string HandSlotsRootName = "HandSlots";
        public const string HandSlotPrefix = "HandSlot_";

        /// <summary>Compact Stamina/Mana/HP bar size inside the wood frame (owner HUD v3).</summary>
        public const float CompactBarWidth = 190f;
        public const float CompactBarHeight = 12f;
        public const float CompactBarX = 125f;
        public const float CompactBarHeightsTopOffset = 10f;

        /// <summary>Reference layout size of the HUD canvases (matches the Shop/Inventory windows).</summary>
        public static readonly Vector2 ReferenceResolution = new Vector2(960f, 540f);

        private Font _font;
        private Canvas _canvas;
        private Text _manaText;
        private Text _staminaText;
        private Text _weightText;
        private Text _handText;
        private Text _potionText;
        private Text _hintText;
        private GameObject _promptPanel;
        private Text _promptText;
        private Image _manaFill;
        private Image _staminaFill;
        private Image _weightFill;
        private Button _inventoryButton;
        private Button _settingsButton;
        private readonly Image[] _handSlotBackgrounds = new Image[2];
        private readonly Image[] _handSlotIcons = new Image[2];
        private readonly Text[] _handSlotNames = new Text[2];
        private PlayerInventory _inventory;
        private LobbyHud _lobbyHud;

        public PlayerInventory BoundInventory => _inventory;

        public string PromptText => _promptText != null ? _promptText.text : string.Empty;

        public bool IsPromptVisible => _promptPanel != null && _promptPanel.activeSelf;

        public Button InventoryButton => _inventoryButton;

        public Button SettingsButton => _settingsButton;

        public static string FormatMana(float mana, float maxMana)
        {
            return ItemRules.FormatManaLine(mana, maxMana);
        }

        public static string FormatStamina(float stamina, float maxStamina)
        {
            return ItemRules.FormatStaminaLine(stamina, maxStamina);
        }

        public static string FormatWeight(float weight, float capacity)
        {
            return ItemRules.FormatWeightLine(weight, capacity);
        }

        public static string FormatHand(ItemDefinition selected)
        {
            return ItemRules.FormatHandLine(selected);
        }

        public static string FormatPotions(int potions)
        {
            return ItemRules.FormatPotionsLine(potions);
        }

        public static string FormatHint(ItemDefinition selected, float mana, int potions)
        {
            return ItemRules.FormatActionHint(selected, mana, potions);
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

        public void Bind(PlayerInventory inventory)
        {
            _inventory = inventory;
            if (_inventory == null)
            {
                Unbind();
                return;
            }

            SetVisible(true);
            Refresh();
        }

        public void Unbind()
        {
            _inventory = null;
            SetPrompt(string.Empty);
            ClearLines();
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
            if (_inventory == null)
            {
                return;
            }

            if (!_inventory.IsSpawned)
            {
                Unbind();
                return;
            }

            Refresh();
            HideWhileLobbyPanelShows();
        }

        /// <summary>
        /// Owner feedback: while the lobby panel is on screen the bottom HUD cluster must not
        /// overlap it. The HUD stays bound and returns as soon as the round starts.
        /// </summary>
        private void HideWhileLobbyPanelShows()
        {
            if (_lobbyHud == null)
            {
                _lobbyHud = FindFirstObjectByType<LobbyHud>();
            }

            bool lobbyVisible = _lobbyHud != null && _lobbyHud.IsLobbyPanelVisible;
            SetVisible(!lobbyVisible);
        }

        /// <summary>Bag + "Tab" button: opens the Inventory window for the bound local player.</summary>
        private void OnInventoryButtonClicked()
        {
            if (_inventory == null || !_inventory.IsSpawned)
            {
                return;
            }

            InventoryWindow window = InventoryWindow.Ensure();
            if (window.IsOpen)
            {
                window.ClickClose();
                return;
            }

            window.Open(_inventory);
        }

        /// <summary>Settings button: opens the in-game settings window (audio panel + Esc to close).</summary>
        private void OnSettingsButtonClicked()
        {
            if (_inventory == null || !_inventory.IsSpawned)
            {
                return;
            }

            GameSettingsWindow window = GameSettingsWindow.Ensure();
            if (window.IsOpen)
            {
                window.ClickClose();
                return;
            }

            window.Open(_inventory);
        }

        private void Refresh()
        {
            if (_inventory == null || _manaText == null)
            {
                return;
            }

            _manaText.text = FormatMana(_inventory.Mana, _inventory.MaxMana);
            _staminaText.text = FormatStamina(_inventory.Stamina, _inventory.MaxStamina);
            _weightText.text = FormatWeight(_inventory.Weight, _inventory.Capacity);
            SetBar(_manaFill, _inventory.Mana, _inventory.MaxMana);
            SetBar(_staminaFill, _inventory.Stamina, _inventory.MaxStamina);
            SetBar(_weightFill, _inventory.Weight, _inventory.Capacity);
            ItemDefinition selected = _inventory.SelectedItem;
            _handText.text = FormatHand(selected);
            _potionText.text = FormatPotions(_inventory.ManaPotions);
            _hintText.text = FormatHint(selected, _inventory.Mana, _inventory.ManaPotions);
            RefreshHandSlots(selected);
            if (_inventoryButton != null)
            {
                _inventoryButton.interactable = true;
            }

            if (_settingsButton != null)
            {
                _settingsButton.interactable = true;
            }
        }

        private void RefreshHandSlots(ItemDefinition selected)
        {
            // Slot 0 = the held/selected item, slot 1 = the next item in [Q] cycle order (preview).
            ItemDefinition next = null;
            if (_inventory.ItemCount > 1 && _inventory.SelectedIndex >= 0)
            {
                int nextIndex = (_inventory.SelectedIndex + 1) % _inventory.ItemCount;
                next = _inventory.GetItem(nextIndex);
                if (next != null && selected != null && next.Id == selected.Id)
                {
                    next = null;
                }
            }

            SetHandSlot(0, selected, selected != null);
            SetHandSlot(1, next, false);
        }

        private void SetHandSlot(int index, ItemDefinition item, bool isSelected)
        {
            if (index < 0 || index >= _handSlotIcons.Length) return;
            Image background = _handSlotBackgrounds[index];
            Image icon = _handSlotIcons[index];
            Text label = _handSlotNames[index];
            if (background != null)
            {
                background.color = isSelected ? new Color(1f, 0.85f, 0.45f, 1f) : new Color(0.58f, 0.58f, 0.64f, 1f);
            }

            if (icon != null)
            {
                Sprite sprite = item != null ? UiTheme.Sprite(InventoryWindow.IconFor(item)) : null;
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }

            if (label != null)
            {
                label.text = item != null ? item.DisplayName : (index == 0 ? "Empty" : "Empty");
            }
        }

        private void ClearLines()
        {
            if (_manaText != null) _manaText.text = string.Empty;
            if (_staminaText != null) _staminaText.text = string.Empty;
            if (_weightText != null) _weightText.text = string.Empty;
            if (_handText != null) _handText.text = string.Empty;
            if (_potionText != null) _potionText.text = string.Empty;
            if (_hintText != null) _hintText.text = string.Empty;
            for (int i = 0; i < _handSlotIcons.Length; i++)
            {
                if (_handSlotIcons[i] != null) _handSlotIcons[i].enabled = false;
                if (_handSlotNames[i] != null) _handSlotNames[i].text = string.Empty;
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
            scaler.referenceResolution = ReferenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // ---- Left: bag icon + "Tab" button that opens the Inventory window ----
            var buttonGo = CreateUiObject(InventoryButtonName, canvasGo.transform);
            RectTransform buttonRect = (RectTransform)buttonGo.transform;
            buttonRect.anchorMin = new Vector2(0f, 1f);
            buttonRect.anchorMax = new Vector2(0f, 1f);
            buttonRect.pivot = new Vector2(0f, 1f);
            buttonRect.anchoredPosition = new Vector2(20f, -132f);
            buttonRect.sizeDelta = new Vector2(92f, 92f);
            Image buttonImage = buttonGo.AddComponent<Image>();
            buttonImage.color = new Color(0.22f, 0.3f, 0.42f, 0.95f);
            _inventoryButton = buttonGo.AddComponent<Button>();
            _inventoryButton.targetGraphic = buttonImage;
            _inventoryButton.transition = Selectable.Transition.SpriteSwap;
            _inventoryButton.onClick.AddListener(OnInventoryButtonClicked);
            _inventoryButton.interactable = false;
            UiTheme.AddIcon(buttonGo.transform, "BagIcon", "icon_bag", 27f, 7f, 38f);
            Text tabLabel = CreateText("Label", buttonGo.transform, 17, FontStyle.Bold);
            SetTopLeft((RectTransform)tabLabel.transform, 4f, 50f, 84f, 26f);
            tabLabel.text = "Tab";
            tabLabel.alignment = TextAnchor.MiddleCenter;

            // ---- Settings button (owner feedback: in-game settings on the HUD) ----
            var settingsGo = CreateUiObject(SettingsButtonName, canvasGo.transform);
            RectTransform settingsRect = (RectTransform)settingsGo.transform;
            settingsRect.anchorMin = new Vector2(0f, 1f);
            settingsRect.anchorMax = new Vector2(0f, 1f);
            settingsRect.pivot = new Vector2(0f, 1f);
            settingsRect.anchoredPosition = new Vector2(20f, -232f);
            settingsRect.sizeDelta = new Vector2(92f, 44f);
            Image settingsImage = settingsGo.AddComponent<Image>();
            settingsImage.color = new Color(0.22f, 0.3f, 42f / 255f, 0.95f);
            _settingsButton = settingsGo.AddComponent<Button>();
            _settingsButton.targetGraphic = settingsImage;
            _settingsButton.transition = Selectable.Transition.SpriteSwap;
            _settingsButton.onClick.AddListener(OnSettingsButtonClicked);
            _settingsButton.interactable = false;
            Text settingsLabel = CreateText("Label", settingsGo.transform, 14, FontStyle.Bold);
            SetTopLeft((RectTransform)settingsLabel.transform, 2f, 0f, 88f, 44f);
            settingsLabel.text = "Settings";
            settingsLabel.alignment = TextAnchor.MiddleCenter;

            // ---- Bottom-centre cluster: framed bars + hand slots ----
            var panelGo = new GameObject(PanelName, typeof(RectTransform));
            panelGo.transform.SetParent(canvasGo.transform, false);
            RectTransform panelRect = (RectTransform)panelGo.transform;
            panelRect.anchorMin = new Vector2(0.5f, 0f);
            panelRect.anchorMax = new Vector2(0.5f, 0f);
            panelRect.pivot = new Vector2(0.5f, 0f);
            // Owner HUD v3: Hand slots stay the lowest row; the three compact bars (190x12) are
            // stacked right above them inside a visible 9-slice panel_wood frame (BarsFrame).
            panelRect.anchoredPosition = new Vector2(0f, 10f);
            panelRect.sizeDelta = new Vector2(440f, 144f);
            Image panelImage = panelGo.AddComponent<Image>();
            panelImage.color = new Color(0f, 0f, 0f, 0.55f);

            // Visible wood frame behind the Stamina/Mana/HP stack (top-left x 110, y 2, 220x62).
            // Restyle turns the legacy black translucent plate into a sliced panel_wood sprite.
            var frameGo = CreateUiObject(BarsFrameName, panelGo.transform);
            SetTopLeft((RectTransform)frameGo.transform, 110f, 2f, 220f, 62f);
            Image frameImage = frameGo.AddComponent<Image>();
            frameImage.color = new Color(0f, 0f, 0f, 0.55f);
            frameImage.raycastTarget = false;

            // Top row: Stamina (gold), 190x12
            UiTheme.AddIcon(panelGo.transform, "StaminaIcon", "icon_stamina", 101f, 8f, 16f);
            _staminaFill = UiTheme.AddBar(panelGo.transform, "StaminaBar", CompactBarX, CompactBarHeightsTopOffset, CompactBarWidth, CompactBarHeight, UiTheme.StaminaTint);
            _staminaText = CreateText(StaminaTextName, panelGo.transform, 10, FontStyle.Bold);
            SetTopLeft((RectTransform)_staminaText.transform, CompactBarX, CompactBarHeightsTopOffset, CompactBarWidth, CompactBarHeight);
            _staminaText.alignment = TextAnchor.MiddleCenter;

            // Middle row: Mana (cyan), 190x12
            UiTheme.AddIcon(panelGo.transform, "ManaIcon", "icon_mana", 101f, 25f, 16f);
            _manaFill = UiTheme.AddBar(panelGo.transform, "ManaBar", CompactBarX, CompactBarHeightsTopOffset + 17f, CompactBarWidth, CompactBarHeight, UiTheme.ManaTint);
            _manaText = CreateText(ManaTextName, panelGo.transform, 10, FontStyle.Bold);
            SetTopLeft((RectTransform)_manaText.transform, CompactBarX, CompactBarHeightsTopOffset + 17f, CompactBarWidth, CompactBarHeight);
            _manaText.alignment = TextAnchor.MiddleCenter;

            // (The compact red HP bar sits in this reserved row at local y=44 (190x12), drawn by
            // CombatHud at the same bottom-centre coordinates: top edge 110 px above the bottom.)

            // Hand: two gray item slots — the lowest row, right under the wood BarsFrame
            // (slot top edge 84 px above the bottom, bottom margin 20 px, 14 px gap to the HP bar).
            var handSlotsGo = CreateUiObject(HandSlotsRootName, panelGo.transform);
            SetTopLeft((RectTransform)handSlotsGo.transform, 0f, 70f, 440f, 64f);
            for (int i = 0; i < 2; i++)
            {
                var slotGo = CreateUiObject(HandSlotPrefix + i, handSlotsGo.transform);
                SetTopLeft((RectTransform)slotGo.transform, 142f + i * 84f, 0f, 72f, 64f);
                Image slotImage = slotGo.AddComponent<Image>();
                slotImage.color = new Color(0.10f, 0.12f, 0.18f, 0.85f);
                _handSlotBackgrounds[i] = slotImage;

                var iconGo = CreateUiObject("Icon", slotGo.transform);
                SetTopLeft((RectTransform)iconGo.transform, 21f, 4f, 30f, 30f);
                Image iconImage = iconGo.AddComponent<Image>();
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                iconImage.enabled = false;
                _handSlotIcons[i] = iconImage;

                Text slotName = CreateText("Name", slotGo.transform, 9, FontStyle.Normal);
                SetTopLeft((RectTransform)slotName.transform, 2f, 36f, 68f, 24f);
                slotName.alignment = TextAnchor.MiddleCenter;
                slotName.horizontalOverflow = HorizontalWrapMode.Wrap;
                _handSlotNames[i] = slotName;
            }

            Image handIcon = UiTheme.AddIcon(panelGo.transform, "HandIcon", "icon_bag", 110f, 153f, 16f);
            _handText = CreateText(HandTextName, panelGo.transform, 13, FontStyle.Normal);
            SetTopLeft((RectTransform)_handText.transform, 10f, 151f, 420f, 20f);
            _handText.alignment = TextAnchor.MiddleCenter;

            // Secondary footer rows (weight / potions / hint). Owner feedback (HUD v2): these are
            // hidden on the HUD so only the 3 bars + 2 hand slots remain — the same data lives in
            // the Inventory window. The objects are kept (hidden) for the existing tests/contract.
            Image weightIcon = UiTheme.AddIcon(panelGo.transform, "WeightIcon", "icon_weight", 88f, 175f, 16f);
            _weightText = CreateText(WeightTextName, panelGo.transform, 12, FontStyle.Normal);
            SetTopLeft((RectTransform)_weightText.transform, 108f, 173f, 122f, 20f);
            _weightText.alignment = TextAnchor.MiddleLeft;
            _weightFill = UiTheme.AddBar(panelGo.transform, "WeightBar", 234f, 179f, 54f, 8f, UiTheme.WeightTint);
            GameObject weightBarGo = _weightFill != null ? _weightFill.transform.parent.gameObject : null;

            Image potionIcon = UiTheme.AddIcon(panelGo.transform, "PotionIcon", "icon_potion", 298f, 175f, 16f);
            _potionText = CreateText(PotionTextName, panelGo.transform, 12, FontStyle.Normal);
            SetTopLeft((RectTransform)_potionText.transform, 318f, 173f, 112f, 20f);
            _potionText.alignment = TextAnchor.MiddleLeft;

            _hintText = CreateText(HintTextName, panelGo.transform, 11, FontStyle.Normal);
            SetTopLeft((RectTransform)_hintText.transform, 8f, 198f, 424f, 22f);
            _hintText.alignment = TextAnchor.MiddleCenter;
            _hintText.horizontalOverflow = HorizontalWrapMode.Overflow;

            // Hide the footer texts/icons so nothing stretches below the hand slots.
            if (weightIcon != null) weightIcon.gameObject.SetActive(false);
            if (weightBarGo != null) weightBarGo.SetActive(false);
            if (potionIcon != null) potionIcon.gameObject.SetActive(false);
            if (handIcon != null) handIcon.gameObject.SetActive(false);
            _weightText.gameObject.SetActive(false);
            _potionText.gameObject.SetActive(false);
            _handText.gameObject.SetActive(false);
            _hintText.gameObject.SetActive(false);

            // Prompt: a little above the compact bottom cluster (above the combat state line too).
            _promptPanel = new GameObject(PromptPanelName, typeof(RectTransform));
            _promptPanel.transform.SetParent(canvasGo.transform, false);
            SetBottomCenter((RectTransform)_promptPanel.transform, 190f, 560f, 36f);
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

            UiTheme.Restyle(canvasGo.transform);
            // Owner HUD feedback: no brown wood frame around the bottom cluster — the bars, hand
            // slots and small footer float directly over the game. The themed sprite token stays
            // assigned on the image (tests/contract) but the plate is fully transparent.
            panelImage.color = new Color(1f, 1f, 1f, 0f);
        }

        private static void SetBar(Image fill, float value, float max)
        {
            if (fill != null)
            {
                fill.fillAmount = max > 0.0001f ? Mathf.Clamp01(value / max) : 0f;
            }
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
