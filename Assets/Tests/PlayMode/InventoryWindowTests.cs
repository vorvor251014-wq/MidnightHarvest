using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Player Inventory window (owner request: "ทำ Inventory ในตัวผู้เล่นด้วย ให้กด Tab ในการเปิด"):
    /// Tab opens/closes it, Esc and the Close button close it, it locks the cursor/blocks movement
    /// while open and restores input on close, and it shows the real replicated PlayerInventory data
    /// (gear, potions, weight/capacity, bag level, mana/stamina, relics, monster parts) plus the team
    /// farm stocks. Use / Drink / Drop buttons go through the existing server-authoritative intents.
    /// </summary>
    public class InventoryWindowTests : InputTestFixture
    {
        private const ushort TestPort = 47974;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _managerGo;
        private GameObject _farmGo;
        private GameObject _economyGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private FarmManager _farm;
        private EconomyManager _economy;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private FirstPersonController _fpc;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject farmPrefab = Resources.Load<GameObject>("Network/FarmManager");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(farmPrefab, "Missing Resources/Network/FarmManager.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "InventoryTestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _managerGo = new GameObject("InventoryTestNetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(farmPrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _farmGo = UnityEngine.Object.Instantiate(farmPrefab);
            _farm = _farmGo.GetComponent<FarmManager>();
            _farm.ConfigureServer(FarmRules.DefaultPlotCount, true, true);
            _farmGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(1000, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _inventory = null;
            _fpc = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _inventory == null || _fpc == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _inventory = _player.GetComponent<PlayerInventory>();
                    _fpc = _player.GetComponent<FirstPersonController>();
                }

                if (_player == null || _inventory == null || _fpc == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_inventory, "NetworkPlayer prefab needs PlayerInventory.");
            Assert.IsNotNull(_fpc, "NetworkPlayer prefab needs FirstPersonController.");
            yield return WaitUntil(() => _inventory.IsSpawned && _inventory.IsOwner, 3f);
            yield return WaitUntil(() => _fpc.IsCursorLocked && !_fpc.IsInputBlocked, 3f);
            yield return WaitUntil(() => InventoryWindow.Instance != null, 3f);
            yield return null;
        }

        private void SeedRichInventory()
        {
            var dto = new SavePlayerDto
            {
                Slot = 0,
                ItemIds = new List<string>
                {
                    "water_sprayer", "storm_staff", "mana_root_ring",
                    "slime_gel_charm", "storm_feather_charm", "water_crab_charm",
                },
                SelectedIndex = 0,
                Mana = 60f,
                Stamina = 80f,
                ManaPotions = 2,
                BagLevel = 2,
                Hp = CombatRules.MaxHp,
                RelicFloors = new List<int> { 1, 2 },
                Parts = new List<SavePartDto>
                {
                    new SavePartDto { Kind = MonsterPartKind.ManaSlimeGel, Count = 2 },
                    new SavePartDto { Kind = MonsterPartKind.StormFeather, Count = 1 },
                },
            };
            Assert.IsTrue(_inventory.ServerRestoreState(dto), "Inventory restored to the test loadout.");
            Assert.AreEqual(6, _inventory.ItemCount);
            Assert.AreEqual(2, _inventory.BagLevel);
            Assert.AreEqual(20f, _inventory.Capacity, 0.001f);
            Assert.AreEqual(19.75f, _inventory.Weight, 0.01f, "Known test weight: gear 14.5 + potions 1.0 + relics 3.0 + parts 1.25.");

            SaveFarmDto farm = _farm.CaptureSave();
            farm.RiceStock = 6;
            farm.SeedStock = 9;
            farm.FertilizerStock = 4;
            Assert.IsTrue(_farm.ServerRestoreState(farm));
        }

        private static Transform Panel()
        {
            Assert.IsNotNull(InventoryWindow.Instance, "InventoryWindow should exist for the local player.");
            Transform panel = InventoryWindow.Instance.transform.Find(InventoryWindow.CanvasName + "/" + InventoryWindow.PanelName);
            Assert.IsNotNull(panel, "InventoryPanel built under InventoryCanvas.");
            return panel;
        }

        private static Text TextAt(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t == null)
            {
                foreach (Text candidate in parent.GetComponentsInChildren<Text>(true))
                {
                    if (candidate.gameObject.name == name)
                    {
                        return candidate;
                    }
                }
            }

            Assert.IsNotNull(t, "Missing Inventory text object: " + name);
            Text text = t.GetComponent<Text>();
            Assert.IsNotNull(text, name + " needs a Text component.");
            return text;
        }

        private static Button ButtonAt(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            Assert.IsNotNull(t, "Missing Inventory button: " + name);
            Button button = t.GetComponent<Button>();
            Assert.IsNotNull(button, name + " needs a Button component.");
            return button;
        }

        private static Image ImageAt(Transform parent, string path)
        {
            Transform t = parent.Find(path);
            Assert.IsNotNull(t, "Missing image at " + path);
            Image image = t.GetComponent<Image>();
            Assert.IsNotNull(image, path + " needs an Image component.");
            return image;
        }

        [UnityTest]
        public IEnumerator Tab_OpensInventory_ShowsRealPlayerData_AndClosesRestoringCursor()
        {
            StartHost();
            yield return WaitForPlayer();
            InventoryWindow window = InventoryWindow.Instance;
            Transform panel = Panel();
            Assert.IsFalse(window.IsOpen);
            Assert.IsFalse(panel.gameObject.activeSelf);

            // Empty carry first: Tab opens the window and it shows the empty sections cleanly.
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => window.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;

            Assert.IsTrue(panel.gameObject.activeSelf, "Tab opens the Inventory panel.");
            Assert.IsTrue(_fpc.IsInputBlocked, "Inventory blocks movement/look input while open.");
            Assert.IsFalse(_fpc.IsCursorLocked, "Inventory unlocks the cursor while open.");
            Assert.AreEqual(0, window.VisibleGearSlotCount, "No gear slots filled on an empty inventory.");
            Assert.IsTrue(TextAt(panel, InventoryWindow.EmptyGearTextName).gameObject.activeSelf);
            Assert.AreEqual("Relics: none", TextAt(panel, InventoryWindow.RelicsTextName).text);
            Assert.AreEqual("Monster Parts: none", TextAt(panel, InventoryWindow.PartsTextName).text);
            Assert.AreEqual("Mana Potions: none", TextAt(panel, InventoryWindow.PotionTextName).text);
            Assert.IsFalse(ButtonAt(panel, InventoryWindow.UseButtonName).interactable, "Use disabled with no selection.");
            Assert.IsFalse(ButtonAt(panel, InventoryWindow.DrinkButtonName).interactable, "Drink disabled with no potions/full mana.");
            Assert.IsNull(panel.Find(InventoryWindow.DropButtonName), "The old Drop button is removed; dropping is drag-out only.");
            Assert.IsTrue(TextAt(panel, InventoryWindow.DragHintName).text.Contains("Drag out"), "A 'drag out to drop' hint replaces the Drop button.");

            // Tab again closes and restores the gameplay cursor/input.
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => !window.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;
            Assert.IsFalse(panel.gameObject.activeSelf);
            Assert.IsFalse(_fpc.IsInputBlocked, "Closing restores player input.");
            Assert.IsTrue(_fpc.IsCursorLocked, "Closing relocks the cursor.");

            // Populate the real inventory (host/server-owned) and open again with Tab.
            SeedRichInventory();
            yield return null;
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => window.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;

            Assert.IsTrue(_fpc.IsInputBlocked && !_fpc.IsCursorLocked);

            Text title = TextAt(panel, InventoryWindow.TitleTextName);
            Assert.AreEqual("Inventory", title.text, "Heading text is Inventory.");
            DisplayTextLabel titleFont = title.GetComponent<DisplayTextLabel>();
            Assert.IsNotNull(titleFont, "Inventory heading uses the Midnight Harvest Display font.");
            Assert.IsTrue(titleFont.UsingGlyphs);

            Assert.AreEqual(ItemRules.FormatWeightLine(_inventory.Weight, _inventory.Capacity), TextAt(panel, InventoryWindow.WeightTextName).text);
            Assert.IsTrue(TextAt(panel, InventoryWindow.WeightTextName).text.Contains("19.8/20.0"), "Weight x/10-style line with real capacity.");
            Assert.AreEqual("Bag Lv 2  |  Capacity 20.0", TextAt(panel, InventoryWindow.BagTextName).text);
            Assert.AreEqual("Mana: 60/100", TextAt(panel, InventoryWindow.ManaTextName).text);
            Assert.AreEqual("Stamina: 80/100", TextAt(panel, InventoryWindow.StaminaTextName).text);
            Assert.AreEqual("Selected: Water Sprayer", TextAt(panel, InventoryWindow.HandTextName).text);

            Assert.AreEqual(6, window.VisibleGearSlotCount, "All six distinct carried item types get a slot.");
            Assert.IsFalse(TextAt(panel, InventoryWindow.EmptyGearTextName).gameObject.activeSelf, "Empty message hides when items exist.");
            Transform grid = panel.Find(InventoryWindow.GearGridName);
            Assert.IsNotNull(grid);
            var slotNames = new HashSet<string>();
            bool sawSprayer = false, sawStaff = false;
            for (int i = 0; i < 6; i++)
            {
                Transform slot = grid.Find("GearSlot_" + i);
                Assert.IsNotNull(slot);
                Assert.IsTrue(slot.gameObject.activeSelf, "GearSlot_" + i + " shows an item.");
                Text slotName = TextAt(slot, "Name");
                Text slotDetails = TextAt(slot, "Details");
                Image slotIcon = ImageAt(slot, "Icon");
                Assert.IsNotNull(slotIcon.sprite, "Slot icon uses a themed icon_* sprite.");
                Assert.IsTrue(slotIcon.sprite.name.StartsWith("icon_"), "Expected an icon_* sprite, got " + slotIcon.sprite.name);
                slotNames.Add(slotName.text);
                Assert.IsTrue(slotDetails.text.StartsWith("x1"), "Single gear items show x1: " + slotDetails.text);
                if (slotName.text == "Water Sprayer")
                {
                    sawSprayer = true;
                    Assert.AreEqual("x1  |  3.0 kg", slotDetails.text, "Item weight is shown in kg.");
                }
                else if (slotName.text == "Storm Staff")
                {
                    sawStaff = true;
                    Assert.AreEqual("x1  |  8.0 kg", slotDetails.text);
                }
            }

            foreach (string expected in new[] { "Water Sprayer", "Storm Staff", "Mana Root Ring", "Slime Gel Charm", "Storm Feather Charm", "Water Crab Charm" })
            {
                Assert.IsTrue(slotNames.Contains(expected), "Inventory should list " + expected + " from PlayerInventory.");
            }

            Assert.IsTrue(sawSprayer && sawStaff);
            Assert.AreEqual("Mana Potions: x2  (1.0 kg)", TextAt(panel, InventoryWindow.PotionTextName).text);

            string relics = TextAt(panel, InventoryWindow.RelicsTextName).text;
            Assert.IsTrue(relics.Contains("Relics (2)"), "Relic count: " + relics);
            Assert.IsTrue(relics.Contains("3.0 kg"), "Relic weight: " + relics);
            Assert.IsTrue(relics.Contains("Relic Floor 1 x1 (+" + DungeonRules.RelicSellValue(1) + " special)"), "Floor 1 relic: " + relics);
            Assert.IsTrue(relics.Contains("Relic Floor 2 x1 (+" + DungeonRules.RelicSellValue(2) + " special)"), "Floor 2 relic: " + relics);

            string parts = TextAt(panel, InventoryWindow.PartsTextName).text;
            Assert.IsTrue(parts.Contains("Monster Parts (3)"), "Part count: " + parts);
            Assert.IsTrue(parts.Contains("Mana Slime Gel x2 (1.0 kg)"), "Part stack: " + parts);
            Assert.IsTrue(parts.Contains("Storm Feather x1 (0.3 kg)"), "Part stack: " + parts);

            string farm = TextAt(panel, InventoryWindow.FarmTextName).text;
            Assert.IsTrue(farm.Contains("Rice: 6") && farm.Contains("Seeds: 9") && farm.Contains("Fertilizer: 4"), "Farm stocks: " + farm);

            Button use = ButtonAt(panel, InventoryWindow.UseButtonName);
            Button drink = ButtonAt(panel, InventoryWindow.DrinkButtonName);
            Assert.IsTrue(use.interactable, "Selected Water Sprayer is active with enough mana.");
            Assert.IsTrue(drink.interactable, "2 potions and mana 60/100 can drink.");
            Assert.IsNull(panel.Find(InventoryWindow.DropButtonName), "Drop button replaced by drag-out drop.");
            Assert.IsTrue(TextAt(panel, InventoryWindow.DragHintName).text.Contains("Drop") || TextAt(panel, InventoryWindow.DragHintName).text.Contains("drop"), "Drag-out hint shown.");
            Assert.IsTrue(use.GetComponent<Button>().transition == Selectable.Transition.SpriteSwap || use.GetComponent<Button>().spriteState.disabledSprite != null);

            // Escape closes and restores the player (input restore is deferred one frame so the
            // FirstPersonController does not read the same Esc press as its own cursor unlock).
            Press(_keyboard.escapeKey);
            yield return WaitUntil(() => !window.IsOpen, 3f);
            Release(_keyboard.escapeKey);
            yield return null;
            yield return WaitUntil(() => !_fpc.IsInputBlocked && _fpc.IsCursorLocked, 2f);
            Assert.IsFalse(panel.gameObject.activeSelf, "Esc closes the Inventory panel.");
            Assert.IsFalse(_fpc.IsInputBlocked, "Esc close restores player input.");
            Assert.IsTrue(_fpc.IsCursorLocked, "Esc close relocks the cursor.");
        }

        [UnityTest]
        public IEnumerator Buttons_UseDrinkDrop_CallServerAuthoritativeActions_AndKeysDoNotClash()
        {
            StartHost();
            yield return WaitForPlayer();
            SeedRichInventory();
            yield return null;

            // Prepare one seeded plot so Water Sprayer's WaterAll has a real target.
            Assert.AreEqual(FarmActionResult.Ok, _farm.ServerInteract(0, _manager.LocalClientId), "Sow seed on Plot 1.");
            Assert.AreEqual(FarmPlotStage.Seeded, _farm.GetPlot(0).Stage);

            InventoryWindow window = InventoryWindow.Instance;
            Transform panel = Panel();
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => window.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;

            Button use = ButtonAt(panel, InventoryWindow.UseButtonName);
            Button drink = ButtonAt(panel, InventoryWindow.DrinkButtonName);

            // Drink potion through the button: server restores mana (60 + 40 = 100) and consumes one potion.
            Assert.IsTrue(drink.interactable);
            drink.onClick.Invoke();
            yield return WaitUntil(() => _inventory.ManaPotions == 1 && _inventory.Mana >= 99.5f, 3f);
            yield return null;
            Assert.AreEqual(1, _inventory.ManaPotions, "Drink consumed exactly one potion.");
            Assert.AreEqual("Mana Potions: x1  (0.5 kg)", TextAt(panel, InventoryWindow.PotionTextName).text, "Potion line refreshes live.");
            Assert.IsFalse(drink.interactable, "Drink disables at full mana (server rule CheckPotionUse).");

            // Use selected item through the button: Water Sprayer spends 20 mana and waters the seeded plot.
            // (Mana regenerates continuously on the server, so allow a small regen margin.)
            Assert.IsTrue(use.interactable);
            float manaBeforeUse = _inventory.Mana;
            use.onClick.Invoke();
            yield return WaitUntil(() => _farm.GetPlot(0).Stage == FarmPlotStage.Watered, 3f);
            yield return null;
            Assert.LessOrEqual(_inventory.Mana, manaBeforeUse - 18f, "Server charged the Water Sprayer's 20 mana cost (not the client UI).");
            Assert.GreaterOrEqual(_inventory.Mana, manaBeforeUse - 20f, "Mana never drops below the server cost.");
            yield return null;
            Assert.AreEqual(ItemRules.FormatManaLine(_inventory.Mana, _inventory.MaxMana), TextAt(panel, InventoryWindow.ManaTextName).text, "Mana summary refreshes live.");
            Assert.AreEqual(FarmPlotStage.Watered, _farm.GetPlot(0).Stage);

            // T (drop key) must not fire ItemInteractor actions while the Inventory owns the screen.
            Press(_keyboard.tKey);
            yield return null;
            yield return null;
            Release(_keyboard.tKey);
            yield return null;
            Assert.AreEqual(6, _inventory.ItemCount, "Pressing T while Inventory is open must not drop an item.");

            // Drop the selected Water Sprayer by dragging its slot out of the Inventory window.
            float weightBefore = _inventory.Weight;
            Transform gridForDrag = panel.Find(InventoryWindow.GearGridName);
            Transform dragSlot = gridForDrag.Find("GearSlot_0");
            Assert.AreEqual("Water Sprayer", TextAt(dragSlot, "Name").text, "Slot 0 holds the selected Water Sprayer.");
            InventorySlotDragHandler drag = dragSlot.GetComponent<InventorySlotDragHandler>();
            var dragEvent = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)dragSlot).position) };
            drag.OnBeginDrag(dragEvent);
            drag.OnDrag(dragEvent);
            dragEvent.position = Vector2.zero; // outside the centred Inventory panel
            drag.OnEndDrag(dragEvent);
            yield return WaitUntil(() => _inventory.ItemCount == 5 && _inventory.ItemCount + _inventory.ManaPotions == 6, 3f);
            yield return null;
            Assert.AreEqual(5, _inventory.ItemCount, "Drop removed one carried gear item.");
            Assert.AreEqual(weightBefore - 3f, _inventory.Weight, 0.01f, "Weight drops by the Water Sprayer's 3.0 kg.");
            Assert.AreEqual("Storm Staff", _inventory.SelectedItem.DisplayName, "Selection falls to the next item after dropping.");
            Assert.AreEqual("Selected: Storm Staff", TextAt(panel, InventoryWindow.HandTextName).text);
            Assert.AreEqual(5, window.VisibleGearSlotCount, "Grid refreshes after dropping an item.");
            Assert.AreEqual(ItemRules.FormatWeightLine(_inventory.Weight, _inventory.Capacity), TextAt(panel, InventoryWindow.WeightTextName).text);
            Transform grid = panel.Find(InventoryWindow.GearGridName);
            bool sprayerStillShown = false;
            for (int i = 0; i < window.VisibleGearSlotCount; i++)
            {
                Text slotName = TextAt(grid.Find("GearSlot_" + i), "Name");
                if (slotName.text == "Water Sprayer") sprayerStillShown = true;
            }

            Assert.IsFalse(sprayerStillShown, "Dropped item leaves the inventory grid.");

            // Close with the button; the normal gameplay keys work again (T drops the selected Storm Staff).
            Button close = ButtonAt(panel, InventoryWindow.CloseButtonName);
            close.onClick.Invoke();
            yield return WaitUntil(() => !window.IsOpen, 2f);
            yield return null;
            Assert.IsFalse(_fpc.IsInputBlocked && !_fpc.IsCursorLocked, "Input/cursor restored after the Close button.");

            Press(_keyboard.tKey);
            yield return WaitUntil(() => _inventory.ItemCount == 4, 3f);
            Release(_keyboard.tKey);
            yield return null;
            Assert.AreEqual(4, _inventory.ItemCount, "After closing, T works through the existing ItemInteractor path again.");
        }

        [UnityTest]
        public IEnumerator Tab_IsIgnoredWhileAShopWindowIsOpen()
        {
            StartHost();
            yield return WaitForPlayer();
            InventoryWindow window = InventoryWindow.Instance;

            ShopWindow shop = ShopWindow.Ensure();
            shop.Open("Test Shop", () => new ShopWindowState { Title = "Test Shop", Rows = new ShopWindowRow[0] });
            yield return null;
            Assert.IsTrue(shop.IsOpen);

            Press(_keyboard.tabKey);
            yield return null;
            yield return null;
            Release(_keyboard.tabKey);
            yield return null;
            Assert.IsFalse(window.IsOpen, "Tab must not stack the Inventory on top of an open ShopWindow.");

            shop.Close();
            yield return null;
        }

        [Test]
        public void FormattingAndIcons_CoverEmptyAndCarriedStates()
        {
            Assert.AreEqual("Mana Potions: none", InventoryWindow.FormatPotionsLine(0));
            Assert.AreEqual("Mana Potions: x3  (1.5 kg)", InventoryWindow.FormatPotionsLine(3));
            Assert.AreEqual("Bag Lv 0  |  Capacity 10.0", InventoryWindow.FormatBagLine(0, ItemRules.CapacityFor(0)));
            Assert.AreEqual("Bag Lv 3  |  Capacity 25.0", InventoryWindow.FormatBagLine(3, ItemRules.CapacityFor(3)));
            Assert.AreEqual("x2  |  1.0 kg", InventoryWindow.FormatGearDetails(2, 1f));
            Assert.AreEqual("Relics: none", InventoryWindow.DescribeRelics(null));
            Assert.AreEqual("Monster Parts: none", InventoryWindow.DescribeParts(null));
            Assert.AreEqual("Farm stocks (team): unavailable", InventoryWindow.DescribeFarm(null));
            Assert.AreEqual("icon_bag", InventoryWindow.IconFor(null));
            foreach (ItemDefinition item in ItemDatabase.All)
            {
                string icon = InventoryWindow.IconFor(item);
                Assert.IsNotNull(UiTheme.Sprite(icon), "Icon sprite missing for " + item.Id + " -> " + icon);
            }
        }

        [UnityTest]
        public IEnumerator Layout_CharacterAndHandsLeft_4x4GridAndWeightRight_WithPortraitPreview()
        {
            StartHost();
            yield return WaitForPlayer();
            SeedRichInventory();
            yield return null;
            InventoryWindow window = InventoryWindow.Instance;
            Transform panel = Panel();
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => window.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;
            yield return null;

            // Left: character panel with a framed player preview and two Hand slots.
            Transform character = panel.Find(InventoryWindow.CharacterPanelName);
            Assert.IsNotNull(character, "Character panel on the left of the Inventory.");
            RectTransform characterRect = (RectTransform)character;
            Transform frame = character.Find("PortraitFrame");
            Assert.IsNotNull(frame, "Large framed avatar/preview area.");
            RawImage portrait = frame.Find(InventoryWindow.PortraitRawName).GetComponent<RawImage>();
            Assert.IsNotNull(portrait, "Preview RawImage exists for the player's own body model.");
            GameObject fallback = frame.Find(InventoryWindow.PortraitFallbackName).gameObject;
            Assert.IsNotNull(fallback, "Fallback portrait exists when no body model is available.");
            Assert.IsTrue(portrait.enabled || fallback.activeSelf, "Either the live 3D preview or its fallback is shown.");
            Debug.Log("[InventoryLayout] preview portraitEnabled=" + portrait.enabled + " texture=" + (portrait.texture != null ? portrait.texture.name : "null") + " fallbackActive=" + fallback.activeSelf);

            Transform leftSlot = character.Find(InventoryWindow.HandSlotLeftName);
            Transform rightSlot = character.Find(InventoryWindow.HandSlotRightName);
            Assert.IsNotNull(leftSlot, "Left hand slot.");
            Assert.IsNotNull(rightSlot, "Right hand slot.");
            Assert.AreEqual(UiTheme.Sprite("panel_slot"), leftSlot.GetComponent<Image>().sprite, "Hand slots use the themed slot sprite.");
            Assert.AreEqual(UiTheme.Sprite("panel_slot"), rightSlot.GetComponent<Image>().sprite);
            // Mapping (single selected-hand system): Left = selected item, Right = next item in [Q] order.
            Assert.AreEqual("Water Sprayer", TextAt(leftSlot, "Name").text, "Left hand shows the selected/held item.");
            Assert.AreEqual("Storm Staff", TextAt(rightSlot, "Name").text, "Right hand shows the next item in hand cycle order.");
            Assert.IsTrue(ImageAt(leftSlot, "Icon").enabled && ImageAt(rightSlot, "Icon").enabled);
            Assert.Less(characterRect.anchoredPosition.x, 100f, "Character panel is on the left.");
            Assert.Less(((RectTransform)leftSlot).anchoredPosition.x, ((RectTransform)rightSlot).anchoredPosition.x, "Left hand slot sits left of the right hand slot.");

            // Right: big title + 4x4 grid (16 slots) + Weight line right below the grid.
            Text title = TextAt(panel, InventoryWindow.TitleTextName);
            RectTransform titleRect = (RectTransform)title.transform;
            Assert.AreEqual("Inventory", title.text);
            Assert.GreaterOrEqual(title.fontSize, 32, "Big Inventory heading.");
            Assert.IsTrue(title.GetComponent<DisplayTextLabel>().UsingGlyphs, "Inventory heading uses the display font.");
            Assert.Greater(titleRect.anchoredPosition.x, characterRect.anchoredPosition.x + characterRect.rect.width * 0.5f, "Title is on the right column.");
            string economyLine = TextAt(panel, InventoryWindow.EconomyTextName).text;
            Assert.IsTrue(economyLine.Contains("Money: 1000") && economyLine.Contains("Tax due: 100") && economyLine.Contains("Special: 0"),
                "Inventory header shows money / tax due / special (HUD panels removed per owner feedback): " + economyLine);

            Transform grid = panel.Find(InventoryWindow.GearGridName);
            RectTransform gridRect = (RectTransform)grid;
            Assert.Greater(gridRect.anchoredPosition.x, characterRect.anchoredPosition.x, "Grid is to the right of the character panel.");
            Assert.AreEqual(16, InventoryWindow.GearSlotCount, "4x4 storage grid.");
            Assert.AreEqual(16, grid.childCount, "16 storage slots exist.");
            var columns = new HashSet<int>();
            var rows = new HashSet<int>();
            for (int i = 0; i < 16; i++)
            {
                Transform slot = grid.Find("GearSlot_" + i);
                Assert.IsNotNull(slot, "Missing GearSlot_" + i);
                Assert.IsTrue(slot.gameObject.activeSelf, "All 16 storage slots are shown (empty slots stay as panel_slot frames).");
                Assert.AreEqual(UiTheme.Sprite("panel_slot"), slot.GetComponent<Image>().sprite, "GearSlot_" + i + " uses panel_slot.");
                RectTransform sr = (RectTransform)slot;
                columns.Add(Mathf.RoundToInt(-sr.anchoredPosition.x / 10f));
                rows.Add(Mathf.RoundToInt(-sr.anchoredPosition.y / 10f));
                Assert.IsNotNull(TextAt(slot, "Name"));
                Assert.IsNotNull(TextAt(slot, "Details"));
                Assert.IsNotNull(ImageAt(slot, "Icon"));
                Assert.IsNotNull(slot.GetComponent<InventorySlotDragHandler>(), "Each slot supports drag-out drop.");
            }

            Assert.AreEqual(4, columns.Count, "Grid has 4 columns.");
            Assert.AreEqual(4, rows.Count, "Grid has 4 rows.");
            Assert.AreEqual("Storm Feather Charm", TextAt(grid.Find("GearSlot_4"), "Name").text, "Slot 5 (second row) holds the fifth item.");
            Assert.AreEqual("Water Crab Charm", TextAt(grid.Find("GearSlot_5"), "Name").text);
            // Slots 6..9 continue with the dungeon loot carried by the seeded inventory: relics
            // (grouped per floor) and monster parts (grouped per kind) are real storage slots now.
            Assert.AreEqual("Relic Floor 1", TextAt(grid.Find("GearSlot_6"), "Name").text, "Relics appear as storage slots after the gear.");
            Assert.AreEqual("Relic Floor 2", TextAt(grid.Find("GearSlot_7"), "Name").text);
            Assert.AreEqual("Mana Slime Gel", TextAt(grid.Find("GearSlot_8"), "Name").text, "Monster parts appear as storage slots too.");
            Assert.AreEqual("Storm Feather", TextAt(grid.Find("GearSlot_9"), "Name").text);
            Assert.IsTrue(ImageAt(grid.Find("GearSlot_6"), "Icon").enabled, "Loot slots show their icon.");
            Assert.AreEqual(string.Empty, TextAt(grid.Find("GearSlot_10"), "Name").text, "Empty storage slots show no item name.");
            Assert.IsFalse(ImageAt(grid.Find("GearSlot_10"), "Icon").enabled, "Empty storage slot hides its icon.");
            Assert.AreEqual(4, window.VisibleLootSlotCount, "2 relic stacks + 2 monster part stacks in the grid.");
            Assert.AreEqual(10, window.VisibleSlotCount, "6 gear stacks + 4 loot stacks fill 10 of 16 slots.");

            RectTransform weightRect = (RectTransform)TextAt(panel, InventoryWindow.WeightTextName).transform;
            Assert.GreaterOrEqual(-weightRect.anchoredPosition.y, -gridRect.anchoredPosition.y + gridRect.rect.height, "Weight line is below the 4x4 grid.");
            Assert.AreEqual(ItemRules.FormatWeightLine(_inventory.Weight, _inventory.Capacity), TextAt(panel, InventoryWindow.WeightTextName).text);
            Assert.IsNotNull(panel.Find(InventoryWindow.WeightBarName), "Weight bar next to the Weight line.");

            // Release closes the preview cleanly (window hidden, no exception).
            window.ClickClose();
            yield return null;
            Assert.IsFalse(window.IsOpen);
        }

        [UnityTest]
        public IEnumerator DragOut_GearSlotOutsidePanel_DropsThatItem_ThroughServer_InsideCancels()
        {
            StartHost();
            yield return WaitForPlayer();
            SeedRichInventory();
            yield return null;
            InventoryWindow window = InventoryWindow.Instance;
            Transform panel = Panel();
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => window.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;
            yield return null;

            Transform grid = panel.Find(InventoryWindow.GearGridName);
            Transform slot0 = grid.Find("GearSlot_0");
            RectTransform slotRect = (RectTransform)slot0;
            InventorySlotDragHandler drag = slot0.GetComponent<InventorySlotDragHandler>();
            Assert.IsNotNull(drag);
            Vector2 slotScreen = RectTransformUtility.WorldToScreenPoint(null, slotRect.position);
            var ped = new PointerEventData(EventSystem.current) { position = slotScreen };

            // Drag the Water Sprayer (slot 0) out of the Inventory panel -> dropped on the server.
            drag.OnBeginDrag(ped);
            Transform ghost = window.transform.Find(InventoryWindow.CanvasName + "/InventoryDragGhost");
            Assert.IsNotNull(ghost, "A drag ghost icon appears while dragging a filled slot.");
            Assert.IsTrue(ghost.gameObject.activeSelf, "Drag ghost is visible during the drag.");
            Assert.IsNotNull(ghost.GetComponent<Image>().sprite, "Drag ghost shows the dragged item's icon.");
            drag.OnDrag(ped);
            Assert.AreEqual(new Vector2(52f, 52f), ((RectTransform)ghost).sizeDelta, "Ghost follows the cursor as an icon.");
            ped.position = Vector2.zero; // bottom-left screen corner: outside the centred panel
            drag.OnEndDrag(ped);
            Assert.IsFalse(ghost.gameObject.activeSelf, "Drag ghost hides after releasing.");
            yield return WaitUntil(() => _inventory.ItemCount == 5, 3f);
            yield return null;
            Assert.AreEqual(5, _inventory.ItemCount, "Dragging a slot outside the panel drops exactly that item.");
            Assert.IsFalse(_inventory.HasItem("water_sprayer"), "The dragged item (Water Sprayer) was dropped.");
            Assert.AreEqual("Storm Staff", _inventory.SelectedItem.DisplayName, "Selected hand moves to the next item after the dropped one.");
            Assert.AreEqual(5, window.VisibleGearSlotCount);
            Assert.AreEqual("Storm Staff", TextAt(grid.Find("GearSlot_0"), "Name").text, "Grid refreshes after drag-out drop.");

            // Dragging the same slot and releasing inside the panel cancels (no drop).
            Transform slot0Again = grid.Find("GearSlot_0");
            var pedInside = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, ((RectTransform)slot0Again).position) };
            drag.OnBeginDrag(pedInside);
            pedInside.position = RectTransformUtility.WorldToScreenPoint(null, (Vector2)((RectTransform)panel).position);
            drag.OnEndDrag(pedInside);
            yield return null;
            yield return null;
            Assert.AreEqual(5, _inventory.ItemCount, "Releasing inside the panel cancels the drag.");

            // Dragging an empty storage slot (no item) out of the panel must not crash or drop anything.
            Transform emptySlot = grid.Find("GearSlot_15");
            var emptyPed = new PointerEventData(EventSystem.current) { position = Vector2.zero };
            var emptyDrag = emptySlot.GetComponent<InventorySlotDragHandler>();
            emptyDrag.OnBeginDrag(emptyPed);
            emptyDrag.OnDrag(emptyPed);
            emptyDrag.OnEndDrag(emptyPed);
            yield return null;
            yield return null;
            Assert.AreEqual(5, _inventory.ItemCount, "Dragging an empty slot does nothing.");

            window.ClickClose();
            yield return null;
        }

        [UnityTest]
        public IEnumerator ClickingGearSlot_SelectsHeldItem_OnServer_AndUpdatesHandSlots()
        {
            StartHost();
            yield return WaitForPlayer();
            SeedRichInventory();
            yield return null;
            InventoryWindow window = InventoryWindow.Instance;
            Transform panel = Panel();
            Press(_keyboard.tabKey);
            yield return WaitUntil(() => window.IsOpen, 3f);
            Release(_keyboard.tabKey);
            yield return null;

            Transform grid = panel.Find(InventoryWindow.GearGridName);
            Transform slot1 = grid.Find("GearSlot_1");
            Assert.AreEqual("Storm Staff", TextAt(slot1, "Name").text);
            var ped = new PointerEventData(EventSystem.current);
            slot1.GetComponent<InventorySlotDragHandler>().OnPointerClick(ped);
            yield return WaitUntil(() => _inventory.SelectedItem != null && _inventory.SelectedItem.DisplayName == "Storm Staff", 3f);
            yield return null;

            Assert.AreEqual(1, _inventory.SelectedIndex, "Clicking the slot selects that carried item on the server.");
            Transform character = panel.Find(InventoryWindow.CharacterPanelName);
            Assert.AreEqual("Storm Staff", TextAt(character.Find(InventoryWindow.HandSlotLeftName), "Name").text, "Left hand follows the selected item.");
            Assert.AreEqual("Mana Root Ring", TextAt(character.Find(InventoryWindow.HandSlotRightName), "Name").text, "Right hand shows the next item in cycle order.");
            Assert.AreEqual("Selected: Storm Staff", TextAt(panel, InventoryWindow.HandTextName).text);
            Assert.IsTrue(ButtonAt(panel, InventoryWindow.UseButtonName).interactable, "Selected active item is usable with mana 60 >= 30.");

            // Clicking an empty storage slot does nothing (selection unchanged).
            Transform emptySlot = grid.Find("GearSlot_15");
            emptySlot.GetComponent<InventorySlotDragHandler>().OnPointerClick(ped);
            yield return null;
            yield return null;
            Assert.AreEqual("Storm Staff", _inventory.SelectedItem.DisplayName, "Empty slot click keeps the selection.");

            window.ClickClose();
            yield return null;
        }

        [UnityTest]
        public IEnumerator DungeonLoot_RelicsAndParts_AppearAsStorageSlots_WithIconsAndCounts_AndRefreshLive()
        {
            StartHost();
            yield return WaitForPlayer();
            InventoryWindow window = InventoryWindow.Instance;
            Transform panel = Panel();
            window.Open(_inventory);
            yield return null;
            Assert.IsTrue(window.IsOpen);
            Assert.AreEqual(0, window.VisibleGearSlotCount);
            Assert.AreEqual(0, window.VisibleLootSlotCount);
            Assert.AreEqual(0, window.VisibleSlotCount);
            Assert.IsTrue(TextAt(panel, InventoryWindow.EmptyGearTextName).gameObject.activeSelf);

            // Simulate dungeon pickups arriving on the server while the window is already open.
            Assert.IsTrue(_inventory.ServerAddRelic(1));
            Assert.IsTrue(_inventory.ServerAddRelic(1));
            Assert.IsTrue(_inventory.ServerAddRelic(2));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.ManaSlimeGel, 2));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.StormFeather, 1));
            Assert.IsTrue(_inventory.ServerAddMonsterPart(MonsterPartKind.WaterCrabShell, 1));
            yield return null;
            yield return null;

            Transform grid = panel.Find(InventoryWindow.GearGridName);
            Assert.AreEqual(0, window.VisibleGearSlotCount, "No gear yet.");
            Assert.AreEqual(5, window.VisibleLootSlotCount, "3 relic stacks (floor 1 x2, floor 2 x1) + 3 monster part stacks.");
            Assert.AreEqual(5, window.VisibleSlotCount, "Loot occupies real storage slots in the grid.");
            Assert.IsFalse(TextAt(panel, InventoryWindow.EmptyGearTextName).gameObject.activeSelf, "Empty message hides once loot fills the grid.");

            Transform relic1 = grid.Find("GearSlot_0");
            Assert.AreEqual("Relic Floor 1", TextAt(relic1, "Name").text, "Relics are shown as their own loot slot.");
            Assert.AreEqual("x2  |  +60 special", TextAt(relic1, "Details").text, "Relic stack shows count + resale value.");
            Assert.AreEqual(UiTheme.Sprite(InventoryWindow.RelicSlotIcon), ImageAt(relic1, "Icon").sprite, "Relic slot has its icon.");
            Assert.IsTrue(ImageAt(relic1, "Icon").enabled);
            Assert.AreEqual(UiTheme.Sprite("panel_slot"), relic1.GetComponent<Image>().sprite, "Loot slot uses the themed storage slot sprite.");

            Transform relic2 = grid.Find("GearSlot_1");
            Assert.AreEqual("Relic Floor 2", TextAt(relic2, "Name").text);
            Assert.AreEqual("x1  |  +50 special", TextAt(relic2, "Details").text);

            Transform gel = grid.Find("GearSlot_2");
            Assert.AreEqual("Mana Slime Gel", TextAt(gel, "Name").text);
            Assert.AreEqual("x2  |  1.0 kg", TextAt(gel, "Details").text);
            Assert.AreEqual(UiTheme.Sprite("icon_mana"), ImageAt(gel, "Icon").sprite);

            Transform feather = grid.Find("GearSlot_3");
            Assert.AreEqual("Storm Feather", TextAt(feather, "Name").text);
            Assert.AreEqual("x1  |  0.3 kg", TextAt(feather, "Details").text);
            Assert.AreEqual(UiTheme.Sprite("icon_special"), ImageAt(feather, "Icon").sprite);

            Transform shell = grid.Find("GearSlot_4");
            Assert.AreEqual("Water Crab Shell", TextAt(shell, "Name").text);
            Assert.AreEqual("x1  |  0.8 kg", TextAt(shell, "Details").text);
            Assert.AreEqual(UiTheme.Sprite("icon_hp"), ImageAt(shell, "Icon").sprite);

            // Gear still comes first and loot shifts right/down in the same grid, live.
            // Water Sprayer (3 kg) fits alongside the 6.55 kg of loot (capacity 10).
            Assert.AreEqual(ItemActionResult.Ok, _inventory.ServerBuy(ShopOfferKind.Gear, "water_sprayer"));
            yield return null;
            yield return null;
            Assert.AreEqual(1, window.VisibleGearSlotCount);
            Assert.AreEqual(5, window.VisibleLootSlotCount);
            Assert.AreEqual(6, window.VisibleSlotCount);
            Assert.AreEqual("Water Sprayer", TextAt(grid.Find("GearSlot_0"), "Name").text, "Gear stays at the front of the grid.");
            Assert.AreEqual("Relic Floor 1", TextAt(grid.Find("GearSlot_1"), "Name").text, "Loot slots follow the gear stacks.");

            // Loot slots are not hand-selectable and cannot be dragged out to drop.
            int selectedBefore = _inventory.SelectedIndex;
            string selectedId = _inventory.SelectedItem != null ? _inventory.SelectedItem.Id : null;
            var ped = new PointerEventData(EventSystem.current);
            InventorySlotDragHandler lootHandler = grid.Find("GearSlot_1").GetComponent<InventorySlotDragHandler>();
            lootHandler.OnPointerClick(ped);
            lootHandler.OnBeginDrag(ped);
            yield return null;
            yield return null;
            Assert.AreEqual(selectedBefore, _inventory.SelectedIndex, "Clicking a loot slot does not change the selected hand item.");
            Assert.AreEqual(selectedId, _inventory.SelectedItem != null ? _inventory.SelectedItem.Id : null);
            GameObject ghost = GameObject.Find("InventoryDragGhost");
            Assert.IsTrue(ghost == null || !ghost.activeSelf, "Loot slots do not start a drag ghost.");

            // Selling / clearing loot removes the slots on the next frame.
            Assert.AreEqual(3, _inventory.ServerClearRelics());
            Assert.AreEqual(4, _inventory.ServerClearMonsterParts(), "2 gels + 1 feather + 1 shell = 4 parts removed.");
            yield return null;
            yield return null;
            Assert.AreEqual(0, window.VisibleLootSlotCount, "Cleared loot disappears from the grid.");
            Assert.AreEqual(1, window.VisibleSlotCount, "Only the gear stack remains.");
            Assert.AreEqual(string.Empty, TextAt(grid.Find("GearSlot_1"), "Name").text, "Freed loot slot is empty again.");
            Assert.IsFalse(ImageAt(grid.Find("GearSlot_1"), "Icon").enabled);

            window.ClickClose();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_farmGo != null) UnityEngine.Object.Destroy(_farmGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            foreach (InventoryWindow window in UnityEngine.Object.FindObjectsByType<InventoryWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (window != null) UnityEngine.Object.Destroy(window.gameObject);
            }

            foreach (ShopWindow shop in UnityEngine.Object.FindObjectsByType<ShopWindow>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (shop != null) UnityEngine.Object.Destroy(shop.gameObject);
            }

            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(leftover.gameObject);
            }

            FarmManager leftoverFarm = UnityEngine.Object.FindFirstObjectByType<FarmManager>();
            if (leftoverFarm != null) UnityEngine.Object.Destroy(leftoverFarm.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }
    }
}
