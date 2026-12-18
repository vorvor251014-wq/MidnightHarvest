using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Local-only Inventory window (open/close with Tab, Esc or Close; click the HUD bag/"Tab"
    /// button too). Layout follows the owner sketch:
    ///   left  = Character panel (large framed preview of the player's BodyVisual) + the two Hand
    ///           slots. The inventory system has one selected "hand" item (cycled with Q), so
    ///           HandSlot_Left = the selected/held item and HandSlot_Right = the next item in the
    ///           [Q] cycle order (Empty when there is none);
    ///   right = big "Inventory" heading (Midnight Harvest Display font), a 4x4 grid of 16 themed
    ///           storage slots (icon + name + quantity/weight) and the big Weight line below it,
    ///           plus Mana/Stamina/Bag summary, potions/relics/monster parts/team farm stocks and
    ///           the Use/Drink/Drop/Close buttons.
    ///
    /// While open it unlocks the cursor and blocks player movement/look input (same pattern as
    /// ShopWindow). Use / Drink / Drop call the existing server-authoritative owner intents; a
    /// gear slot can also be dragged out of the panel to drop that item (RequestDropItem).
    /// </summary>
    public sealed class InventoryWindow : MonoBehaviour
    {
        public const string CanvasName = "InventoryCanvas";
        public const string PanelName = "InventoryPanel";
        public const string TitleTextName = "InventoryTitleText";
        public const string WeightTextName = "InventoryWeightText";
        public const string WeightBarName = "InventoryWeightBar";
        public const string BagTextName = "InventoryBagText";
        public const string ManaTextName = "InventoryManaText";
        public const string StaminaTextName = "InventoryStaminaText";
        public const string EconomyTextName = "InventoryEconomyText";
        public const string GearHeaderName = "InventoryGearHeader";
        public const string HandTextName = "InventoryHandText";
        public const string GearGridName = "InventoryGearGrid";
        public const string EmptyGearTextName = "InventoryEmptyGearText";
        public const string PotionTextName = "InventoryPotionText";
        public const string RelicsTextName = "InventoryRelicsText";
        public const string PartsTextName = "InventoryPartsText";
        public const string FarmTextName = "InventoryFarmText";
        public const string UseButtonName = "InventoryUseButton";
        public const string DrinkButtonName = "InventoryDrinkButton";
        public const string DropButtonName = "InventoryDropButton";
        public const string DragHintName = "InventoryDragHint";
        public const string CloseButtonName = "InventoryCloseButton";
        public const string HintTextName = "InventoryHintText";
        public const string CharacterPanelName = "InventoryCharacterPanel";
        public const string PortraitRawName = "PortraitPreview";
        public const string PortraitFallbackName = "PortraitFallback";
        public const string HandSlotLeftName = "HandSlot_Left";
        public const string HandSlotRightName = "HandSlot_Right";

        public const int GearColumns = 4;
        public const int GearRows = 4;
        public const int GearSlotCount = GearColumns * GearRows;
        public const string TitleText = "Inventory";
        public const string HintText =
            "Left Click (LMB) uses the selected item — F also works. Keys 1 / 2 pick the left / right Hand item. Drag an item out to drop it (release inside cancels). [Tab] or [Esc] closes.";
        public const string DragHintText = "Drag out an item\nto drop it";

        private const int PreviewLayer = 30;
        private static readonly Vector3 PreviewOrigin = new Vector3(2000f, 200f, 2000f);

        private sealed class GearSlotWidgets
        {
            public GameObject Go;
            public Image Background;
            public Image Icon;
            public Text Name;
            public Text Details;
        }

        private sealed class GearStack
        {
            public ItemDefinition Item;
            public int Count;
            public int RawIndex;
            public bool IsGear;
            public string Name;
            public string IconName;
            public string Details;
        }

        private Font _font;
        private Canvas _canvas;
        private GameObject _panel;
        private GameObject _gearGrid;
        private Text _titleText;
        private Text _weightText;
        private Image _weightFill;
        private Text _bagText;
        private Text _manaText;
        private Text _staminaText;
        private Text _economyText;
        private Text _emptyGearText;
        private Text _handText;
        private Text _potionText;
        private Text _relicsText;
        private Text _partsText;
        private Text _farmText;
        private Text _hintText;
        private Button _useButton;
        private Button _drinkButton;
        private Button _closeButton;
        private readonly List<GearSlotWidgets> _slots = new List<GearSlotWidgets>();
        private readonly List<GearStack> _gearBuffer = new List<GearStack>();
        private int _filledSlots;
        private int _gearSlotCount;
        private int _lootSlotCount;

        // Character panel + hand slots
        private RawImage _portraitRaw;
        private GameObject _portraitFallback;
        private readonly Image[] _handBackgrounds = new Image[2];
        private readonly Image[] _handIcons = new Image[2];
        private readonly Text[] _handNames = new Text[2];
        private GameObject _previewModel;
        private Camera _previewCamera;
        private RenderTexture _previewTexture;

        // Drag-out
        private int _dragSlotIndex = -1;
        private RectTransform _dragGhost;

        private InputAction _toggleAction;
        private InputAction _closeAction;
        private PlayerInventory _inventory;
        private FirstPersonController _fpc;
        private bool _open;
        private bool _restorePending;

        /// <summary>The live Inventory window, if one has been created in this session.</summary>
        public static InventoryWindow Instance { get; private set; }

        public bool IsOpen => _open;

        public PlayerInventory BoundInventory => _inventory;

        /// <summary>Number of gear slots currently showing an item (draggable / selectable gear only).</summary>
        public int VisibleGearSlotCount => _gearSlotCount;

        /// <summary>Number of dungeon-loot slots (relics + monster parts) shown in the grid.</summary>
        public int VisibleLootSlotCount => _lootSlotCount;

        /// <summary>Total number of filled storage slots (gear + dungeon loot).</summary>
        public int VisibleSlotCount => _filledSlots;

        /// <summary>Finds the scene's inventory window or creates one on demand.</summary>
        public static InventoryWindow Ensure()
        {
            if (Instance != null)
            {
                return Instance;
            }

            InventoryWindow existing = FindFirstObjectByType<InventoryWindow>(FindObjectsInactive.Include);
            if (existing != null)
            {
                return existing;
            }

            var go = new GameObject("InventoryWindow");
            return go.AddComponent<InventoryWindow>();
        }

        /// <summary>
        /// Money / tax due / special money shown in the Inventory header (the HUD panels were
        /// removed per owner feedback). Reads the team's replicated EconomyManager.
        /// </summary>
        public static string DescribeEconomy(PlayerInventory inventory)
        {
            EconomyManager economy = FindEconomyFor(inventory);
            if (economy == null || !economy.IsSpawned)
            {
                return "Money: —   |   Tax due: —   |   Special: —";
            }

            int due = EconomyRules.TotalObligation(economy.CurrentTax, economy.RoundPaid, economy.Debt);
            return string.Format(CultureInfo.InvariantCulture,
                "Money: {0}   |   Tax due: {1} (due Day {2})   |   Special: {3}",
                economy.Money, Mathf.Max(0, due), economy.DueDay, economy.SpecialMoney);
        }

        private static EconomyManager FindEconomyFor(PlayerInventory inventory)
        {
            if (inventory == null)
            {
                return null;
            }

            NetworkManager nm = inventory.NetworkManager;
            EconomyManager fallback = null;
            foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
            {
                if (candidate == null || !candidate.IsSpawned) continue;
                if (nm == null || candidate.NetworkManager == nm)
                {
                    return candidate;
                }

                if (fallback == null) fallback = candidate;
            }

            return fallback;
        }

        // ---- formatting helpers (public so tests and other UI can reuse the exact strings) ----

        public static string FormatBagLine(int bagLevel, float capacity)
        {
            return string.Format(CultureInfo.InvariantCulture, "Bag Lv {0}  |  Capacity {1:0.0}", Mathf.Max(0, bagLevel), capacity);
        }

        public static string FormatPotionsLine(int potions)
        {
            if (potions <= 0)
            {
                return "Mana Potions: none";
            }

            return string.Format(CultureInfo.InvariantCulture, "Mana Potions: x{0}  ({1:0.0} kg)", potions, potions * ItemRules.ManaPotionWeight);
        }

        public static string FormatGearDetails(int count, float weight)
        {
            return string.Format(CultureInfo.InvariantCulture, "x{0}  |  {1:0.0} kg", Mathf.Max(1, count), weight);
        }

        public const string RelicSlotIcon = "icon_special";

        /// <summary>Icon token for a dungeon monster-part stack shown in the storage grid.</summary>
        public static string PartIconFor(MonsterPartKind kind)
        {
            switch (kind)
            {
                case MonsterPartKind.ManaSlimeGel:
                    return "icon_mana";
                case MonsterPartKind.WaterCrabShell:
                    return "icon_hp";
                case MonsterPartKind.StormFeather:
                case MonsterPartKind.WardenCrownShard:
                    return "icon_special";
                default:
                    return "icon_bag";
            }
        }

        public static string RelicSlotName(int floor)
        {
            return string.Format(CultureInfo.InvariantCulture, "Relic Floor {0}", floor);
        }

        public static string FormatRelicSlotDetails(int count, int floor)
        {
            return string.Format(CultureInfo.InvariantCulture, "x{0}  |  +{1} special", Mathf.Max(1, count), DungeonRules.RelicSellValue(floor) * Mathf.Max(1, count));
        }

        public static string FormatPartSlotDetails(int count, MonsterPartKind kind)
        {
            return string.Format(CultureInfo.InvariantCulture, "x{0}  |  {1:0.0} kg", Mathf.Max(1, count), MonsterRules.PartWeight(kind) * Mathf.Max(1, count));
        }

        /// <summary>Maps a gear item to one of the existing Resources/UI icon_* tokens.</summary>
        public static string IconFor(ItemDefinition item)
        {
            if (item == null)
            {
                return "icon_bag";
            }

            switch (item.Id)
            {
                case "water_sprayer":
                    return "icon_seeds";
                case "storm_staff":
                    return "icon_special";
                case "mana_root_ring":
                    return "icon_mana";
                case "slime_gel_charm":
                    return "icon_potion";
                case "storm_feather_charm":
                    return "icon_special";
                case "water_crab_charm":
                    return "icon_hp";
                default:
                    return item.Type == ItemType.Passive ? "icon_mana" : "icon_bag";
            }
        }

        public static string DescribeRelics(PlayerInventory inventory)
        {
            if (inventory == null || inventory.RelicCount <= 0)
            {
                return "Relics: none";
            }

            var order = new List<int>();
            var counts = new Dictionary<int, int>();
            for (int i = 0; i < inventory.RelicCount; i++)
            {
                int floor = inventory.GetRelicFloor(i);
                if (!counts.ContainsKey(floor))
                {
                    counts[floor] = 0;
                    order.Add(floor);
                }

                counts[floor]++;
            }

            var sb = new StringBuilder();
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "Relics ({0}) — {1:0.0} kg, value {2} special\n", inventory.RelicCount, inventory.RelicWeight, inventory.RelicValue);
            for (int i = 0; i < order.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                int floor = order[i];
                sb.AppendFormat(CultureInfo.InvariantCulture, "Relic Floor {0} x{1} (+{2} special)", floor, counts[floor], DungeonRules.RelicSellValue(floor));
            }

            return sb.ToString();
        }

        public static string DescribeParts(PlayerInventory inventory)
        {
            if (inventory == null || inventory.PartStackCount <= 0)
            {
                return "Monster Parts: none";
            }

            var sb = new StringBuilder();
            sb.AppendFormat(CultureInfo.InvariantCulture,
                "Monster Parts ({0}) — {1:0.0} kg\n", inventory.MonsterPartCount, inventory.MonsterPartsWeight);
            int written = 0;
            for (int i = 0; i < inventory.PartStackCount; i++)
            {
                int count = inventory.GetPartCount(i);
                if (count <= 0) continue;
                MonsterPartKind kind = inventory.GetPartKind(i);
                string displayName = MonsterRules.PartDisplayName(kind);
                if (string.IsNullOrEmpty(displayName)) displayName = kind.ToString();
                if (written > 0) sb.Append(", ");
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0} x{1} ({2:0.0} kg)", displayName, count, MonsterRules.PartWeight(kind) * count);
                written++;
            }

            if (written == 0)
            {
                return "Monster Parts: none";
            }

            return sb.ToString();
        }

        /// <summary>Team farm stocks shown in the inventory (the FarmManager owns rice/seeds/fertilizer, not PlayerInventory).</summary>
        public static string DescribeFarm(PlayerInventory inventory)
        {
            FarmManager farm = FindFarmFor(inventory);
            if (farm == null || !farm.IsSpawned)
            {
                return "Farm stocks (team): unavailable";
            }

            return string.Format(CultureInfo.InvariantCulture,
                "Farm stocks (team)\nRice: {0}   Seeds: {1}   Fertilizer: {2}", farm.RiceStock, farm.SeedStock, farm.FertilizerStock);
        }

        private static FarmManager FindFarmFor(PlayerInventory inventory)
        {
            if (inventory == null)
            {
                return null;
            }

            FarmManager bound = inventory.BoundFarm;
            if (bound != null && bound.IsSpawned)
            {
                return bound;
            }

            NetworkManager nm = inventory.NetworkManager;
            foreach (FarmManager candidate in FindObjectsByType<FarmManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsSpawned && (nm == null || candidate.NetworkManager == nm))
                {
                    return candidate;
                }
            }

            return null;
        }

        // ---- public control ----

        public void Toggle(PlayerInventory inventory)
        {
            if (_open)
            {
                Close();
                return;
            }

            if (inventory != null)
            {
                Open(inventory);
            }
        }

        public void Open(PlayerInventory inventory)
        {
            if (inventory == null || _panel == null)
            {
                return;
            }

            _inventory = inventory;
            _fpc = LocalFpcOf(inventory);
            _open = true;
            if (_fpc != null)
            {
                _fpc.SetInputBlocked(true);
                _fpc.UnlockCursor();
            }

            if (!_panel.activeSelf)
            {
                _panel.SetActive(true);
            }

            BuildPortraitPreview();
            RefreshNow();
            Sfx.Play2D(SfxId.UiClick);
        }

        public void Close()
        {
            if (!_open)
            {
                return;
            }

            _open = false;
            _inventory = null;
            CancelSlotDrag();
            ReleasePortraitPreview();
            if (_panel != null && _panel.activeSelf)
            {
                _panel.SetActive(false);
            }

            if (_fpc != null)
            {
                // When Esc closes the window, keep input blocked for the rest of this frame so the
                // FirstPersonController does not also read Esc as its own "unlock cursor" action;
                // input is restored on the next Update.
                RestoreInput(defer: _closeAction != null && _closeAction.WasPressedThisFrame() && isActiveAndEnabled);
            }
            else
            {
                _fpc = null;
            }

            Sfx.Play2D(SfxId.UiBack);
        }

        private void RestoreInput(bool defer)
        {
            if (_fpc == null)
            {
                _restorePending = false;
                return;
            }

            if (defer)
            {
                _restorePending = true;
                return;
            }

            _restorePending = false;
            FirstPersonController fpc = _fpc;
            _fpc = null;
            fpc.SetInputBlocked(false);
            fpc.LockCursor();
        }

        /// <summary>Clicks the Close button (same path as the UI button).</summary>
        public void ClickClose()
        {
            Close();
        }

        /// <summary>Clicks Use: sends the same owner intent as pressing F (server validates and applies).</summary>
        public void ClickUse()
        {
            if (!_open || _inventory == null || !_inventory.IsSpawned) return;
            if (ItemRules.CheckUseActive(_inventory.SelectedItem, _inventory.Mana) != ItemActionResult.Ok) return;
            Sfx.Play2D(SfxId.UiClick);
            _inventory.RequestUseSelected();
        }

        /// <summary>Clicks Drink: sends the same owner intent as pressing G.</summary>
        public void ClickDrink()
        {
            if (!_open || _inventory == null || !_inventory.IsSpawned) return;
            if (ItemRules.CheckPotionUse(_inventory.ManaPotions, _inventory.Mana, _inventory.MaxMana) != ItemActionResult.Ok) return;
            Sfx.Play2D(SfxId.UiClick);
            _inventory.RequestUseManaPotion();
        }

        /// <summary>Clicks Drop: sends the same owner intent as pressing T.</summary>
        public void ClickDrop()
        {
            if (!_open || _inventory == null || !_inventory.IsSpawned) return;
            if (_inventory.SelectedItem == null) return;
            Sfx.Play2D(SfxId.UiClick);
            _inventory.RequestDropSelected();
        }

        // ---- slot click selection ----

        /// <summary>Clicking a filled gear slot selects that item as the held hand item (server-authoritative).</summary>
        public void ClickSlot(int slotIndex)
        {
            if (!_open || _inventory == null || !_inventory.IsSpawned) return;
            if (slotIndex < 0 || slotIndex >= _gearBuffer.Count) return;
            GearStack entry = _gearBuffer[slotIndex];
            if (entry == null || !entry.IsGear) return;
            int rawIndex = entry.RawIndex;
            if (rawIndex < 0 || rawIndex >= _inventory.ItemCount) return;
            Sfx.Play2D(SfxId.UiClick);
            _inventory.RequestSelectItem(rawIndex);
        }

        // ---- drag-out drop ----

        public void BeginSlotDrag(int slotIndex, PointerEventData eventData)
        {
            if (!_open || _inventory == null || !_inventory.IsSpawned) return;
            if (slotIndex < 0 || slotIndex >= _gearBuffer.Count) return;
            GearStack entry = _gearBuffer[slotIndex];
            if (entry == null || !entry.IsGear) return;
            _dragSlotIndex = slotIndex;
            ShowDragGhost(entry.Item, eventData);
        }

        public void UpdateSlotDrag(PointerEventData eventData)
        {
            if (_dragSlotIndex < 0 || _dragGhost == null || _canvas == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)_canvas.transform, eventData.position, eventData.pressEventCamera, out Vector2 local))
            {
                _dragGhost.anchoredPosition = local;
            }
        }

        public void EndSlotDrag(PointerEventData eventData)
        {
            int slotIndex = _dragSlotIndex;
            bool dragging = slotIndex >= 0 && _panel != null;
            bool outside = dragging && eventData != null
                && !RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_panel.transform, eventData.position, eventData.pressEventCamera);
            CancelSlotDrag();
            if (!dragging || !outside || _inventory == null || !_inventory.IsSpawned)
            {
                return;
            }

            if (slotIndex >= _gearBuffer.Count) return;
            GearStack entry = _gearBuffer[slotIndex];
            if (entry == null || !entry.IsGear) return;
            int rawIndex = entry.RawIndex;
            Sfx.Play2D(SfxId.UiBack);
            _inventory.RequestDropItem(rawIndex);
        }

        private void ShowDragGhost(ItemDefinition item, PointerEventData eventData)
        {
            if (_canvas == null) return;
            if (_dragGhost == null)
            {
                var go = new GameObject("InventoryDragGhost", typeof(RectTransform));
                go.transform.SetParent(_canvas.transform, false);
                Image img = go.AddComponent<Image>();
                img.raycastTarget = false;
                img.preserveAspect = true;
                RectTransform rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(52f, 52f);
                _dragGhost = rt;
            }

            Image ghostImage = _dragGhost.GetComponent<Image>();
            ghostImage.sprite = UiTheme.Sprite(IconFor(item));
            ghostImage.color = new Color(1f, 1f, 1f, 0.9f);
            ghostImage.enabled = ghostImage.sprite != null;
            _dragGhost.gameObject.SetActive(true);
            _dragGhost.SetAsLastSibling();
            if (eventData != null)
            {
                UpdateSlotDrag(eventData);
            }
        }

        private void CancelSlotDrag()
        {
            _dragSlotIndex = -1;
            if (_dragGhost != null)
            {
                _dragGhost.gameObject.SetActive(false);
            }
        }

        // ---- character portrait preview ----

        private void BuildPortraitPreview()
        {
            ReleasePortraitPreview();
            Transform source = _inventory != null ? _inventory.transform.Find("BodyVisual") : null;
            if (source == null || _portraitRaw == null)
            {
                ShowPortraitFallback();
                return;
            }

            try
            {
                _previewModel = Instantiate(source.gameObject);
                _previewModel.name = "InventoryPortraitModel";
                _previewModel.transform.position = PreviewOrigin;
                _previewModel.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                _previewModel.transform.localScale = source.lossyScale;
                _previewModel.SetActive(true);
                foreach (MonoBehaviour behaviour in _previewModel.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour != null) behaviour.enabled = false;
                }

                SetLayerRecursive(_previewModel, PreviewLayer);
                Renderer[] renderers = _previewModel.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    ReleasePortraitPreview();
                    ShowPortraitFallback();
                    return;
                }

                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].enabled = true;
                }

                _previewTexture = new RenderTexture(256, 208, 16, RenderTextureFormat.ARGB32) { name = "InventoryPortraitRT" };
                _previewTexture.Create();

                var camGo = new GameObject("InventoryPortraitCamera");
                camGo.transform.SetParent(transform, false);
                camGo.transform.position = PreviewOrigin + new Vector3(0f, 0.95f, -3.45f);
                camGo.transform.rotation = Quaternion.identity;
                _previewCamera = camGo.AddComponent<Camera>();
                _previewCamera.cullingMask = 1 << PreviewLayer;
                _previewCamera.clearFlags = CameraClearFlags.SolidColor;
                _previewCamera.backgroundColor = new Color(0.11f, 0.085f, 0.07f, 1f);
                _previewCamera.fieldOfView = 30f;
                _previewCamera.nearClipPlane = 0.1f;
                _previewCamera.farClipPlane = 30f;
                _previewCamera.depth = -10f;
                _previewCamera.targetTexture = _previewTexture;

                _portraitRaw.texture = _previewTexture;
                _portraitRaw.enabled = true;
                if (_portraitFallback != null) _portraitFallback.SetActive(false);
            }
            catch (Exception)
            {
                ReleasePortraitPreview();
                ShowPortraitFallback();
            }
        }

        private void ShowPortraitFallback()
        {
            if (_portraitRaw != null)
            {
                _portraitRaw.texture = null;
                _portraitRaw.enabled = false;
            }

            if (_portraitFallback != null)
            {
                _portraitFallback.SetActive(true);
            }
        }

        private void ReleasePortraitPreview()
        {
            if (_previewCamera != null)
            {
                _previewCamera.targetTexture = null;
                Destroy(_previewCamera.gameObject);
                _previewCamera = null;
            }

            if (_previewTexture != null)
            {
                _previewTexture.Release();
                Destroy(_previewTexture);
                _previewTexture = null;
            }

            if (_previewModel != null)
            {
                Destroy(_previewModel);
                _previewModel = null;
            }

            if (_portraitRaw != null)
            {
                _portraitRaw.texture = null;
                _portraitRaw.enabled = false;
            }

            if (_portraitFallback != null)
            {
                _portraitFallback.SetActive(true);
            }
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            Transform t = go.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursive(t.GetChild(i).gameObject, layer);
            }
        }

        // ---- lifecycle ----

        private void Awake()
        {
            Instance = this;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _toggleAction = new InputAction("InventoryToggle", InputActionType.Button, "<Keyboard>/tab");
            _closeAction = new InputAction("InventoryClose", InputActionType.Button, "<Keyboard>/escape");
            BuildUi();
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void OnEnable()
        {
            if (_toggleAction != null) _toggleAction.Enable();
            if (_closeAction != null) _closeAction.Enable();
        }

        private void OnDisable()
        {
            if (_open)
            {
                Close();
            }

            CancelSlotDrag();
            ReleasePortraitPreview();

            if (_restorePending)
            {
                RestoreInput(false);
            }

            if (_toggleAction != null) _toggleAction.Disable();
            if (_closeAction != null) _closeAction.Disable();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }

            CancelSlotDrag();
            ReleasePortraitPreview();

            if (_toggleAction != null)
            {
                _toggleAction.Dispose();
                _toggleAction = null;
            }

            if (_closeAction != null)
            {
                _closeAction.Dispose();
                _closeAction = null;
            }
        }

        private void Update()
        {
            if (_restorePending)
            {
                RestoreInput(false);
            }

            if (_toggleAction != null && _toggleAction.WasPressedThisFrame())
            {
                if (_open)
                {
                    Close();
                    return;
                }

                TryOpenFromTab();
                return;
            }

            if (!_open)
            {
                return;
            }

            if (_closeAction != null && _closeAction.WasPressedThisFrame())
            {
                Close();
                return;
            }

            if (_inventory == null || !_inventory.IsSpawned)
            {
                Close();
                return;
            }

            RefreshNow();
        }

        private void TryOpenFromTab()
        {
            // Another modal owns the screen: do not stack the inventory on top of a shop.
            if (AnyShopWindowOpen())
            {
                return;
            }

            PlayerInventory local = ResolveLocalInventory();
            if (local == null)
            {
                return;
            }

            FirstPersonController fpc = LocalFpcOf(local);
            if (fpc != null && (!fpc.IsCursorLocked || fpc.IsInputBlocked))
            {
                // Lobby / settings / another overlay currently owns the cursor and input.
                return;
            }

            Open(local);
        }

        private static bool AnyShopWindowOpen()
        {
            foreach (ShopWindow window in FindObjectsByType<ShopWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (window != null && window.IsOpen)
                {
                    return true;
                }
            }

            return false;
        }

        private static PlayerInventory ResolveLocalInventory()
        {
            NetworkManager singleton = NetworkManager.Singleton;
            PlayerInventory fallback = null;
            foreach (PlayerInventory candidate in FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                if (candidate == null || !candidate.IsSpawned || !candidate.IsOwner)
                {
                    continue;
                }

                if (singleton != null && candidate.NetworkManager == singleton)
                {
                    return candidate;
                }

                if (fallback == null)
                {
                    fallback = candidate;
                }
            }

            return fallback;
        }

        private static FirstPersonController LocalFpcOf(PlayerInventory inventory)
        {
            return inventory != null ? inventory.GetComponent<FirstPersonController>() : null;
        }

        // ---- UI refresh ----

        private void RefreshNow()
        {
            if (_inventory == null || !_inventory.IsSpawned || _weightText == null)
            {
                return;
            }

            PlayerInventory inv = _inventory;
            float capacity = inv.Capacity;
            _weightText.text = ItemRules.FormatWeightLine(inv.Weight, capacity);
            _bagText.text = FormatBagLine(inv.BagLevel, capacity);
            _manaText.text = ItemRules.FormatManaLine(inv.Mana, inv.MaxMana);
            _staminaText.text = ItemRules.FormatStaminaLine(inv.Stamina, inv.MaxStamina);
            if (_weightFill != null)
            {
                _weightFill.fillAmount = capacity > 0.0001f ? Mathf.Clamp01(inv.Weight / capacity) : 0f;
            }

            ItemDefinition selected = inv.SelectedItem;
            BuildGearStacks(inv);
            _filledSlots = Mathf.Min(_gearBuffer.Count, _slots.Count);
            _gearSlotCount = 0;
            _lootSlotCount = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                GearSlotWidgets slot = _slots[i];
                bool filled = i < _gearBuffer.Count;
                if (!filled)
                {
                    if (slot.Icon.enabled) slot.Icon.enabled = false;
                    if (slot.Name.text.Length > 0) slot.Name.text = string.Empty;
                    if (slot.Details.text.Length > 0) slot.Details.text = string.Empty;
                    if (slot.Background.color != Color.white) slot.Background.color = Color.white;
                    continue;
                }

                GearStack stack = _gearBuffer[i];
                if (stack.IsGear)
                {
                    _gearSlotCount++;
                }
                else
                {
                    _lootSlotCount++;
                }

                slot.Name.text = stack.Name ?? string.Empty;
                slot.Details.text = stack.Details ?? string.Empty;
                Sprite icon = UiTheme.Sprite(stack.IconName);
                slot.Icon.sprite = icon;
                slot.Icon.enabled = icon != null;
                ItemDefinition item = stack.Item;
                bool isSelected = stack.IsGear && selected != null && item != null && item.Id == selected.Id;
                slot.Background.color = isSelected ? new Color(1f, 0.86f, 0.5f, 1f) : Color.white;
            }

            if (_emptyGearText != null)
            {
                bool empty = _gearBuffer.Count == 0;
                if (_emptyGearText.gameObject.activeSelf != empty)
                {
                    _emptyGearText.gameObject.SetActive(empty);
                }
            }

            _potionText.text = FormatPotionsLine(inv.ManaPotions);
            _relicsText.text = DescribeRelics(inv);
            _partsText.text = DescribeParts(inv);
            _farmText.text = DescribeFarm(inv);
            if (_economyText != null)
            {
                _economyText.text = DescribeEconomy(inv);
            }

            // Hand slots: the inventory has one selected hand item (cycled with Q). Left = selected
            // item, Right = the next item in [Q] cycle order (Empty when only one / none).
            ItemDefinition next = null;
            if (inv.ItemCount > 1 && inv.SelectedIndex >= 0)
            {
                int nextIndex = (inv.SelectedIndex + 1) % inv.ItemCount;
                next = inv.GetItem(nextIndex);
                if (next != null && selected != null && next.Id == selected.Id) next = null;
            }

            SetHandSlot(0, selected, selected != null);
            SetHandSlot(1, next, false);
            if (_handText != null)
            {
                _handText.text = selected == null ? "Hand: " + ItemRules.NoHandText : "Selected: " + selected.DisplayName;
            }

            if (_useButton != null)
            {
                _useButton.interactable = ItemRules.CheckUseActive(selected, inv.Mana) == ItemActionResult.Ok;
            }

            if (_drinkButton != null)
            {
                _drinkButton.interactable = ItemRules.CheckPotionUse(inv.ManaPotions, inv.Mana, inv.MaxMana) == ItemActionResult.Ok;
            }
        }

        private void SetHandSlot(int index, ItemDefinition item, bool selected)
        {
            if (index < 0 || index >= _handIcons.Length) return;
            Image background = _handBackgrounds[index];
            Image icon = _handIcons[index];
            Text label = _handNames[index];
            if (background != null)
            {
                background.color = selected ? new Color(1f, 0.90f, 0.66f, 1f) : Color.white;
            }

            if (icon != null)
            {
                Sprite sprite = item != null ? UiTheme.Sprite(IconFor(item)) : null;
                icon.sprite = sprite;
                icon.enabled = sprite != null;
            }

            if (label != null)
            {
                label.text = item != null ? item.DisplayName : "Empty";
            }
        }

        private void BuildGearStacks(PlayerInventory inv)
        {
            _gearBuffer.Clear();
            int itemCount = inv.ItemCount;
            for (int i = 0; i < itemCount; i++)
            {
                ItemDefinition item = inv.GetItem(i);
                if (item == null) continue;
                bool merged = false;
                for (int s = 0; s < _gearBuffer.Count; s++)
                {
                    if (_gearBuffer[s].IsGear && _gearBuffer[s].Item != null && _gearBuffer[s].Item.Id == item.Id)
                    {
                        _gearBuffer[s].Count++;
                        _gearBuffer[s].Details = FormatGearDetails(_gearBuffer[s].Count, item.Weight * _gearBuffer[s].Count);
                        merged = true;
                        break;
                    }
                }

                if (!merged)
                {
                    string displayName = string.IsNullOrEmpty(item.DisplayName) ? item.Id : item.DisplayName;
                    _gearBuffer.Add(new GearStack
                    {
                        Item = item,
                        Count = 1,
                        RawIndex = i,
                        IsGear = true,
                        Name = displayName,
                        IconName = IconFor(item),
                        Details = FormatGearDetails(1, item.Weight),
                    });
                }
            }

            // Owner feedback: dungeon loot (relics + monster parts) is shown as real storage
            // slots with icon + count, not only as summary text. Relics are grouped per floor
            // (icon_special, "+N special" resale value); monster parts are grouped per kind.
            var relicOrder = new List<int>();
            var relicCounts = new Dictionary<int, int>();
            for (int i = 0; i < inv.RelicCount; i++)
            {
                int floor = inv.GetRelicFloor(i);
                if (!relicCounts.ContainsKey(floor))
                {
                    relicCounts[floor] = 0;
                    relicOrder.Add(floor);
                }

                relicCounts[floor]++;
            }

            for (int i = 0; i < relicOrder.Count; i++)
            {
                int floor = relicOrder[i];
                int count = relicCounts[floor];
                _gearBuffer.Add(new GearStack
                {
                    Item = null,
                    Count = count,
                    RawIndex = -1,
                    IsGear = false,
                    Name = RelicSlotName(floor),
                    IconName = RelicSlotIcon,
                    Details = FormatRelicSlotDetails(count, floor),
                });
            }

            for (int i = 0; i < inv.PartStackCount; i++)
            {
                int count = inv.GetPartCount(i);
                if (count <= 0) continue;
                MonsterPartKind kind = inv.GetPartKind(i);
                string displayName = MonsterRules.PartDisplayName(kind);
                if (string.IsNullOrEmpty(displayName)) displayName = kind.ToString();
                _gearBuffer.Add(new GearStack
                {
                    Item = null,
                    Count = count,
                    RawIndex = -1,
                    IsGear = false,
                    Name = displayName,
                    IconName = PartIconFor(kind),
                    Details = FormatPartSlotDetails(count, kind),
                });
            }
        }

        // ---- UI construction ----

        private void BuildUi()
        {
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 25;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(960f, 540f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystemGo = new GameObject("InventoryEventSystem");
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
            panelRect.sizeDelta = new Vector2(904f, 500f);
            Image panelImage = _panel.AddComponent<Image>();
            panelImage.color = new Color(0.05f, 0.06f, 0.11f, 0.94f);

            BuildCharacterPanel();
            BuildRightColumn();

            UiTheme.Restyle(canvasGo.transform);
            UiTheme.ApplyDisplayFont(_titleText, 40f, 1.5f);
        }

        private void BuildCharacterPanel()
        {
            GameObject character = CreateUiObject(CharacterPanelName, _panel.transform);
            SetTopLeft((RectTransform)character.transform, 20f, 14f, 288f, 498f);
            Image characterImage = character.AddComponent<Image>();
            characterImage.color = new Color(0.10f, 0.12f, 0.18f, 0.85f);

            Text header = CreateText("CharacterHeader", character.transform, "Character", 14, FontStyle.Bold);
            SetTopLeft((RectTransform)header.transform, 16f, 8f, 160f, 20f);
            header.alignment = TextAnchor.MiddleLeft;

            // Large framed preview of the player's own BodyVisual (rendered by a preview camera
            // into a RenderTexture on a dedicated layer); falls back to a bag icon if no model.
            var frameGo = CreateUiObject("PortraitFrame", character.transform);
            SetTopLeft((RectTransform)frameGo.transform, 24f, 30f, 240f, 206f);
            Image frameImage = frameGo.AddComponent<Image>();
            frameImage.color = new Color(0.10f, 0.12f, 0.18f, 0.85f);
            frameImage.raycastTarget = false;

            var rawGo = CreateUiObject(PortraitRawName, frameGo.transform);
            StretchFull((RectTransform)rawGo.transform, 4f, 4f);
            _portraitRaw = rawGo.AddComponent<RawImage>();
            _portraitRaw.raycastTarget = false;
            _portraitRaw.enabled = false;

            var fallbackGo = CreateUiObject(PortraitFallbackName, frameGo.transform);
            StretchFull((RectTransform)fallbackGo.transform, 24f, 24f);
            Image fallbackImage = fallbackGo.AddComponent<Image>();
            fallbackImage.sprite = UiTheme.Sprite("icon_bag");
            fallbackImage.type = Image.Type.Simple;
            fallbackImage.preserveAspect = true;
            fallbackImage.color = new Color(1f, 0.92f, 0.78f, 0.85f);
            fallbackImage.raycastTarget = false;
            _portraitFallback = fallbackGo;

            Text handsHeader = CreateText("HandsHeader", character.transform, "Hands", 14, FontStyle.Bold);
            SetTopLeft((RectTransform)handsHeader.transform, 16f, 244f, 100f, 20f);
            handsHeader.alignment = TextAnchor.MiddleLeft;

            _handText = CreateText(HandTextName, character.transform, string.Empty, 10, FontStyle.Normal);
            SetTopLeft((RectTransform)_handText.transform, 112f, 245f, 160f, 18f);
            _handText.alignment = TextAnchor.MiddleRight;

            string[] names = { HandSlotLeftName, HandSlotRightName };
            string[] captions = { "Left", "Right" };
            for (int i = 0; i < 2; i++)
            {
                var slotGo = CreateUiObject(names[i], character.transform);
                SetTopLeft((RectTransform)slotGo.transform, 16f + i * 132f, 266f, 124f, 70f);
                Image slotImage = slotGo.AddComponent<Image>();
                slotImage.color = new Color(0.10f, 0.12f, 0.18f, 0.85f);
                _handBackgrounds[i] = slotImage;

                Text side = CreateText("Side", slotGo.transform, captions[i], 10, FontStyle.Bold);
                SetTopLeft((RectTransform)side.transform, 8f, 3f, 60f, 14f);
                side.alignment = TextAnchor.MiddleLeft;

                var iconGo = CreateUiObject("Icon", slotGo.transform);
                SetTopLeft((RectTransform)iconGo.transform, 47f, 12f, 30f, 30f);
                Image iconImage = iconGo.AddComponent<Image>();
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                iconImage.enabled = false;
                _handIcons[i] = iconImage;

                Text slotName = CreateText("Name", slotGo.transform, 9, FontStyle.Normal);
                SetTopLeft((RectTransform)slotName.transform, 3f, 42f, 118f, 24f);
                slotName.alignment = TextAnchor.MiddleCenter;
                slotName.horizontalOverflow = HorizontalWrapMode.Wrap;
                _handNames[i] = slotName;
            }

            _potionText = CreateText(PotionTextName, character.transform, 12, FontStyle.Normal);
            SetTopLeft((RectTransform)_potionText.transform, 16f, 342f, 256f, 20f);
            _potionText.alignment = TextAnchor.MiddleLeft;

            _relicsText = CreateText(RelicsTextName, character.transform, 11, FontStyle.Normal);
            SetTopLeft((RectTransform)_relicsText.transform, 16f, 364f, 256f, 46f);
            ConfigureWrapped(_relicsText);

            _partsText = CreateText(PartsTextName, character.transform, 11, FontStyle.Normal);
            SetTopLeft((RectTransform)_partsText.transform, 16f, 412f, 256f, 44f);
            ConfigureWrapped(_partsText);

            _farmText = CreateText(FarmTextName, character.transform, 11, FontStyle.Normal);
            SetTopLeft((RectTransform)_farmText.transform, 16f, 456f, 256f, 40f);
            ConfigureWrapped(_farmText);
        }

        private void BuildRightColumn()
        {
            _titleText = CreateText(TitleTextName, _panel.transform, TitleText, 40, FontStyle.Bold);
            SetTopLeft((RectTransform)_titleText.transform, 328f, 4f, 556f, 46f);
            _titleText.color = new Color(1f, 0.87f, 0.58f, 1f);
            _titleText.alignment = TextAnchor.MiddleLeft;

            _manaText = CreateText(ManaTextName, _panel.transform, string.Empty, 14, FontStyle.Normal);
            SetTopLeft((RectTransform)_manaText.transform, 328f, 50f, 150f, 20f);
            _manaText.alignment = TextAnchor.MiddleLeft;

            _staminaText = CreateText(StaminaTextName, _panel.transform, string.Empty, 14, FontStyle.Normal);
            SetTopLeft((RectTransform)_staminaText.transform, 480f, 50f, 164f, 20f);
            _staminaText.alignment = TextAnchor.MiddleLeft;

            _bagText = CreateText(BagTextName, _panel.transform, string.Empty, 13, FontStyle.Normal);
            SetTopLeft((RectTransform)_bagText.transform, 648f, 50f, 236f, 20f);
            _bagText.alignment = TextAnchor.MiddleRight;

            // Money / tax due / special in the header (the HUD economy/farm/dungeon panels were removed).
            _economyText = CreateText(EconomyTextName, _panel.transform, string.Empty, 13, FontStyle.Bold);
            SetTopLeft((RectTransform)_economyText.transform, 328f, 70f, 556f, 20f);
            _economyText.alignment = TextAnchor.MiddleLeft;

            _gearGrid = CreateUiObject(GearGridName, _panel.transform);
            SetTopLeft((RectTransform)_gearGrid.transform, 328f, 92f, 544f, 272f);
            for (int i = 0; i < GearSlotCount; i++)
            {
                int col = i % GearColumns;
                int row = i / GearColumns;
                var slotGo = CreateUiObject("GearSlot_" + i, _gearGrid.transform);
                SetTopLeft((RectTransform)slotGo.transform, col * 138f, row * 70f, 130f, 62f);
                Image background = slotGo.AddComponent<Image>();
                background.color = new Color(0.10f, 0.12f, 0.18f, 0.85f);
                Image icon = UiTheme.AddIcon(slotGo.transform, "Icon", "icon_bag", 6f, 14f, 34f);
                icon.enabled = false;
                Text name = CreateText("Name", slotGo.transform, 10, FontStyle.Bold);
                SetTopLeft((RectTransform)name.transform, 44f, 5f, 82f, 30f);
                name.alignment = TextAnchor.MiddleLeft;
                name.horizontalOverflow = HorizontalWrapMode.Wrap;
                Text details = CreateText("Details", slotGo.transform, 10, FontStyle.Normal);
                SetTopLeft((RectTransform)details.transform, 44f, 36f, 82f, 18f);
                details.alignment = TextAnchor.MiddleLeft;
                InventorySlotDragHandler drag = slotGo.AddComponent<InventorySlotDragHandler>();
                drag.Configure(this, i);
                _slots.Add(new GearSlotWidgets { Go = slotGo, Background = background, Icon = icon, Name = name, Details = details });
            }

            _emptyGearText = CreateText(EmptyGearTextName, _panel.transform, "No gear items carried.", 14, FontStyle.Normal);
            SetTopLeft((RectTransform)_emptyGearText.transform, 340f, 96f, 520f, 22f);
            _emptyGearText.alignment = TextAnchor.MiddleLeft;

            // Weight sits directly below the 4x4 grid.
            _weightText = CreateText(WeightTextName, _panel.transform, string.Empty, 17, FontStyle.Bold);
            SetTopLeft((RectTransform)_weightText.transform, 328f, 366f, 300f, 24f);
            _weightText.alignment = TextAnchor.MiddleLeft;
            _weightFill = UiTheme.AddBar(_panel.transform, WeightBarName, 522f, 374f, 150f, 10f, UiTheme.WeightTint);

            _useButton = CreateButton(_panel.transform, UseButtonName, "Use (LMB / F)", 328f, 404f, 132f, 34f, ClickUse);
            _drinkButton = CreateButton(_panel.transform, DrinkButtonName, "Drink (G)", 468f, 404f, 132f, 34f, ClickDrink);
            // Owner decision: dropping is done by dragging an item out of the window; the old
            // "Drop selected (T)" button is replaced by this hint (T still works in gameplay as fallback).
            Text dragHint = CreateText(DragHintName, _panel.transform, DragHintText, 11, FontStyle.Normal);
            SetTopLeft((RectTransform)dragHint.transform, 608f, 404f, 132f, 34f);
            dragHint.alignment = TextAnchor.MiddleCenter;
            dragHint.horizontalOverflow = HorizontalWrapMode.Wrap;
            _closeButton = CreateButton(_panel.transform, CloseButtonName, "Close (Tab)", 748f, 404f, 132f, 34f, ClickClose);

            _hintText = CreateText(HintTextName, _panel.transform, HintText, 11, FontStyle.Normal);
            SetTopLeft((RectTransform)_hintText.transform, 328f, 446f, 556f, 44f);
            ConfigureWrapped(_hintText);
        }

        private static void ConfigureWrapped(Text text)
        {
            text.alignment = TextAnchor.UpperLeft;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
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
            Text text = CreateText("Label", go.transform, label, 13, FontStyle.Bold);
            text.alignment = TextAnchor.MiddleCenter;
            StretchFull((RectTransform)text.transform, 0f, 0f);
            return button;
        }

        private Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style)
        {
            Text text = CreateText(name, parent, fontSize, style);
            text.text = content;
            return text;
        }

        private Text CreateText(string name, Transform parent, int fontSize, FontStyle style)
        {
            GameObject go = CreateUiObject(name, parent);
            Text text = go.AddComponent<Text>();
            text.font = _font;
            text.text = string.Empty;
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
