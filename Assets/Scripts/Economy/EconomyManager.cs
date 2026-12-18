using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative team economy and tax schedule for Midnight Harvest (Plan 4). The server
    /// owns every NetworkVariable; clients only send interact intent through RequestInteractServerRpc
    /// and read replicated state. Tax rounds settle automatically when DayNightCycle raises
    /// PhaseChanged for NightToDay and the new DayNumber is past DueDay. Special money is the
    /// dungeon-only team wallet (spendable only while InDungeon; Plan 6 toggles it and feeds it).
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class EconomyManager : NetworkBehaviour
    {
        [SerializeField] private int startingMoney = EconomyRules.StartingMoney;
        [SerializeField] private int debtCeiling = EconomyRules.DebtCeiling;
        [SerializeField] private int maxOverdueRounds = EconomyRules.MaxOverdueRounds;

        private readonly NetworkVariable<int> _money = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _debt = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _specialMoney = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _round = new NetworkVariable<int>(
            EconomyRules.InitialRound, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _dueDay = new NetworkVariable<int>(
            EconomyRules.InitialDueDay, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _overdueRounds = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _roundPaid = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _inDungeon = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _gameOver = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<GameOverReason> _gameOverReason = new NetworkVariable<GameOverReason>(
            GameOverReason.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private FarmManager _farm;
        private DayNightCycle _cycle;

        public int Money => _money.Value;

        public int Debt => _debt.Value;

        public int SpecialMoney => _specialMoney.Value;

        public int Round => _round.Value;

        public int DueDay => _dueDay.Value;

        public bool RoundPaid => _roundPaid.Value;

        public int OverdueRounds => _overdueRounds.Value;

        public bool InDungeon => _inDungeon.Value;

        public bool IsGameOver => _gameOver.Value;

        public GameOverReason GameOverReason => _gameOverReason.Value;

        public int CurrentTax => EconomyRules.TaxAmountForRound(_round.Value);

        public int RiceStock => _farm != null && _farm.IsSpawned ? _farm.RiceStock : 0;

        public int DebtCeiling => debtCeiling;

        public int MaxOverdueRounds => maxOverdueRounds;

        public FarmManager BoundFarm => _farm;

        public DayNightCycle BoundCycle => _cycle;

        public event Action<TaxSettlement> TaxSettled;

        public event Action<GameOverReason> GameOverStarted;

        public void ConfigureServer(int newStartingMoney, int newDebtCeiling, int newMaxOverdueRounds)
        {
            startingMoney = Mathf.Max(0, newStartingMoney);
            debtCeiling = Mathf.Max(1, newDebtCeiling);
            maxOverdueRounds = Mathf.Max(1, newMaxOverdueRounds);
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            _money.Value = Mathf.Max(0, startingMoney);
            _debt.Value = 0;
            _specialMoney.Value = 0;
            _round.Value = EconomyRules.InitialRound;
            _dueDay.Value = EconomyRules.InitialDueDay;
            _roundPaid.Value = false;
            _overdueRounds.Value = 0;
            _inDungeon.Value = false;
            _gameOver.Value = false;
            _gameOverReason.Value = GameOverReason.None;
        }

        public override void OnNetworkDespawn()
        {
            BindCycle(null);
            _farm = null;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (_farm == null || !_farm.IsSpawned || _farm.NetworkManager != NetworkManager)
            {
                FarmManager found = FindSpawnedFarm();
                if (found != _farm)
                {
                    BindFarm(found);
                }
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

        public void BindFarm(FarmManager farm)
        {
            if (_farm == farm)
            {
                return;
            }

            _farm = farm;
            if (IsServer && _gameOver.Value && _farm != null)
            {
                _farm.ServerSetSeized(true);
            }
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

            ServerAdvanceDay(change.DayNumber);
        }

        public void RequestInteract(EconomyStationKind station)
        {
            if (!IsSpawned)
            {
                return;
            }

            RequestInteractServerRpc(station);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestInteractServerRpc(EconomyStationKind station, ServerRpcParams rpcParams = default)
        {
            ServerInteract(station, rpcParams.Receive.SenderClientId);
        }

        public EconomyActionResult ServerInteract(EconomyStationKind station, ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            switch (station)
            {
                case EconomyStationKind.SeedShop:
                    return ServerBuySeeds();
                case EconomyStationKind.RiceBuyer:
                    return ServerSellRice();
                case EconomyStationKind.TaxCollector:
                    return ServerPayTax();
                default:
                    return EconomyActionResult.InvalidStation;
            }
        }

        public EconomyActionResult ServerBuySeeds()
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            EconomyActionResult check = EconomyRules.CheckBuySeeds(_money.Value, _gameOver.Value);
            if (check != EconomyActionResult.Ok)
            {
                return check;
            }

            FarmManager farm = EnsureFarm();
            if (farm == null)
            {
                return EconomyActionResult.NoFarm;
            }

            if (!farm.ServerAddSeeds(EconomyRules.SeedBundleSize))
            {
                return EconomyActionResult.NoFarm;
            }

            _money.Value -= EconomyRules.SeedBundlePrice;
            return EconomyActionResult.Ok;
        }

        public EconomyActionResult ServerSellRice()
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            if (_gameOver.Value)
            {
                return EconomyActionResult.GameOver;
            }

            FarmManager farm = EnsureFarm();
            if (farm == null)
            {
                return EconomyActionResult.NoFarm;
            }

            EconomyActionResult check = EconomyRules.CheckSellRice(farm.RiceStock, false);
            if (check != EconomyActionResult.Ok)
            {
                return check;
            }

            int stock = farm.RiceStock;
            if (!farm.ServerTakeRice(stock))
            {
                return EconomyActionResult.NoRice;
            }

            _money.Value += EconomyRules.SellRiceProceeds(stock);
            return EconomyActionResult.Ok;
        }

        public EconomyActionResult ServerPayTax()
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            EconomyActionResult check = EconomyRules.CheckPayTax(_money.Value, CurrentTax, _roundPaid.Value, _debt.Value, _gameOver.Value);
            if (check != EconomyActionResult.Ok)
            {
                return check;
            }

            int obligation = EconomyRules.TotalObligation(CurrentTax, _roundPaid.Value, _debt.Value);
            _money.Value -= obligation;
            _debt.Value = 0;
            _roundPaid.Value = true;
            return EconomyActionResult.Ok;
        }

        public EconomyActionResult ServerAddMoney(int amount)
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            if (amount <= 0)
            {
                return EconomyActionResult.InvalidAmount;
            }

            if (_gameOver.Value)
            {
                return EconomyActionResult.GameOver;
            }

            _money.Value = ClampAdd(_money.Value, amount);
            return EconomyActionResult.Ok;
        }

        public EconomyActionResult ServerSpendMoney(int amount)
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            if (amount <= 0)
            {
                return EconomyActionResult.InvalidAmount;
            }

            if (_gameOver.Value)
            {
                return EconomyActionResult.GameOver;
            }

            if (_money.Value < amount)
            {
                return EconomyActionResult.InsufficientFunds;
            }

            _money.Value -= amount;
            return EconomyActionResult.Ok;
        }

        public EconomyActionResult ServerAddSpecialMoney(int amount)
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            if (amount <= 0)
            {
                return EconomyActionResult.InvalidAmount;
            }

            if (_gameOver.Value)
            {
                return EconomyActionResult.GameOver;
            }

            _specialMoney.Value = ClampAdd(_specialMoney.Value, amount);
            return EconomyActionResult.Ok;
        }

        private static int ClampAdd(int current, int amount)
        {
            long sum = (long)current + amount;
            return sum > int.MaxValue ? int.MaxValue : (int)sum;
        }

        public EconomyActionResult ServerSpendSpecialMoney(int amount)
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            if (amount <= 0)
            {
                return EconomyActionResult.InvalidAmount;
            }

            if (_gameOver.Value)
            {
                return EconomyActionResult.GameOver;
            }

            if (!_inDungeon.Value)
            {
                return EconomyActionResult.NotInDungeon;
            }

            if (_specialMoney.Value < amount)
            {
                return EconomyActionResult.InsufficientFunds;
            }

            _specialMoney.Value -= amount;
            return EconomyActionResult.Ok;
        }

        public bool ServerSetInDungeon(bool inDungeon)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            _inDungeon.Value = inDungeon;
            return true;
        }

        public int ServerAdvanceDay(int dayNumber)
        {
            if (!IsSpawned || !IsServer)
            {
                return 0;
            }

            if (_gameOver.Value)
            {
                return 0;
            }

            int settled = 0;
            while (dayNumber > _dueDay.Value)
            {
                int round = _round.Value;
                TaxSettlement settlement = EconomyRules.SettleRound(
                    round,
                    _roundPaid.Value,
                    _money.Value,
                    _debt.Value,
                    _overdueRounds.Value,
                    debtCeiling,
                    maxOverdueRounds);
                _money.Value = Mathf.Max(0, _money.Value - settlement.Paid);
                _debt.Value = settlement.DebtAfter;
                _overdueRounds.Value = settlement.OverdueRounds;
                _round.Value = round + 1;
                _dueDay.Value += EconomyRules.TaxPeriodDays;
                _roundPaid.Value = false;
                settled++;
                TaxSettled?.Invoke(settlement);
                if (settlement.GameOver)
                {
                    SetGameOver(settlement.Reason);
                    break;
                }
            }

            return settled;
        }

        private void SetGameOver(GameOverReason reason)
        {
            _gameOver.Value = true;
            _gameOverReason.Value = reason;
            FarmManager farm = EnsureFarm();
            if (farm != null)
            {
                farm.ServerSetSeized(true);
            }

            GameOverStarted?.Invoke(reason);
        }

        /// <summary>Plan 7: wipe ends the run as a game over (Wipe) without seizing the farm. Idempotent.</summary>
        public EconomyActionResult ServerTriggerWipe()
        {
            if (!IsSpawned || !IsServer)
            {
                return EconomyActionResult.NotServer;
            }

            if (_gameOver.Value)
            {
                return EconomyActionResult.GameOver;
            }

            _gameOver.Value = true;
            _gameOverReason.Value = GameOverReason.Wipe;
            GameOverStarted?.Invoke(GameOverReason.Wipe);
            return EconomyActionResult.Ok;
        }

        /// <summary>Plan 9: snapshot of the persistent economy/tax state (no transient InDungeon/GameOver flags).</summary>
        public SaveEconomyDto CaptureSave()
        {
            return new SaveEconomyDto
            {
                Money = _money.Value,
                Debt = _debt.Value,
                SpecialMoney = _specialMoney.Value,
                Round = _round.Value,
                DueDay = _dueDay.Value,
                RoundPaid = _roundPaid.Value,
                OverdueRounds = _overdueRounds.Value,
            };
        }

        /// <summary>Server-only (Plan 9): restore a saved daytime economy state. Clears InDungeon and GameOver.</summary>
        public bool ServerRestoreState(SaveEconomyDto state)
        {
            if (!IsSpawned || !IsServer || state == null)
            {
                return false;
            }

            _money.Value = Mathf.Max(0, state.Money);
            _debt.Value = Mathf.Max(0, state.Debt);
            _specialMoney.Value = Mathf.Max(0, state.SpecialMoney);
            _round.Value = Mathf.Max(1, state.Round);
            _dueDay.Value = state.DueDay >= 1 ? state.DueDay : EconomyRules.InitialDueDay;
            _roundPaid.Value = state.RoundPaid;
            _overdueRounds.Value = Mathf.Clamp(state.OverdueRounds, 0, maxOverdueRounds);
            _inDungeon.Value = false;
            _gameOver.Value = false;
            _gameOverReason.Value = GameOverReason.None;
            return true;
        }

        public bool ServerRestartRun()
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            int baseDay = _cycle != null && _cycle.IsSpawned ? _cycle.DayNumber : EconomyRules.InitialStartDay;
            _money.Value = Mathf.Max(0, startingMoney);
            _debt.Value = 0;
            _specialMoney.Value = 0;
            _round.Value = EconomyRules.InitialRound;
            _dueDay.Value = baseDay + EconomyRules.TaxPeriodDays - 1;
            _roundPaid.Value = false;
            _overdueRounds.Value = 0;
            _inDungeon.Value = false;
            _gameOverReason.Value = GameOverReason.None;
            _gameOver.Value = false;
            FarmManager farm = EnsureFarm();
            if (farm != null)
            {
                farm.ServerResetFarm();
            }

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
    }
}
