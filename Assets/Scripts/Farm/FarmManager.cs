using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative farm for Midnight Harvest (Plan 3). The server owns all plot state
    /// (NetworkList) and team stocks (NetworkVariables); clients only send interact intent through
    /// RequestInteractServerRpc and read the replicated state. The farm is closed at night and
    /// watered plots ripen when DayNightCycle raises PhaseChanged for NightToDay. Daily seed and
    /// fertilizer supplies are FARM-PLACEHOLDER grants until Plan 4/8 replace them.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class FarmManager : NetworkBehaviour
    {
        [SerializeField] private int plotCount = FarmRules.DefaultPlotCount;
        [SerializeField] private bool autoSupplySeeds = true;
        [SerializeField] private bool autoSupplyFertilizer = true;
        [SerializeField] private int dailySeedSupply = FarmRules.TemporaryDailySeedSupply;
        [SerializeField] private int dailyFertilizerSupply = FarmRules.TemporaryDailyFertilizerSupply;
        [SerializeField] private int initialUnlockedFields = -1;
        // Owner feedback: every new run starts with 10 rice seeds in the team stock (was 8).
        [SerializeField] private int startingSeeds = FarmRules.StartingSeedSupply;

        private readonly NetworkList<FarmPlotState> _plots = new NetworkList<FarmPlotState>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _seedStock = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _fertilizerStock = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _riceStock = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _seized = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _unlockedFields = new NetworkVariable<int>(
            FarmRules.InitialUnlockedFieldCount, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private DayNightCycle _cycle;

        public int PlotCount => _plots.Count > 0 ? _plots.Count : Mathf.Clamp(plotCount, 1, FarmRules.MaxPlotCount);

        /// <summary>Total number of fields on this board (11 on the standard 184-square board).</summary>
        public int FieldCount => Mathf.Clamp(FarmRules.FieldsForSquareCount(PlotCount), 1, FarmRules.FieldCount);

        public int SeedStock => _seedStock.Value;

        public int FertilizerStock => _fertilizerStock.Value;

        public int RiceStock => _riceStock.Value;

        /// <summary>Number of unlocked FIELDS (Field 1 is always free; 1..11).</summary>
        public int UnlockedFieldCount => Mathf.Clamp(_unlockedFields.Value, 1, FieldCount);

        /// <summary>Number of unlocked (usable) squares = all squares of the unlocked fields.</summary>
        public int UnlockedPlotCount => Mathf.Min(PlotCount, FarmRules.UnlockedSquaresForFields(UnlockedFieldCount));

        public int LockedPlotCount => Mathf.Max(0, PlotCount - UnlockedPlotCount);

        /// <summary>0-based index of the next field that can be bought, or -1 when every field is open.</summary>
        public int NextUnlockFieldIndex => UnlockedFieldCount < FieldCount ? UnlockedFieldCount : -1;

        /// <summary>First locked square (0-based), or -1 when every field is open.</summary>
        public int NextUnlockPlotIndex => CanExpand ? UnlockedPlotCount : -1;

        /// <summary>Price of the next field (0 when every field is already unlocked).</summary>
        public int NextUnlockCost => CanExpand ? FarmRules.FieldUnlockCost(UnlockedFieldCount) : 0;

        public bool CanExpand => UnlockedFieldCount < FieldCount;

        public DayNightCycle BoundCycle => _cycle;

        public bool IsSeized => _seized.Value;

        public bool IsFarmOpen => !_seized.Value && (_cycle == null || !_cycle.IsSpawned || _cycle.CurrentPhase == DayNightPhase.Day);

        public event Action<FarmPlotChange> PlotChanged;

        public event Action<FarmHarvest> Harvested;

        public event Action<int> PlotsUnlockedChanged;

        public void ConfigureServer(
            int newPlotCount,
            bool supplySeeds,
            bool supplyFertilizer,
            int seedSupply = FarmRules.TemporaryDailySeedSupply,
            int fertilizerSupply = FarmRules.TemporaryDailyFertilizerSupply,
            int unlockedFields = -1)
        {
            plotCount = newPlotCount;
            autoSupplySeeds = supplySeeds;
            autoSupplyFertilizer = supplyFertilizer;
            dailySeedSupply = seedSupply;
            dailyFertilizerSupply = fertilizerSupply;
            initialUnlockedFields = unlockedFields;
            // ConfigureServer is the test/admin path: explicit supply on = seeds start at
            // seedSupply; explicit supply off = no starter seeds either.
            startingSeeds = supplySeeds ? Mathf.Max(0, seedSupply) : 0;
        }

        /// <summary>True when the square's field is unlocked (the whole Field 1 is free at start).</summary>
        public bool IsFieldUnlocked(int fieldIndex)
        {
            return fieldIndex >= 0 && fieldIndex < FieldCount && fieldIndex < UnlockedFieldCount;
        }

        public bool IsPlotUnlocked(int plotIndex)
        {
            if (plotIndex < 0 || plotIndex >= PlotCount)
            {
                return false;
            }

            return IsFieldUnlocked(FarmRules.FieldIndexForSquare(plotIndex));
        }

        private int ResolveInitialUnlockedFields(int count)
        {
            int fieldsForBoard = Mathf.Clamp(FarmRules.FieldsForSquareCount(count), 1, FarmRules.FieldCount);
            int wanted = initialUnlockedFields >= 1 ? initialUnlockedFields : FarmRules.InitialUnlockedFieldCount;
            return Mathf.Clamp(wanted, 1, fieldsForBoard);
        }

        public FarmPlotState GetPlot(int plotIndex)
        {
            if (plotIndex < 0 || plotIndex >= _plots.Count)
            {
                return FarmPlotState.Empty;
            }

            return _plots[plotIndex];
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            int count = Mathf.Clamp(plotCount, 1, FarmRules.MaxPlotCount);
            _plots.Clear();
            for (int i = 0; i < count; i++)
            {
                _plots.Add(FarmPlotState.Empty);
            }

            _seedStock.Value = StartingSeedStock();
            _fertilizerStock.Value = autoSupplyFertilizer ? Mathf.Max(0, dailyFertilizerSupply) : 0;
            _riceStock.Value = 0;
            _seized.Value = false;
            _unlockedFields.Value = ResolveInitialUnlockedFields(count);
        }

        public override void OnNetworkDespawn()
        {
            BindCycle(null);
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (_cycle == null || !_cycle.IsSpawned || _cycle.NetworkManager != NetworkManager)
            {
                DayNightCycle found = FindSpawnedCycle();
                if (found != _cycle)
                {
                    BindCycle(found);
                }
            }
        }

        private DayNightCycle FindSpawnedCycle()
        {
            foreach (DayNightCycle candidate in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                {
                    return candidate;
                }
            }

            return null;
        }

        public void BindCycle(DayNightCycle cycle)
        {
            if (_cycle == cycle)
            {
                return;
            }

            if (_cycle != null)
            {
                _cycle.PhaseChanged -= HandleCyclePhaseChanged;
            }

            _cycle = cycle;
            if (_cycle != null && IsServer)
            {
                _cycle.PhaseChanged += HandleCyclePhaseChanged;
            }
        }

        private void HandleCyclePhaseChanged(DayNightChange change)
        {
            if (!IsServer)
            {
                return;
            }

            if (change.NewPhase != DayNightPhase.Day)
            {
                return;
            }

            ServerStartNewDay();
        }

        public void RequestInteract(int plotIndex)
        {
            if (!IsSpawned)
            {
                return;
            }

            RequestInteractServerRpc(plotIndex);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestInteractServerRpc(int plotIndex, ServerRpcParams rpcParams = default)
        {
            ServerInteract(plotIndex, rpcParams.Receive.SenderClientId);
        }

        public FarmActionResult ServerInteract(int plotIndex, ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return FarmActionResult.NotServer;
            }

            if (plotIndex < 0 || plotIndex >= _plots.Count)
            {
                return FarmActionResult.InvalidPlot;
            }

            FarmAction action = FarmRules.ActionFor(_plots[plotIndex].Stage);
            return ServerApplyAction(plotIndex, action, clientId);
        }

        public FarmActionResult ServerApplyAction(int plotIndex, FarmAction action, ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return FarmActionResult.NotServer;
            }

            if (plotIndex < 0 || plotIndex >= _plots.Count)
            {
                return FarmActionResult.InvalidPlot;
            }

            if (!IsPlotUnlocked(plotIndex))
            {
                return IsFarmOpen ? FarmActionResult.PlotLocked : FarmActionResult.FarmClosed;
            }

            FarmPlotState current = _plots[plotIndex];
            FarmActionResult check = FarmRules.CheckAction(current, action, IsFarmOpen, _seedStock.Value, _fertilizerStock.Value);
            if (check != FarmActionResult.Ok)
            {
                return check;
            }

            FarmPlotState next = FarmRules.NextState(current, action);
            FarmHarvest? harvest = null;
            switch (action)
            {
                case FarmAction.Sow:
                    _seedStock.Value = Mathf.Max(0, _seedStock.Value - FarmRules.SeedsPerSow);
                    break;
                case FarmAction.Fertilize:
                    _fertilizerStock.Value = Mathf.Max(0, _fertilizerStock.Value - FarmRules.FertilizerPerUse);
                    break;
                case FarmAction.Harvest:
                    int amount = FarmRules.YieldFor(current.Fertilized);
                    _riceStock.Value += amount;
                    harvest = new FarmHarvest(plotIndex, clientId, amount, current.Fertilized);
                    break;
            }

            _plots[plotIndex] = next;
            PlotChanged?.Invoke(new FarmPlotChange(plotIndex, action, current, next, clientId));
            if (harvest.HasValue)
            {
                Harvested?.Invoke(harvest.Value);
            }

            return FarmActionResult.Ok;
        }

        public int ServerStartNewDay()
        {
            if (!IsSpawned || !IsServer)
            {
                return 0;
            }

            if (_seized.Value)
            {
                return 0;
            }

            int grown = 0;
            for (int i = 0; i < _plots.Count; i++)
            {
                FarmPlotState current = _plots[i];
                FarmPlotState next = FarmRules.GrowOvernight(current);
                if (next.Equals(current))
                {
                    continue;
                }

                _plots[i] = next;
                grown++;
                PlotChanged?.Invoke(new FarmPlotChange(i, FarmAction.None, current, next, FarmPlotChange.EnvironmentActor));
            }

            if (autoSupplySeeds)
            {
                _seedStock.Value = Mathf.Max(_seedStock.Value, Mathf.Max(0, dailySeedSupply));
            }

            if (autoSupplyFertilizer)
            {
                _fertilizerStock.Value = Mathf.Max(_fertilizerStock.Value, Mathf.Max(0, dailyFertilizerSupply));
            }

            return grown;
        }

        // Plan 4 hook: the seed shop adds purchased seeds to the team stock.
        public bool ServerAddSeeds(int amount)
        {
            if (!IsSpawned || !IsServer || amount <= 0)
            {
                return false;
            }

            _seedStock.Value += amount;
            return true;
        }

        // Plan 8 hook: crafted fertilizer adds bags to the team stock.
        public bool ServerAddFertilizer(int amount)
        {
            if (!IsSpawned || !IsServer || amount <= 0)
            {
                return false;
            }

            _fertilizerStock.Value += amount;
            return true;
        }

        // Plan 4 hook: selling rice removes it from the team stock after payment is added.
        public bool ServerTakeRice(int amount)
        {
            if (!IsSpawned || !IsServer || amount <= 0 || _riceStock.Value < amount)
            {
                return false;
            }

            _riceStock.Value -= amount;
            return true;
        }

        // Plan 4 hook: tax game over seizes the farm (closes it and blocks all actions).
        public bool ServerSetSeized(bool seized)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            _seized.Value = seized;
            return true;
        }

        /// <summary>Client intent: buy the next locked plot (server validates money and farm state).</summary>
        public void RequestUnlockNextPlot()
        {
            if (!IsSpawned)
            {
                return;
            }

            RequestUnlockNextPlotServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestUnlockNextPlotServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerUnlockNextPlot(rpcParams.Receive.SenderClientId);
        }

        /// <summary>
        /// Server-authoritative chessboard expansion: spends the next unlock price from the team's
        /// money (EconomyManager.ServerSpendMoney) and opens one more plot. Only during the day and
        /// while the farm is not seized.
        /// </summary>
        public FarmActionResult ServerUnlockNextPlot(ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return FarmActionResult.NotServer;
            }

            if (!CanExpand)
            {
                return FarmActionResult.AllPlotsUnlocked;
            }

            if (!IsFarmOpen)
            {
                return FarmActionResult.FarmClosed;
            }

            EconomyManager economy = FindSpawnedEconomy();
            if (economy == null)
            {
                return FarmActionResult.NoEconomy;
            }

            int cost = NextUnlockCost;
            EconomyActionResult spent = economy.ServerSpendMoney(cost);
            if (spent == EconomyActionResult.InsufficientFunds)
            {
                return FarmActionResult.NotEnoughMoney;
            }

            if (spent != EconomyActionResult.Ok)
            {
                return spent == EconomyActionResult.GameOver ? FarmActionResult.FarmClosed : FarmActionResult.NoEconomy;
            }

            _unlockedFields.Value = Mathf.Min(FieldCount, UnlockedFieldCount + 1);
            PlotsUnlockedChanged?.Invoke(UnlockedPlotCount);
            return FarmActionResult.Ok;
        }

        /// <summary>Server-only helper (tests / admin): force the unlocked field count (1..11).</summary>
        public bool ServerSetUnlockedFields(int fieldCount)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            _unlockedFields.Value = Mathf.Clamp(fieldCount, 1, FieldCount);
            PlotsUnlockedChanged?.Invoke(UnlockedPlotCount);
            return true;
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

        /// <summary>Plan 9: snapshot of plots, unlocked count and team stocks.</summary>
        public SaveFarmDto CaptureSave()
        {
            int count = PlotCount;
            var dto = new SaveFarmDto
            {
                SeedStock = _seedStock.Value,
                FertilizerStock = _fertilizerStock.Value,
                RiceStock = _riceStock.Value,
                UnlockedPlotCount = UnlockedPlotCount,
                UnlockedFieldCount = UnlockedFieldCount,
                Plots = new SavePlotDto[count],
            };
            for (int i = 0; i < count; i++)
            {
                FarmPlotState plot = _plots[i];
                dto.Plots[i] = new SavePlotDto { Stage = plot.Stage, Fertilized = plot.Fertilized };
            }

            return dto;
        }

        /// <summary>Server-only (Plan 9): restore saved plots/stocks/unlocked count without raising plot/harvest events.</summary>
        public bool ServerRestoreState(SaveFarmDto state)
        {
            if (!IsSpawned || !IsServer || state == null)
            {
                return false;
            }

            int configured = Mathf.Clamp(plotCount, 1, FarmRules.MaxPlotCount);
            // Old flat-board saves (no UnlockedFieldCount) only own Field 1's first 24 squares;
            // any old entries beyond that are ignored so locked fields never inherit old crops.
            bool legacy = state.UnlockedFieldCount <= 0;
            int copyLimit = legacy ? Mathf.Min(configured, FarmRules.FirstFieldSquares) : configured;
            _plots.Clear();
            for (int i = 0; i < configured; i++)
            {
                FarmPlotState plot = FarmPlotState.Empty;
                if (i < copyLimit && state.Plots != null && i < state.Plots.Length && state.Plots[i] != null)
                {
                    SavePlotDto raw = state.Plots[i];
                    FarmPlotStage stage = Enum.IsDefined(typeof(FarmPlotStage), raw.Stage) ? raw.Stage : FarmPlotStage.Empty;
                    plot = new FarmPlotState(stage, raw.Fertilized);
                }

                _plots.Add(plot);
            }

            _seedStock.Value = Mathf.Max(0, state.SeedStock);
            _fertilizerStock.Value = Mathf.Max(0, state.FertilizerStock);
            _riceStock.Value = Mathf.Max(0, state.RiceStock);
            // Field model: Field 1 (24 squares) is always free. Old saves (no UnlockedFieldCount)
            // migrate to Field 1 only, its crops preserved in squares 0..23; Fields 2..11 stay
            // locked. Current saves keep their field unlock state clamped to the board.
            int boardFields = Mathf.Clamp(FarmRules.FieldsForSquareCount(configured), 1, FarmRules.FieldCount);
            int unlockedFields = legacy ? 1 : state.UnlockedFieldCount;
            _unlockedFields.Value = Mathf.Clamp(unlockedFields, 1, boardFields);
            _seized.Value = false;
            return true;
        }

        // Plan 4 hook: a new run after game over starts with empty plots and fresh stocks.
        public bool ServerResetFarm()
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            for (int i = 0; i < _plots.Count; i++)
            {
                FarmPlotState current = _plots[i];
                if (current.Equals(FarmPlotState.Empty))
                {
                    continue;
                }

                _plots[i] = FarmPlotState.Empty;
                PlotChanged?.Invoke(new FarmPlotChange(i, FarmAction.None, current, FarmPlotState.Empty, FarmPlotChange.EnvironmentActor));
            }

            _seedStock.Value = StartingSeedStock();
            _fertilizerStock.Value = autoSupplyFertilizer ? Mathf.Max(0, dailyFertilizerSupply) : 0;
            _riceStock.Value = 0;
            _seized.Value = false;
            _unlockedFields.Value = ResolveInitialUnlockedFields(_plots.Count);
            PlotsUnlockedChanged?.Invoke(UnlockedPlotCount);
            return true;
        }

        /// <summary>Seeds granted at spawn / new-run reset (daily supply when auto-supply is on, else the starter stock).</summary>
        private int StartingSeedStock()
        {
            int seeds = autoSupplySeeds ? dailySeedSupply : startingSeeds;
            return Mathf.Max(0, seeds);
        }
    }
}
