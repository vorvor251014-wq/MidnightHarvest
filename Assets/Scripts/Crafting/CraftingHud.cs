using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace ChromaDemo
{
    /// <summary>
    /// Minimal workbench UI built in code with legacy uGUI (Plan 8): a bottom-centre prompt and
    /// the WORKBENCH recipe panel with one row (description + Craft button) per RecipeDefinition.
    /// Rows preview the same CraftRules.CheckCraft result the server enforces, using replicated
    /// PlayerInventory/FarmManager/EconomyManager state. Lives under the CraftingTable prefab.
    /// </summary>
    public sealed class CraftingHud : MonoBehaviour
    {
        public const string CanvasName = "CraftingCanvas";
        public const string PromptPanelName = "CraftingPromptPanel";
        public const string PromptTextName = "PromptText";
        public const string PanelName = "CraftingPanel";
        public const string TitleTextName = "TitleText";
        public const string RecipeListName = "RecipeList";
        public const string RowPrefix = "RecipeRow_";
        public const string RowTextName = "RowText";
        public const string CraftButtonName = "CraftButton";
        public const string InventoryTextName = "InventoryText";
        public const string CloseButtonName = "CloseButton";

        private sealed class Row
        {
            public GameObject Root;
            public Text RowText;
            public Button Button;
        }

        private Font _font;
        private Canvas _canvas;
        private GameObject _promptPanel;
        private Text _promptText;
        private GameObject _panel;
        private Text _titleText;
        private RectTransform _recipeList;
        private Text _inventoryText;
        private Button _closeButton;
        private readonly List<Row> _rows = new List<Row>();
        private bool _isOpen;

        public bool IsOpen => _isOpen;

        public bool IsPromptVisible => _promptPanel != null && _promptPanel.activeSelf;

        public string PromptText => _promptText != null ? _promptText.text : string.Empty;

        public int RowCount => _rows.Count;

        public string InventoryText => _inventoryText != null ? _inventoryText.text : string.Empty;

        public event Action<int> RecipeClicked;

        public event Action CloseRequested;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildUi();
            SetVisible(false);
        }

        public void ShowPrompt(string text)
        {
            if (_promptText == null)
            {
                return;
            }

            _promptText.text = text ?? string.Empty;
            bool show = !string.IsNullOrEmpty(_promptText.text) && !_isOpen;
            if (_promptPanel != null && _promptPanel.activeSelf != show)
            {
                _promptPanel.SetActive(show);
            }

            SetVisible(_isOpen || show);
        }

        public void Open(PlayerInventory inventory, FarmManager farm, EconomyManager economy)
        {
            if (inventory == null)
            {
                return;
            }

            EnsureEventSystem();
            _isOpen = true;
            if (_panel != null)
            {
                _panel.SetActive(true);
            }

            if (_promptPanel != null)
            {
                _promptPanel.SetActive(false);
            }

            SetVisible(true);
            RefreshView(inventory, farm, economy);
        }

        public void Close()
        {
            _isOpen = false;
            if (_panel != null)
            {
                _panel.SetActive(false);
            }

            SetVisible(IsPromptVisible);
        }

        public void RefreshView(PlayerInventory inventory, FarmManager farm, EconomyManager economy)
        {
            if (inventory == null)
            {
                return;
            }

            bool gameOver = economy != null && economy.IsGameOver;
            CraftContext context = inventory.BuildCraftContext(farm, gameOver);
            int count = RecipeDatabase.Count;
            EnsureRows(count);
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                RecipeDefinition recipe = i < count ? RecipeDatabase.FindByIndex(i) : null;
                if (recipe == null)
                {
                    row.Root.SetActive(false);
                    continue;
                }

                row.Root.SetActive(true);
                ItemDefinition outputGear = recipe.OutputKind == CraftOutputKind.Gear ? ItemDatabase.Find(recipe.OutputItemId) : null;
                bool owned = recipe.OutputKind == CraftOutputKind.Gear && outputGear != null && inventory.HasItem(recipe.OutputItemId);
                ItemActionResult status = CraftRules.CheckCraft(recipe, context, outputGear, owned, out _);
                row.RowText.text = CraftRules.FormatRecipeRow(recipe, context, outputGear, owned);
                row.Button.interactable = status == ItemActionResult.Ok;
            }

            if (_inventoryText != null)
            {
                _inventoryText.text = CraftRules.FormatInventoryLine(context);
            }
        }

        public string GetRowText(int row)
        {
            if (row < 0 || row >= _rows.Count)
            {
                return string.Empty;
            }

            return _rows[row].RowText.text;
        }

        public bool IsRowActionable(int row)
        {
            if (row < 0 || row >= _rows.Count)
            {
                return false;
            }

            return _rows[row].Root.activeSelf && _rows[row].Button.interactable;
        }

        public void ClickRow(int row)
        {
            if (!IsRowActionable(row))
            {
                return;
            }

            _rows[row].Button.onClick.Invoke();
        }

        public void ClickClose()
        {
            if (_closeButton != null && _closeButton.interactable)
            {
                _closeButton.onClick.Invoke();
            }
        }

        private void EnsureRows(int count)
        {
            while (_rows.Count < count)
            {
                CreateRow(_rows.Count);
            }

            while (_rows.Count > count)
            {
                int last = _rows.Count - 1;
                if (_rows[last].Root != null)
                {
                    Destroy(_rows[last].Root);
                }

                _rows.RemoveAt(last);
            }
        }

        private void CreateRow(int index)
        {
            var rowGo = new GameObject(RowPrefix + index, typeof(RectTransform));
            rowGo.transform.SetParent(_recipeList, false);
            SetTopLeft((RectTransform)rowGo.transform, 0f, index * 54f, 712f, 50f);

            var row = new Row { Root = rowGo };
            row.RowText = CreateText(RowTextName, rowGo.transform, 16, FontStyle.Normal);
            SetTopLeft((RectTransform)row.RowText.transform, 8f, 8f, 500f, 34f);
            row.RowText.alignment = TextAnchor.MiddleLeft;
            row.RowText.horizontalOverflow = HorizontalWrapMode.Wrap;

            row.Button = CreateButton(rowGo.transform, CraftButtonName, CraftRules.CraftButtonLabel, 520f, 3f, 184f, 44f, () =>
            {
                int rowIndex = index;
                RecipeClicked?.Invoke(rowIndex);
            });
            UiTheme.Restyle(rowGo.transform);
            _rows.Add(row);
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null)
            {
                return;
            }

            var eventSystemGo = new GameObject("CraftingEventSystem");
            eventSystemGo.transform.SetParent(transform, false);
            eventSystemGo.AddComponent<EventSystem>();
            InputSystemUIInputModule inputModule = eventSystemGo.AddComponent<InputSystemUIInputModule>();
            inputModule.AssignDefaultActions();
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
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();

            // Bottom-centre prompt (above the PlayerHud/DungeonHud prompts).
            _promptPanel = new GameObject(PromptPanelName, typeof(RectTransform));
            _promptPanel.transform.SetParent(canvasGo.transform, false);
            SetBottomCenter((RectTransform)_promptPanel.transform, 260f, 620f, 44f);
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

            // Centre recipe panel.
            _panel = new GameObject(PanelName, typeof(RectTransform));
            _panel.transform.SetParent(canvasGo.transform, false);
            SetCenter((RectTransform)_panel.transform, 760f, 460f);
            Image panelImage = _panel.AddComponent<Image>();
            panelImage.color = new Color(0.03f, 0.05f, 0.09f, 0.88f);

            _titleText = CreateText(TitleTextName, _panel.transform, 24, FontStyle.Bold);
            SetTopLeft((RectTransform)_titleText.transform, 24f, 16f, 712f, 32f);
            _titleText.alignment = TextAnchor.MiddleLeft;
            _titleText.text = CraftRules.PanelTitleText;

            var listGo = new GameObject(RecipeListName, typeof(RectTransform));
            listGo.transform.SetParent(_panel.transform, false);
            _recipeList = (RectTransform)listGo.transform;
            SetTopLeft(_recipeList, 24f, 56f, 712f, 326f);

            _inventoryText = CreateText(InventoryTextName, _panel.transform, 15, FontStyle.Normal);
            SetTopLeft((RectTransform)_inventoryText.transform, 24f, 388f, 712f, 24f);
            _inventoryText.alignment = TextAnchor.MiddleLeft;

            _closeButton = CreateButton(_panel.transform, CloseButtonName, CraftRules.CloseLabel, 290f, 414f, 180f, 38f, () =>
            {
                CloseRequested?.Invoke();
            });

            _panel.SetActive(false);
            _promptPanel.SetActive(false);
            UiTheme.Restyle(canvasGo.transform);
        }

        private Button CreateButton(Transform parent, string name, string label, float x, float y, float width, float height, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            SetTopLeft((RectTransform)go.transform, x, y, width, height);
            Image background = go.AddComponent<Image>();
            background.color = new Color(0.22f, 0.3f, 0.42f, 0.95f);
            Button button = go.AddComponent<Button>();
            button.targetGraphic = background;
            button.onClick.AddListener(onClick);
            Text text = CreateText("Label", go.transform, 16, FontStyle.Normal);
            text.text = label;
            text.alignment = TextAnchor.MiddleCenter;
            RectTransform rect = (RectTransform)text.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return button;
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
