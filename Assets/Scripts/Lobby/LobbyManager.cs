using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative lobby and round flow for Midnight Harvest (Plan 6.5). Owns the phase
    /// (Lobby / Playing / GameOver), the started-round counter and the connected player list. The
    /// host UI calls ServerStartRound / ServerReturnToLobby directly on the server; clients only
    /// read replicated state. Starting a round resets every game system in dependency order:
    /// end dungeon run, reset day/night clock, restart economy + farm, reset and teleport players.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class LobbyManager : NetworkBehaviour
    {
        private readonly NetworkVariable<LobbyPhase> _phase = new NetworkVariable<LobbyPhase>(
            LobbyPhase.Lobby, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _roundNumber = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<GameOverReason> _gameOverReason = new NetworkVariable<GameOverReason>(
            GameOverReason.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkList<ulong> _players = new NetworkList<ulong>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<GameEnding> _ending = new NetworkVariable<GameEnding>(
            GameEnding.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _endingHolderNumber = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private DungeonManager _dungeon;
        private float _configuredAutoReturnSeconds = LobbyRules.GameOverAutoReturnSeconds;
        private float _autoReturnSeconds = LobbyRules.GameOverAutoReturnSeconds;
        private float _gameOverElapsed;

        public LobbyPhase Phase => _phase.Value;

        public int RoundNumber => _roundNumber.Value;

        public GameOverReason GameOverReason => _gameOverReason.Value;

        public GameEnding Ending => _ending.Value;

        public int EndingHolderNumber => _endingHolderNumber.Value;

        public int PlayerCount => _players.Count;

        public DayNightCycle BoundCycle => _cycle;

        public EconomyManager BoundEconomy => _economy;

        public DungeonManager BoundDungeon => _dungeon;

        public float AutoReturnSeconds => _autoReturnSeconds;

        public event Action<LobbyPhase, LobbyPhase> PhaseChanged;

        public event Action<int> RoundStarted;

        public event Action<GameOverReason> GameOverShown;

        public event Action<GameEnding> EndingShown;

        public ulong GetPlayer(int index)
        {
            if (index < 0 || index >= _players.Count)
            {
                return LobbyRules.InvalidClientId;
            }

            return _players[index];
        }

        public bool ContainsPlayer(ulong clientId)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                if (_players[i] == clientId)
                {
                    return true;
                }
            }

            return false;
        }

        public void ConfigureServer(float gameOverAutoReturnSeconds = LobbyRules.GameOverAutoReturnSeconds)
        {
            _configuredAutoReturnSeconds = Mathf.Clamp(gameOverAutoReturnSeconds, 0.05f, 3600f);
            _autoReturnSeconds = _configuredAutoReturnSeconds;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            NetworkSession session = FindFirstObjectByType<NetworkSession>();
            bool startInLobby = session == null || session.StartInLobby;
            _phase.Value = startInLobby ? LobbyPhase.Lobby : LobbyPhase.Playing;
            _roundNumber.Value = startInLobby ? 0 : 1;
            _gameOverReason.Value = GameOverReason.None;
            _ending.Value = GameEnding.None;
            _endingHolderNumber.Value = 0;
            _autoReturnSeconds = _configuredAutoReturnSeconds;
            _gameOverElapsed = 0f;
            RebuildPlayers();
            if (NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback += HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback += HandleClientDisconnected;
            }

            EnsureBindings();
            EnforcePause();
        }

        public override void OnNetworkDespawn()
        {
            if (IsServer && NetworkManager != null)
            {
                NetworkManager.OnClientConnectedCallback -= HandleClientConnected;
                NetworkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
            }

            BindEconomy(null);
            _cycle = null;
            BindDungeon(null);
            if (IsServer)
            {
                _ending.Value = GameEnding.None;
                _endingHolderNumber.Value = 0;
            }
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (IsSpawned && IsServer)
            {
                RebuildPlayers();
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (IsSpawned && IsServer)
            {
                RebuildPlayers();
            }
        }

        private void RebuildPlayers()
        {
            if (!IsServer || NetworkManager == null)
            {
                return;
            }

            _players.Clear();
            var ids = new List<ulong>(NetworkManager.ConnectedClientsIds);
            ids.Sort();
            for (int i = 0; i < ids.Count; i++)
            {
                _players.Add(ids[i]);
            }
        }

        public void BindCycle(DayNightCycle cycle)
        {
            _cycle = cycle;
        }

        public void BindEconomy(EconomyManager economy)
        {
            if (_economy == economy)
            {
                return;
            }

            if (_economy != null)
            {
                _economy.GameOverStarted -= HandleEconomyGameOver;
            }

            _economy = economy;
            if (_economy != null && IsServer)
            {
                _economy.GameOverStarted += HandleEconomyGameOver;
            }
        }

        public void BindDungeon(DungeonManager dungeon)
        {
            if (_dungeon == dungeon)
            {
                return;
            }

            if (_dungeon != null && IsServer)
            {
                _dungeon.EndingReached -= HandleDungeonEnding;
            }

            _dungeon = dungeon;
            if (_dungeon != null && IsServer)
            {
                _dungeon.EndingReached += HandleDungeonEnding;
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            EnsureBindings();
            EnforcePause();

            if (_phase.Value == LobbyPhase.Playing && _economy != null && _economy.IsSpawned && _economy.IsGameOver)
            {
                EnterGameOver(_economy.GameOverReason);
            }

            if (_phase.Value == LobbyPhase.GameOver)
            {
                _gameOverElapsed += Time.deltaTime;
                if (_gameOverElapsed >= _autoReturnSeconds)
                {
                    ServerReturnToLobby();
                }
            }
        }

        private void EnsureBindings()
        {
            if (!IsServer || !IsSpawned || NetworkManager == null)
            {
                return;
            }

            if (_cycle == null || !_cycle.IsSpawned || _cycle.NetworkManager != NetworkManager)
            {
                DayNightCycle found = null;
                foreach (DayNightCycle candidate in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                    {
                        found = candidate;
                        break;
                    }
                }

                if (found != _cycle)
                {
                    BindCycle(found);
                }
            }

            if (_economy == null || !_economy.IsSpawned || _economy.NetworkManager != NetworkManager)
            {
                EconomyManager found = null;
                foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                    {
                        found = candidate;
                        break;
                    }
                }

                if (found != _economy)
                {
                    BindEconomy(found);
                }
            }

            if (_dungeon == null || !_dungeon.IsSpawned || _dungeon.NetworkManager != NetworkManager)
            {
                DungeonManager found = null;
                foreach (DungeonManager candidate in FindObjectsByType<DungeonManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                    {
                        found = candidate;
                        break;
                    }
                }

                if (found != _dungeon)
                {
                    BindDungeon(found);
                }
            }
        }

        private void EnforcePause()
        {
            if (_cycle != null && _cycle.IsSpawned && _cycle.IsServer)
            {
                _cycle.ServerSetPaused(_phase.Value != LobbyPhase.Playing);
            }
        }

        private void HandleEconomyGameOver(GameOverReason reason)
        {
            EnterGameOver(reason);
        }

        private void EnterGameOver(GameOverReason reason)
        {
            if (!IsSpawned || !IsServer || _phase.Value != LobbyPhase.Playing)
            {
                return;
            }

            if (_dungeon != null && _dungeon.IsSpawned)
            {
                _dungeon.ServerEndRun();
            }

            TeleportAllToLobby();
            _gameOverReason.Value = reason;
            SetPhase(LobbyPhase.GameOver);
            _gameOverElapsed = 0f;
            EnforcePause();
            GameOverShown?.Invoke(reason);
        }

        private void HandleDungeonEnding(GameEnding ending, ulong holderClientId)
        {
            if (!IsSpawned || !IsServer || ending == GameEnding.None || _phase.Value != LobbyPhase.Playing)
            {
                return;
            }

            int number = _dungeon != null && _dungeon.IsSpawned ? _dungeon.GetPlayerNumber(holderClientId) : 0;
            _ending.Value = ending;
            _endingHolderNumber.Value = Mathf.Max(0, number);
            if (_dungeon != null && _dungeon.IsSpawned)
            {
                _dungeon.ServerEndRun();
            }

            TeleportAllToLobby();
            _gameOverReason.Value = GameOverReason.None;
            SetPhase(LobbyPhase.Ending);
            _gameOverElapsed = 0f;
            EnforcePause();
            EndingShown?.Invoke(ending);
        }

        private void SetPhase(LobbyPhase next)
        {
            LobbyPhase previous = _phase.Value;
            if (previous == next)
            {
                return;
            }

            _phase.Value = next;
            PhaseChanged?.Invoke(previous, next);
        }

        private List<ulong> SortedConnectedClientIds()
        {
            var ids = new List<ulong>(NetworkManager.ConnectedClientsIds);
            ids.Sort();
            return ids;
        }

        private void TeleportAllToLobby()
        {
            if (NetworkManager == null)
            {
                return;
            }

            List<ulong> ids = SortedConnectedClientIds();
            int index = 0;
            for (int i = 0; i < ids.Count; i++)
            {
                if (!NetworkManager.ConnectedClients.TryGetValue(ids[i], out NetworkClient client) || client.PlayerObject == null)
                {
                    continue;
                }

                DungeonAgent agent = client.PlayerObject.GetComponent<DungeonAgent>();
                if (agent != null)
                {
                    agent.ServerTeleportTo(LobbyRules.LobbySpawnPosition(index), LobbyRules.LobbySpawnYaw(index));
                }

                index++;
            }
        }

        public LobbyActionResult ServerStartRound()
        {
            if (!IsSpawned || !IsServer)
            {
                return LobbyActionResult.NotServer;
            }

            EnsureBindings();
            if (_phase.Value != LobbyPhase.Lobby)
            {
                return LobbyActionResult.NotInLobby;
            }

            if (_cycle == null || !_cycle.IsSpawned || _economy == null || !_economy.IsSpawned)
            {
                return LobbyActionResult.MissingManagers;
            }

            if (_dungeon != null && _dungeon.IsSpawned)
            {
                _dungeon.ServerEndRun();
            }

            if (!_cycle.ServerReset())
            {
                return LobbyActionResult.MissingManagers;
            }

            if (_economy.BoundCycle != _cycle)
            {
                _economy.BindCycle(_cycle);
            }

            if (!_economy.ServerRestartRun())
            {
                return LobbyActionResult.MissingManagers;
            }

            if (NetworkManager != null)
            {
                List<ulong> ids = SortedConnectedClientIds();
                int index = 0;
                for (int i = 0; i < ids.Count; i++)
                {
                    if (!NetworkManager.ConnectedClients.TryGetValue(ids[i], out NetworkClient client) || client.PlayerObject == null)
                    {
                        continue;
                    }

                    PlayerInventory inventory = client.PlayerObject.GetComponent<PlayerInventory>();
                    if (inventory != null && inventory.IsSpawned)
                    {
                        inventory.ServerResetForNewRound();
                    }

                    PlayerCombat combat = client.PlayerObject.GetComponent<PlayerCombat>();
                    if (combat != null && combat.IsSpawned)
                    {
                        combat.ServerResetHp();
                    }

                    DungeonAgent agent = client.PlayerObject.GetComponent<DungeonAgent>();
                    if (agent != null)
                    {
                        agent.ServerTeleportTo(LobbyRules.LobbySpawnPosition(index), LobbyRules.LobbySpawnYaw(index));
                    }

                    index++;
                }
            }

            _roundNumber.Value = _roundNumber.Value + 1;
            _gameOverReason.Value = GameOverReason.None;
            _ending.Value = GameEnding.None;
            _endingHolderNumber.Value = 0;
            SetPhase(LobbyPhase.Playing);
            _cycle.ServerSetPaused(false);
            RoundStarted?.Invoke(_roundNumber.Value);
            return LobbyActionResult.Ok;
        }

        public bool ServerReturnToLobby()
        {
            if (!IsSpawned || !IsServer || (_phase.Value != LobbyPhase.GameOver && _phase.Value != LobbyPhase.Ending))
            {
                return false;
            }

            TeleportAllToLobby();
            _ending.Value = GameEnding.None;
            _endingHolderNumber.Value = 0;
            SetPhase(LobbyPhase.Lobby);
            _gameOverElapsed = 0f;
            EnforcePause();
            return true;
        }

        /// <summary>
        /// Server-only (Plan 9): resume a saved run from the lobby without resetting managers.
        /// Teleports everyone home, restores the round counter and moves straight to Playing.
        /// </summary>
        public LobbyActionResult ServerResumeRun(int roundNumber)
        {
            if (!IsSpawned || !IsServer)
            {
                return LobbyActionResult.NotServer;
            }

            EnsureBindings();
            if (_phase.Value != LobbyPhase.Lobby)
            {
                return LobbyActionResult.NotInLobby;
            }

            if (_cycle == null || !_cycle.IsSpawned || _economy == null || !_economy.IsSpawned)
            {
                return LobbyActionResult.MissingManagers;
            }

            if (_dungeon != null && _dungeon.IsSpawned)
            {
                _dungeon.ServerEndRun();
            }

            TeleportAllToLobby();
            _roundNumber.Value = Mathf.Max(1, roundNumber);
            _gameOverReason.Value = GameOverReason.None;
            _ending.Value = GameEnding.None;
            _endingHolderNumber.Value = 0;
            SetPhase(LobbyPhase.Playing);
            _cycle.ServerSetPaused(false);
            _gameOverElapsed = 0f;
            RoundStarted?.Invoke(_roundNumber.Value);
            return LobbyActionResult.Ok;
        }

        // DEV-ONLY (host, Play Mode): settles tax rounds until the run ends so the lobby flow can be
        // exercised quickly. No keybinding, no build surface.
        [ContextMenu("DEV: Force Game Over (host)")]
        private void DevForceGameOver()
        {
            if (!Application.isPlaying || !IsServer || !IsSpawned || _phase.Value != LobbyPhase.Playing)
            {
                return;
            }

            EnsureBindings();
            if (_economy == null || !_economy.IsSpawned)
            {
                return;
            }

            for (int guard = 0; guard < 6 && !_economy.IsGameOver; guard++)
            {
                _economy.ServerAdvanceDay(_economy.DueDay + 1);
            }
        }
    }
}
