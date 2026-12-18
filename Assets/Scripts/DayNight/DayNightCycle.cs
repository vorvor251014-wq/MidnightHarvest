using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative day/night cycle. Only the server ticks the DayNightClock and writes the
    /// NetworkVariables (DayNumber, Phase, PhaseRemaining); clients read them and predict the
    /// remaining time locally through DayNightReplica. Night is untimed and only ends when the
    /// server calls ServerEndNight (Plan 6/7 will call it when every player has extracted/died).
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class DayNightCycle : NetworkBehaviour
    {
        public const float SyncIntervalSeconds = 0.25f;

        [SerializeField] private float dayDurationSeconds = DayNightClock.DefaultDayDurationSeconds;

        private readonly NetworkVariable<int> _dayNumber = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<DayNightPhase> _phase = new NetworkVariable<DayNightPhase>(
            DayNightPhase.Day, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> _remaining = new NetworkVariable<float>(
            DayNightClock.Untimed, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _epoch = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _paused = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private DayNightClock _clock;
        private readonly DayNightReplica _replica = new DayNightReplica();
        private float _syncTimer;

        public event Action<DayNightChange> PhaseChanged;

        /// <summary>Raised when the server resets the clock (new round / lobby). Never raises PhaseChanged.</summary>
        public event Action StateReset;

        public int ResetEpoch => _epoch.Value;

        public bool IsPaused => _paused.Value;

        public int DayNumber => IsSpawned && IsServer && _clock != null ? _clock.DayNumber : _replica.DayNumber;

        public DayNightPhase CurrentPhase => IsSpawned && IsServer && _clock != null ? _clock.Phase : _replica.Phase;

        public float PhaseRemainingSeconds => IsSpawned && IsServer && _clock != null ? _clock.PhaseRemainingSeconds : _replica.PhaseRemainingSeconds;

        public float DayDurationSeconds => _clock != null ? _clock.DayDurationSeconds : DayNightClock.ClampDuration(dayDurationSeconds);

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _clock = new DayNightClock(dayDurationSeconds);
                PublishAll();
            }
            else
            {
                // Initial snapshot only: never raises PhaseChanged, so a late joiner hears no bell.
                _replica.Sync(_epoch.Value, _dayNumber.Value, _phase.Value, _remaining.Value, 0f, true);
            }
        }

        private void PublishAll()
        {
            _dayNumber.Value = _clock.DayNumber;
            _phase.Value = _clock.Phase;
            _remaining.Value = _clock.PhaseRemainingSeconds;
            _syncTimer = 0f;
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            if (IsServer)
            {
                UpdateServer();
            }
            else
            {
                UpdateClient();
            }
        }

        private void UpdateServer()
        {
            if (_paused.Value)
            {
                return;
            }

            if (_clock == null)
            {
                // Defensive lazy init: never let a null clock crash the server tick
                // (e.g. if the cycle was spawned before the server branch initialized it).
                _clock = new DayNightClock(dayDurationSeconds);
            }

            float dt = Time.deltaTime;
            DayNightTransition transition = _clock.Tick(dt);
            if (transition == DayNightTransition.DayToNight)
            {
                PublishAll();
                PhaseChanged?.Invoke(new DayNightChange(DayNightPhase.Day, DayNightPhase.Night, _clock.DayNumber));
                return;
            }

            _syncTimer += dt;
            if (_syncTimer >= SyncIntervalSeconds)
            {
                _syncTimer = 0f;
                if (Mathf.Abs(_remaining.Value - _clock.PhaseRemainingSeconds) > 0.0001f)
                {
                    _remaining.Value = _clock.PhaseRemainingSeconds;
                }
            }
        }

        private void UpdateClient()
        {
            DayNightChange? change = _replica.Sync(_epoch.Value, _dayNumber.Value, _phase.Value, _remaining.Value, Time.deltaTime, _paused.Value);
            if (_replica.LastSyncWasReset)
            {
                StateReset?.Invoke();
            }

            if (change.HasValue)
            {
                PhaseChanged?.Invoke(change.Value);
            }
        }

        /// <summary>Server-only reset for a new round/lobby: Day 1, Day phase, prefab duration, unpaused, new epoch.</summary>
        public bool ServerReset()
        {
            if (!IsSpawned || !IsServer || _clock == null)
            {
                return false;
            }

            _clock.SetDayDuration(dayDurationSeconds);
            _clock.Reset();
            _paused.Value = false;
            PublishAll();
            _epoch.Value = _epoch.Value + 1;
            StateReset?.Invoke();
            return true;
        }

        /// <summary>Server-only (Plan 9): restore a saved morning without raising PhaseChanged.</summary>
        public bool ServerRestoreDay(int dayNumber)
        {
            if (!IsSpawned || !IsServer || _clock == null)
            {
                return false;
            }

            _clock.RestoreDay(dayNumber);
            PublishAll();
            _epoch.Value = _epoch.Value + 1;
            StateReset?.Invoke();
            return true;
        }

        /// <summary>Server-only pause for lobby/game-over. Idempotent; does not count down while paused.</summary>
        public bool ServerSetPaused(bool paused)
        {
            if (!IsSpawned || !IsServer || _clock == null)
            {
                return false;
            }

            if (_paused.Value != paused)
            {
                _paused.Value = paused;
            }

            return true;
        }

        public bool ServerEndNight()
        {
            if (!IsSpawned || !IsServer || _clock == null)
            {
                return false;
            }

            DayNightPhase previous = _clock.Phase;
            if (_clock.EndNight() != DayNightTransition.NightToDay)
            {
                return false;
            }

            PublishAll();
            PhaseChanged?.Invoke(new DayNightChange(previous, _clock.Phase, _clock.DayNumber));
            return true;
        }

        public bool ServerConfigureDayDuration(float seconds)
        {
            if (!IsSpawned || !IsServer || _clock == null)
            {
                return false;
            }

            _clock.SetDayDuration(seconds);
            if (_clock.Phase == DayNightPhase.Day)
            {
                _remaining.Value = _clock.PhaseRemainingSeconds;
                _syncTimer = 0f;
            }

            return true;
        }

        // DAYNIGHT-PLACEHOLDER: Plan 6 replaces this manual hook with the real "all players
        // extracted/died" rule. Server-only; invisible in the HUD, no keybinding, no build surface.
        [ContextMenu("DEV: End Night (placeholder - Plan 6 replaces)")]
        private void DevEndNight()
        {
            if (Application.isPlaying)
            {
                ServerEndNight();
            }
        }
    }
}
