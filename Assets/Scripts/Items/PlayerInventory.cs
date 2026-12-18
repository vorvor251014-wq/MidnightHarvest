using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative per-player inventory, hand slot, mana, stamina, mana potions and bag
    /// level for Midnight Harvest (Plan 5). Lives on the NetworkPlayer prefab; the server owns
    /// every NetworkVariable/NetworkList and runs ServerTick (regen, drain, passive pulses).
    /// Clients only send owner intents through [ServerRpc] and read replicated state.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed partial class PlayerInventory : NetworkBehaviour
    {
        [SerializeField] private float startingMana = ItemRules.MaxMana;
        [SerializeField] private float startingStamina = ItemRules.MaxStamina;
        [SerializeField] private int startingManaPotions = 0;

        private readonly NetworkList<CarriedItem> _items = new NetworkList<CarriedItem>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkList<CarriedRelic> _relics = new NetworkList<CarriedRelic>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkList<CarriedMonsterPart> _parts = new NetworkList<CarriedMonsterPart>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _selectedIndex = new NetworkVariable<int>(
            -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> _mana = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> _stamina = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _manaPotions = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _bagLevel = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private FarmManager _farm;
        private EconomyManager _economy;
        private bool _sprinting;
        private float _timeSinceDrain;
        private float _pulseTimer;

        public int ItemCount => _items.Count;

        public int RelicCount => _relics.Count;

        public float RelicWeight => RelicCount * DungeonRules.RelicWeight;

        public int PartStackCount => _parts.Count;

        public int MonsterPartCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _parts.Count; i++)
                {
                    total += _parts[i].Count;
                }

                return total;
            }
        }

        public float MonsterPartsWeight
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < _parts.Count; i++)
                {
                    total += MonsterRules.PartWeight(_parts[i].PartKind) * _parts[i].Count;
                }

                return total;
            }
        }

        public int RelicValue
        {
            get
            {
                int total = 0;
                for (int i = 0; i < _relics.Count; i++)
                {
                    total += DungeonRules.RelicSellValue(_relics[i].Floor);
                }

                return total;
            }
        }

        public int SelectedIndex => _selectedIndex.Value;

        public float Weight
        {
            get
            {
                float total = Mathf.Max(0, _manaPotions.Value) * ItemRules.ManaPotionWeight;
                for (int i = 0; i < _items.Count; i++)
                {
                    ItemDefinition item = ItemDatabase.FindByIndex(_items[i].ItemIndex);
                    if (item != null)
                    {
                        total += Mathf.Max(0f, item.Weight);
                    }
                }

                total += RelicWeight;
                total += MonsterPartsWeight;
                return total;
            }
        }

        public float Capacity => ItemRules.CapacityFor(_bagLevel.Value);

        public int BagLevel => _bagLevel.Value;

        public float Mana => _mana.Value;

        public float MaxMana => ItemRules.MaxMana;

        public float Stamina => _stamina.Value;

        public float MaxStamina => ItemRules.MaxStamina;

        public int ManaPotions => _manaPotions.Value;

        public float PassiveManaRegenBonus
        {
            get
            {
                float bonus = 0f;
                for (int i = 0; i < _items.Count; i++)
                {
                    ItemDefinition item = ItemDatabase.FindByIndex(_items[i].ItemIndex);
                    if (item != null && item.Type == ItemType.Passive)
                    {
                        bonus += Mathf.Max(0f, item.ManaRegenBonus);
                    }
                }

                return bonus;
            }
        }

        public bool CanSprint => ItemRules.CanSprint(_stamina.Value);

        public bool CanJump => ItemRules.CanJump(_stamina.Value, Weight, Capacity);

        public bool IsSprinting => _sprinting;

        public FarmManager BoundFarm => _farm;

        public EconomyManager BoundEconomy => _economy;

        public ItemDefinition SelectedItem
        {
            get
            {
                int index = _selectedIndex.Value;
                if (index < 0 || index >= _items.Count)
                {
                    return null;
                }

                return GetItem(index);
            }
        }

        public void ConfigureServer(float newStartingMana, float newStartingStamina, int newStartingManaPotions = 0)
        {
            startingMana = Mathf.Clamp(newStartingMana, 0f, ItemRules.MaxMana);
            startingStamina = Mathf.Clamp(newStartingStamina, 0f, ItemRules.MaxStamina);
            startingManaPotions = Mathf.Max(0, newStartingManaPotions);
        }

        public void BindFarm(FarmManager farm)
        {
            _farm = farm;
        }

        public void BindEconomy(EconomyManager economy)
        {
            _economy = economy;
        }

        public ItemDefinition GetItem(int index)
        {
            if (index < 0 || index >= _items.Count)
            {
                return null;
            }

            return ItemDatabase.FindByIndex(_items[index].ItemIndex);
        }

        public int GetRelicFloor(int index)
        {
            if (index < 0 || index >= _relics.Count)
            {
                return 0;
            }

            return _relics[index].Floor;
        }

        public bool ServerAddRelic(int floor)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            int clamped = Mathf.Clamp(floor, 1, DungeonRules.FloorCount);
            _relics.Add(new CarriedRelic(clamped));
            return true;
        }

        public int ServerClearRelics()
        {
            if (!IsSpawned || !IsServer)
            {
                return 0;
            }

            int count = _relics.Count;
            if (count > 0)
            {
                _relics.Clear();
            }

            return count;
        }

        public MonsterPartKind GetPartKind(int index)
        {
            if (index < 0 || index >= _parts.Count)
            {
                return MonsterPartKind.None;
            }

            return _parts[index].PartKind;
        }

        public int GetPartCount(int index)
        {
            if (index < 0 || index >= _parts.Count)
            {
                return 0;
            }

            return _parts[index].Count;
        }

        public int CountOfPart(MonsterPartKind kind)
        {
            if (kind == MonsterPartKind.None)
            {
                return 0;
            }

            int total = 0;
            for (int i = 0; i < _parts.Count; i++)
            {
                if (_parts[i].PartKind == kind)
                {
                    total += _parts[i].Count;
                }
            }

            return total;
        }

        public bool ServerAddMonsterPart(MonsterPartKind kind, int count)
        {
            if (!IsSpawned || !IsServer || kind == MonsterPartKind.None || count <= 0)
            {
                return false;
            }

            for (int i = 0; i < _parts.Count; i++)
            {
                if (_parts[i].PartKind == kind)
                {
                    int next = Mathf.Min(ushort.MaxValue, _parts[i].Count + count);
                    _parts[i] = new CarriedMonsterPart(kind, next);
                    return true;
                }
            }

            _parts.Add(new CarriedMonsterPart(kind, count));
            return true;
        }

        public int ServerClearMonsterParts()
        {
            if (!IsSpawned || !IsServer)
            {
                return 0;
            }

            int units = MonsterPartCount;
            if (_parts.Count > 0)
            {
                _parts.Clear();
            }

            return units;
        }

        /// <summary>Plan 7: left-behind bodies lose everything carried (gear/relics/parts/potions); bag level, mana and stamina stay.</summary>
        public bool ServerDropAllCarried()
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            _items.Clear();
            _relics.Clear();
            _parts.Clear();
            _selectedIndex.Value = -1;
            _manaPotions.Value = 0;
            _sprinting = false;
            _timeSinceDrain = 0f;
            return true;
        }

        public float ServerDrainMana(float amount)
        {
            if (!IsSpawned || !IsServer || amount <= 0f)
            {
                return 0f;
            }

            float drained = Mathf.Min(_mana.Value, amount);
            _mana.Value = Mathf.Max(0f, _mana.Value - drained);
            return drained;
        }

        public string GetItemId(int index)
        {
            ItemDefinition item = GetItem(index);
            return item != null ? item.Id : string.Empty;
        }

        public bool HasItem(string itemId)
        {
            if (string.IsNullOrEmpty(itemId))
            {
                return false;
            }

            for (int i = 0; i < _items.Count; i++)
            {
                ItemDefinition item = ItemDatabase.FindByIndex(_items[i].ItemIndex);
                if (item != null && string.Equals(item.Id, itemId, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            ResetToStartingState();
        }

        /// <summary>Server-only round reset (Plan 6.5): clears items/relics and restores starting stats.</summary>
        public bool ServerResetForNewRound()
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            ResetToStartingState();
            return true;
        }

        /// <summary>Plan 9: snapshot of carried items (by id), relics, parts and stats for one player slot.</summary>
        public SavePlayerDto CaptureSave(int slot)
        {
            var dto = new SavePlayerDto
            {
                Slot = Mathf.Max(0, slot),
                SelectedIndex = _selectedIndex.Value,
                Mana = _mana.Value,
                Stamina = _stamina.Value,
                ManaPotions = _manaPotions.Value,
                BagLevel = _bagLevel.Value,
            };
            for (int i = 0; i < _items.Count; i++)
            {
                string id = GetItemId(i);
                if (!string.IsNullOrEmpty(id))
                {
                    dto.ItemIds.Add(id);
                }
            }

            for (int i = 0; i < _relics.Count; i++)
            {
                dto.RelicFloors.Add(_relics[i].Floor);
            }

            for (int i = 0; i < _parts.Count; i++)
            {
                dto.Parts.Add(new SavePartDto { Kind = _parts[i].PartKind, Count = _parts[i].Count });
            }

            return dto;
        }

        /// <summary>Server-only (Plan 9): restore carried state. Unknown/duplicate item ids are skipped.</summary>
        public bool ServerRestoreState(SavePlayerDto state)
        {
            if (!IsSpawned || !IsServer || state == null)
            {
                return false;
            }

            ResetToStartingState();
            if (state.ItemIds != null)
            {
                var seen = new HashSet<string>(StringComparer.Ordinal);
                for (int i = 0; i < state.ItemIds.Count; i++)
                {
                    string id = state.ItemIds[i];
                    if (string.IsNullOrEmpty(id) || !seen.Add(id))
                    {
                        continue;
                    }

                    int index = ItemDatabase.IndexOf(id);
                    if (index < 0)
                    {
                        continue;
                    }

                    _items.Add(new CarriedItem(index));
                }
            }

            if (_items.Count == 0 || state.SelectedIndex < 0)
            {
                _selectedIndex.Value = -1;
            }
            else
            {
                _selectedIndex.Value = Mathf.Min(state.SelectedIndex, _items.Count - 1);
            }

            _mana.Value = ClampFinite(state.Mana, 0f, ItemRules.MaxMana, startingMana);
            _stamina.Value = ClampFinite(state.Stamina, 0f, ItemRules.MaxStamina, startingStamina);
            _manaPotions.Value = Mathf.Max(0, state.ManaPotions);
            _bagLevel.Value = Mathf.Clamp(state.BagLevel, 0, ItemRules.MaxBagLevel);
            if (state.RelicFloors != null)
            {
                for (int i = 0; i < state.RelicFloors.Count; i++)
                {
                    ServerAddRelic(state.RelicFloors[i]);
                }
            }

            if (state.Parts != null)
            {
                for (int i = 0; i < state.Parts.Count; i++)
                {
                    SavePartDto part = state.Parts[i];
                    if (part != null)
                    {
                        ServerAddMonsterPart(part.Kind, part.Count);
                    }
                }
            }

            return true;
        }

        private static float ClampFinite(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return Mathf.Clamp(fallback, min, max);
            }

            return Mathf.Clamp(value, min, max);
        }

        private void ResetToStartingState()
        {
            _items.Clear();
            _relics.Clear();
            _parts.Clear();
            _selectedIndex.Value = -1;
            _mana.Value = Mathf.Clamp(startingMana, 0f, ItemRules.MaxMana);
            _stamina.Value = Mathf.Clamp(startingStamina, 0f, ItemRules.MaxStamina);
            _manaPotions.Value = Mathf.Max(0, startingManaPotions);
            _bagLevel.Value = 0;
            _sprinting = false;
            _timeSinceDrain = 0f;
            _pulseTimer = 0f;
        }

        public override void OnNetworkDespawn()
        {
            _farm = null;
            _economy = null;
            _sprinting = false;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                ServerTick(dt);
            }
        }

        public void ServerTick(float dt)
        {
            if (!IsSpawned || !IsServer || dt <= 0f)
            {
                return;
            }

            _mana.Value = ItemRules.NextMana(_mana.Value, ItemRules.MaxMana, dt, PassiveManaRegenBonus);

            if (_sprinting)
            {
                _stamina.Value = ItemRules.DrainSprint(_stamina.Value, dt, Weight, Capacity);
                _timeSinceDrain = 0f;
                if (_stamina.Value <= 0f)
                {
                    _sprinting = false;
                }
            }
            else
            {
                _timeSinceDrain += dt;
                if (_timeSinceDrain >= ItemRules.StaminaRegenDelaySeconds)
                {
                    _stamina.Value = ItemRules.RegenStamina(_stamina.Value, ItemRules.MaxStamina, dt);
                }
            }

            TickPassivePulses(dt);
        }

        private void TickPassivePulses(float dt)
        {
            ItemDefinition pulseItem = null;
            for (int i = 0; i < _items.Count; i++)
            {
                ItemDefinition item = ItemDatabase.FindByIndex(_items[i].ItemIndex);
                if (item != null && item.Type == ItemType.Passive && item.Effect == ItemEffectKind.WaterNearbyPulse)
                {
                    pulseItem = item;
                    break;
                }
            }

            if (pulseItem == null)
            {
                _pulseTimer = 0f;
                return;
            }

            if (pulseItem.Interval <= 0f)
            {
                return;
            }

            _pulseTimer += dt;
            while (_pulseTimer >= pulseItem.Interval)
            {
                _pulseTimer -= pulseItem.Interval;
                TryPulse(pulseItem);
            }
        }

        private bool TryPulse(ItemDefinition item)
        {
            if (_mana.Value + ItemRules.WeightEpsilon < item.ManaCost)
            {
                return false;
            }

            FarmManager farm = EnsureFarm();
            if (farm == null || !farm.IsFarmOpen)
            {
                return false;
            }

            int plotIndex = FindSeededPlotInRadius(farm, item.Radius);
            if (plotIndex < 0)
            {
                return false;
            }

            if (farm.ServerApplyAction(plotIndex, FarmAction.Water, OwnerClientId) != FarmActionResult.Ok)
            {
                return false;
            }

            _mana.Value = Mathf.Max(0f, _mana.Value - item.ManaCost);
            ApplyRingRoots(item);
            return true;
        }

        private int FindSeededPlotInRadius(FarmManager farm, float radius)
        {
            int best = -1;
            float bestSqr = Mathf.Max(0f, radius) * Mathf.Max(0f, radius);
            Vector3 origin = transform.position;
            foreach (FarmPlotView view in FindObjectsByType<FarmPlotView>(FindObjectsSortMode.None))
            {
                if (view == null)
                {
                    continue;
                }

                int index = view.PlotIndex;
                if (index < 0 || index >= farm.PlotCount)
                {
                    continue;
                }

                if (farm.GetPlot(index).Stage != FarmPlotStage.Seeded)
                {
                    continue;
                }

                float sqr = (view.transform.position - origin).sqrMagnitude;
                if (sqr <= bestSqr)
                {
                    bestSqr = sqr;
                    best = index;
                }
            }

            return best;
        }

        public void RequestCycleSelection()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestCycleSelectionServerRpc();
        }

        [ServerRpc]
        private void RequestCycleSelectionServerRpc()
        {
            ServerCycleSelection();
        }

        /// <summary>Client intent: select the carried gear item at the given inventory index (clicking a slot in the Inventory grid).</summary>
        public void RequestSelectItem(int itemIndex)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening || itemIndex < 0)
            {
                return;
            }

            RequestSelectItemServerRpc(itemIndex);
        }

        [ServerRpc]
        private void RequestSelectItemServerRpc(int itemIndex)
        {
            ServerSelectItem(itemIndex);
        }

        /// <summary>Server-authoritative selection of one carried gear item (0..ItemCount-1).</summary>
        public ItemActionResult ServerSelectItem(int itemIndex)
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            if (itemIndex < 0 || itemIndex >= _items.Count)
            {
                return ItemActionResult.NoSelection;
            }

            _selectedIndex.Value = itemIndex;
            return ItemActionResult.Ok;
        }

        public ItemActionResult ServerCycleSelection()
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            int count = _items.Count;
            if (count == 0)
            {
                _selectedIndex.Value = -1;
                return ItemActionResult.Ok;
            }

            int current = _selectedIndex.Value;
            _selectedIndex.Value = current < 0 ? 0 : (current + 1) % count;
            return ItemActionResult.Ok;
        }

        public void RequestDropSelected()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestDropSelectedServerRpc();
        }

        [ServerRpc]
        private void RequestDropSelectedServerRpc()
        {
            ServerDropSelected();
        }

        /// <summary>Client intent: drop the carried gear item at the given inventory index (drag-out from the Inventory grid).</summary>
        public void RequestDropItem(int itemIndex)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening || itemIndex < 0)
            {
                return;
            }

            RequestDropItemServerRpc(itemIndex);
        }

        [ServerRpc]
        private void RequestDropItemServerRpc(int itemIndex)
        {
            ServerDropItem(itemIndex);
        }

        /// <summary>Server-authoritative drop of one specific carried gear item (used by drag-out in the Inventory grid).</summary>
        public ItemActionResult ServerDropItem(int itemIndex)
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            if (itemIndex < 0 || itemIndex >= _items.Count)
            {
                return ItemActionResult.NoSelection;
            }

            _items.RemoveAt(itemIndex);
            int count = _items.Count;
            int selected = _selectedIndex.Value;
            if (count == 0)
            {
                _selectedIndex.Value = -1;
            }
            else if (selected == itemIndex)
            {
                _selectedIndex.Value = Mathf.Min(itemIndex, count - 1);
            }
            else if (selected > itemIndex)
            {
                _selectedIndex.Value = selected - 1;
            }

            return ItemActionResult.Ok;
        }

        public ItemActionResult ServerDropSelected()
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            int index = _selectedIndex.Value;
            if (index < 0 || index >= _items.Count)
            {
                return ItemActionResult.NoSelection;
            }

            _items.RemoveAt(index);
            int count = _items.Count;
            if (count == 0)
            {
                _selectedIndex.Value = -1;
            }
            else if (_selectedIndex.Value >= count)
            {
                _selectedIndex.Value = count - 1;
            }

            return ItemActionResult.Ok;
        }

        public void RequestUseSelected()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestUseSelectedServerRpc();
        }

        [ServerRpc]
        private void RequestUseSelectedServerRpc()
        {
            ServerUseSelected();
        }

        public ItemActionResult ServerUseSelected()
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            int index = _selectedIndex.Value;
            if (index < 0 || index >= _items.Count)
            {
                return ItemActionResult.NoSelection;
            }

            ItemDefinition item = SelectedItem;
            if (item == null)
            {
                return ItemActionResult.InvalidItem;
            }

            ItemActionResult check = ItemRules.CheckUseActive(item, _mana.Value);
            if (check != ItemActionResult.Ok)
            {
                return check;
            }

            switch (item.Effect)
            {
                case ItemEffectKind.HarvestAll:
                    return ServerUseFarmArea(item, FarmAction.Harvest, FarmPlotStage.Grown);
                case ItemEffectKind.WaterAll:
                    return ServerUseFarmArea(item, FarmAction.Water, FarmPlotStage.Seeded);
                case ItemEffectKind.ManaSiphon:
                    return ServerUseManaSiphon(item);
                case ItemEffectKind.GustBurst:
                    return ServerUseGustBurst(item);
                case ItemEffectKind.CompostParts:
                    return ServerUseCompostParts(item);
                default:
                    return ItemActionResult.InvalidItem;
            }
        }

        private ItemActionResult ServerUseFarmArea(ItemDefinition item, FarmAction action, FarmPlotStage stage)
        {
            FarmManager farm = EnsureFarm();
            if (farm == null)
            {
                return ItemActionResult.NoFarm;
            }

            if (!farm.IsFarmOpen)
            {
                return ItemActionResult.FarmClosed;
            }

            int affected = 0;
            for (int i = 0; i < farm.PlotCount; i++)
            {
                if (farm.GetPlot(i).Stage != stage)
                {
                    continue;
                }

                if (farm.ServerApplyAction(i, action, OwnerClientId) == FarmActionResult.Ok)
                {
                    affected++;
                }
            }

            if (affected == 0)
            {
                return ItemActionResult.NothingToDo;
            }

            _mana.Value = Mathf.Max(0f, _mana.Value - item.ManaCost);
            ApplyAreaSkill(item.Effect);
            return ItemActionResult.Ok;
        }

        public void RequestUseManaPotion()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestUseManaPotionServerRpc();
        }

        [ServerRpc]
        private void RequestUseManaPotionServerRpc()
        {
            ServerUseManaPotion();
        }

        public ItemActionResult ServerUseManaPotion()
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            ItemActionResult check = ItemRules.CheckPotionUse(_manaPotions.Value, _mana.Value, ItemRules.MaxMana);
            if (check != ItemActionResult.Ok)
            {
                return check;
            }

            _manaPotions.Value -= 1;
            _mana.Value = ItemRules.NextManaAfterPotion(_mana.Value, ItemRules.MaxMana);
            return ItemActionResult.Ok;
        }

        public void RequestBuy(ShopOfferKind offerKind, string itemId = "")
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            int itemIndex = string.IsNullOrEmpty(itemId) ? -1 : ItemDatabase.IndexOf(itemId);
            RequestBuyServerRpc(offerKind, itemIndex);
        }

        [ServerRpc]
        private void RequestBuyServerRpc(ShopOfferKind offerKind, int itemIndex)
        {
            ServerBuyCore(offerKind, itemIndex, false);
        }

        public void RequestBuyWithSpecialMoney(ShopOfferKind offerKind, string itemId = "")
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            int itemIndex = string.IsNullOrEmpty(itemId) ? -1 : ItemDatabase.IndexOf(itemId);
            RequestBuyWithSpecialMoneyServerRpc(offerKind, itemIndex);
        }

        [ServerRpc]
        private void RequestBuyWithSpecialMoneyServerRpc(ShopOfferKind offerKind, int itemIndex)
        {
            ServerBuyCore(offerKind, itemIndex, true);
        }

        public ItemActionResult ServerBuy(ShopOfferKind offerKind, string itemId = "")
        {
            int itemIndex = string.IsNullOrEmpty(itemId) ? -1 : ItemDatabase.IndexOf(itemId);
            return ServerBuyCore(offerKind, itemIndex, false);
        }

        // Plan 6 hook: the dungeon NPC sells items and mana potions for special money.
        public ItemActionResult ServerBuyWithSpecialMoney(ShopOfferKind offerKind, string itemId = "")
        {
            int itemIndex = string.IsNullOrEmpty(itemId) ? -1 : ItemDatabase.IndexOf(itemId);
            return ServerBuyCore(offerKind, itemIndex, true);
        }

        private ItemActionResult ServerBuyCore(ShopOfferKind offerKind, int itemIndex, bool useSpecialMoney)
        {
            if (!IsSpawned || !IsServer)
            {
                return ItemActionResult.NotServer;
            }

            if (offerKind != ShopOfferKind.Gear && offerKind != ShopOfferKind.ManaPotion && offerKind != ShopOfferKind.BagUpgrade)
            {
                return ItemActionResult.InvalidOffer;
            }

            EconomyManager economy = EnsureEconomy();
            if (economy == null)
            {
                return ItemActionResult.NoEconomy;
            }

            if (useSpecialMoney && !economy.InDungeon)
            {
                return ItemActionResult.NotInDungeon;
            }

            int available = useSpecialMoney ? economy.SpecialMoney : economy.Money;
            bool gameOver = economy.IsGameOver;

            switch (offerKind)
            {
                case ShopOfferKind.Gear:
                {
                    ItemDefinition item = ItemDatabase.FindByIndex(itemIndex);
                    if (item == null || item.Id.Length > 24)
                    {
                        return ItemActionResult.InvalidItem;
                    }

                    // Plan 8: crafted monster-skill charms (price 0) are not shop offers; never sell them.
                    if (item.Price <= 0)
                    {
                        return ItemActionResult.InvalidOffer;
                    }

                    ItemActionResult check = ItemRules.CheckGearPurchase(item, HasItem(item.Id), Weight, Capacity, available, gameOver);
                    if (check != ItemActionResult.Ok)
                    {
                        return check;
                    }

                    EconomyActionResult pay = Pay(economy, item.Price, useSpecialMoney);
                    if (pay != EconomyActionResult.Ok)
                    {
                        return MapEconomyResult(pay);
                    }

                    int storedIndex = ItemDatabase.IndexOf(item.Id);
                    if (storedIndex < 0)
                    {
                        return ItemActionResult.InvalidItem;
                    }

                    _items.Add(new CarriedItem(storedIndex));
                    if (_selectedIndex.Value < 0)
                    {
                        _selectedIndex.Value = _items.Count - 1;
                    }

                    return ItemActionResult.Ok;
                }

                case ShopOfferKind.ManaPotion:
                {
                    ItemActionResult check = ItemRules.CheckPotionPurchase(Weight, Capacity, available, gameOver);
                    if (check != ItemActionResult.Ok)
                    {
                        return check;
                    }

                    EconomyActionResult pay = Pay(economy, ItemRules.ManaPotionPrice, useSpecialMoney);
                    if (pay != EconomyActionResult.Ok)
                    {
                        return MapEconomyResult(pay);
                    }

                    _manaPotions.Value += 1;
                    return ItemActionResult.Ok;
                }

                case ShopOfferKind.BagUpgrade:
                {
                    ItemActionResult check = ItemRules.CheckBagUpgradePurchase(_bagLevel.Value, available, gameOver);
                    if (check != ItemActionResult.Ok)
                    {
                        return check;
                    }

                    EconomyActionResult pay = Pay(economy, ItemRules.BagUpgradePrice, useSpecialMoney);
                    if (pay != EconomyActionResult.Ok)
                    {
                        return MapEconomyResult(pay);
                    }

                    _bagLevel.Value += 1;
                    return ItemActionResult.Ok;
                }
            }

            return ItemActionResult.InvalidOffer;
        }

        private static EconomyActionResult Pay(EconomyManager economy, int price, bool useSpecialMoney)
        {
            if (price <= 0)
            {
                return EconomyActionResult.Ok;
            }

            return useSpecialMoney ? economy.ServerSpendSpecialMoney(price) : economy.ServerSpendMoney(price);
        }

        private static ItemActionResult MapEconomyResult(EconomyActionResult result)
        {
            switch (result)
            {
                case EconomyActionResult.Ok:
                    return ItemActionResult.Ok;
                case EconomyActionResult.InsufficientFunds:
                    return ItemActionResult.InsufficientFunds;
                case EconomyActionResult.GameOver:
                    return ItemActionResult.GameOver;
                case EconomyActionResult.NotInDungeon:
                    return ItemActionResult.NotInDungeon;
                case EconomyActionResult.NotServer:
                    return ItemActionResult.NotServer;
                default:
                    return ItemActionResult.InvalidOffer;
            }
        }

        public void NotifySprinting(bool sprinting)
        {
            if (!IsSpawned || !IsOwner || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            if (IsServer)
            {
                ServerSetSprinting(sprinting);
            }
            else
            {
                SetSprintingServerRpc(sprinting);
            }
        }

        [ServerRpc]
        private void SetSprintingServerRpc(bool sprinting)
        {
            ServerSetSprinting(sprinting);
        }

        public bool ServerSetSprinting(bool sprinting)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            _sprinting = sprinting;
            return true;
        }

        public void NotifyJump()
        {
            if (!IsSpawned || !IsOwner || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            if (IsServer)
            {
                ServerApplyJump();
            }
            else
            {
                RequestJumpServerRpc();
            }
        }

        [ServerRpc]
        private void RequestJumpServerRpc()
        {
            ServerApplyJump();
        }

        public bool ServerApplyJump()
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            float weight = Weight;
            float capacity = Capacity;
            if (!ItemRules.CanJump(_stamina.Value, weight, capacity))
            {
                return false;
            }

            _stamina.Value = ItemRules.SpendJump(_stamina.Value, weight, capacity);
            _timeSinceDrain = 0f;
            return true;
        }

        private FarmManager EnsureFarm()
        {
            if (_farm == null || !_farm.IsSpawned || _farm.NetworkManager != NetworkManager)
            {
                FarmManager found = FindSpawnedFarm();
                if (found != _farm)
                {
                    BindFarm(found);
                }
            }

            return _farm;
        }

        private EconomyManager EnsureEconomy()
        {
            if (_economy == null || !_economy.IsSpawned || _economy.NetworkManager != NetworkManager)
            {
                EconomyManager found = FindSpawnedEconomy();
                if (found != _economy)
                {
                    BindEconomy(found);
                }
            }

            return _economy;
        }

        private FarmManager FindSpawnedFarm()
        {
            foreach (FarmManager candidate in FindObjectsByType<FarmManager>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                {
                    return candidate;
                }
            }

            return null;
        }

        private EconomyManager FindSpawnedEconomy()
        {
            foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
