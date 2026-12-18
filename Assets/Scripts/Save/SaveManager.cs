using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Host-local save/load orchestration for Midnight Harvest (Plan 9). Lives on the host only
    /// (clients stay dormant: IsHostActive is false and the store is never touched). Captures the
    /// persistent daytime state of the spawned managers into save.json through an ISaveStore,
    /// autosaves while Playing + Day (poll + debounce), checkpoints at Day→Night, deletes the run
    /// save on every GameOver, records the hidden ending in profile.json, and restores saved runs
    /// from the lobby (Continue) or starts a fresh one (New Game). Clients receive restored state
    /// through the existing NetworkVariables/NetworkLists, just like a late join.
    /// </summary>
    [AddComponentMenu("ChromaDemo/Save Manager")]
    public sealed class SaveManager : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private float autosaveDebounceSeconds = SaveRules.DefaultAutosaveDebounceSeconds;
        [SerializeField] private float pollIntervalSeconds = SaveRules.DefaultPollIntervalSeconds;

        private ISaveStore _store;
        private ProfileDto _profile = SaveRules.SanitizeProfile(null);
        private LobbyManager _lobby;
        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private FarmManager _farm;
        private bool _subscribed;
        private bool _runActive;
        private bool _appliedContinue;
        private SavePlayerDto[] _runPlayers;
        private readonly HashSet<ulong> _restoredClients = new HashSet<ulong>();
        private string _lastSavedJson;
        private float _pendingSince = -1f;
        private float _pollTimer;
        private bool _cacheDirty = true;
        private SaveFileDto _cachedResumable;

        public ISaveStore Store => _store;

        public NetworkManager BoundNetworkManager => networkManager;

        public bool IsHostActive
        {
            get
            {
                return networkManager != null
                    && networkManager.IsServer
                    && networkManager.IsListening
                    && _lobby != null
                    && _lobby.IsSpawned
                    && _lobby.NetworkManager == networkManager;
            }
        }

        public bool IsRunActive => _runActive;

        public ProfileDto Profile => _profile;

        /// <summary>Cached, lobby-only view of a resumable save (null while playing / no valid save).</summary>
        public SaveFileDto ResumableSave
        {
            get
            {
                if (!IsHostActive || _lobby == null || _lobby.Phase != LobbyPhase.Lobby)
                {
                    return null;
                }

                if (_cacheDirty)
                {
                    _cacheDirty = false;
                    _cachedResumable = TryGetResumableSave(out SaveFileDto save) ? save : null;
                }

                return _cachedResumable;
            }
        }

        public bool HasResumableSave => ResumableSave != null;

        /// <summary>
        /// Test / tool hook: when set, SaveManagers created without an explicit store take one from
        /// this factory instead of the real player save folder. Null in normal play (file store).
        /// </summary>
        public static Func<ISaveStore> DefaultStoreFactory;

        private static ISaveStore CreateDefaultStore()
        {
            Func<ISaveStore> factory = DefaultStoreFactory;
            return factory != null ? factory() : FileSaveStore.CreateDefault();
        }

        public void ConfigureServer(
            ISaveStore store,
            NetworkManager manager = null,
            float autosaveDebounceSeconds = SaveRules.DefaultAutosaveDebounceSeconds,
            float pollIntervalSeconds = SaveRules.DefaultPollIntervalSeconds)
        {
            _store = store ?? CreateDefaultStore();
            this.autosaveDebounceSeconds = Mathf.Max(0f, autosaveDebounceSeconds);
            this.pollIntervalSeconds = Mathf.Max(0.01f, pollIntervalSeconds);
            _cacheDirty = true;
            if (manager != null && manager != networkManager)
            {
                bool active = isActiveAndEnabled;
                if (active)
                {
                    UnsubscribeNetwork();
                }

                networkManager = manager;
                if (active)
                {
                    SubscribeNetwork();
                    if (networkManager != null && networkManager.IsServer && networkManager.IsListening)
                    {
                        BeginServerSession();
                    }
                }
            }
        }

        private void Awake()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<NetworkManager>();
            }

            if (networkManager == null)
            {
                networkManager = FindFirstObjectByType<NetworkManager>();
            }

            if (_store == null)
            {
                _store = CreateDefaultStore();
            }

            if (_profile == null)
            {
                _profile = SaveRules.SanitizeProfile(null);
            }
        }

        private void OnEnable()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<NetworkManager>();
                if (networkManager == null)
                {
                    networkManager = FindFirstObjectByType<NetworkManager>();
                }
            }

            SubscribeNetwork();
            if (networkManager != null && networkManager.IsServer && networkManager.IsListening)
            {
                BeginServerSession();
            }
        }

        private void OnDisable()
        {
            UnsubscribeNetwork();
            Unbind();
        }

        private void OnApplicationQuit()
        {
            FlushBeforeQuit();
        }

        private void SubscribeNetwork()
        {
            if (_subscribed || networkManager == null)
            {
                return;
            }

            _subscribed = true;
            networkManager.OnServerStarted += HandleServerStarted;
            networkManager.OnServerStopped += HandleServerStopped;
            networkManager.OnClientDisconnectCallback += HandleClientDisconnected;
        }

        private void UnsubscribeNetwork()
        {
            if (!_subscribed || networkManager == null)
            {
                return;
            }

            _subscribed = false;
            networkManager.OnServerStarted -= HandleServerStarted;
            networkManager.OnServerStopped -= HandleServerStopped;
            networkManager.OnClientDisconnectCallback -= HandleClientDisconnected;
        }

        private void HandleServerStarted()
        {
            BeginServerSession();
        }

        private void HandleServerStopped(bool wasHost)
        {
            _runActive = false;
            _appliedContinue = false;
            _runPlayers = null;
            _restoredClients.Clear();
            _lastSavedJson = null;
            _pendingSince = -1f;
            _pollTimer = 0f;
            Unbind();
            _cacheDirty = true;
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            _restoredClients.Remove(clientId);
        }

        private void BeginServerSession()
        {
            _runActive = false;
            _appliedContinue = false;
            _runPlayers = null;
            _restoredClients.Clear();
            _lastSavedJson = null;
            _pendingSince = -1f;
            _pollTimer = 0f;
            Unbind();
            LoadProfile();
            _cacheDirty = true;
        }

        private void Update()
        {
            if (networkManager == null || !networkManager.IsServer || !networkManager.IsListening)
            {
                return;
            }

            EnsureBindings();
            if (_lobby == null)
            {
                return;
            }

            UpdateLateJoinRestore();
            UpdateAutosave();
        }

        private void EnsureBindings()
        {
            if (networkManager == null)
            {
                return;
            }

            LobbyManager lobby = FindSpawned<LobbyManager>();
            if (lobby != _lobby)
            {
                BindLobby(lobby);
            }

            DayNightCycle cycle = FindSpawned<DayNightCycle>();
            if (cycle != _cycle)
            {
                BindCycle(cycle);
            }

            EconomyManager economy = FindSpawned<EconomyManager>();
            if (economy != _economy)
            {
                BindEconomy(economy);
            }

            FarmManager farm = FindSpawned<FarmManager>();
            if (farm != _farm)
            {
                _farm = farm;
            }
        }

        private T FindSpawned<T>() where T : NetworkBehaviour
        {
            foreach (T candidate in FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == networkManager)
                {
                    return candidate;
                }
            }

            return null;
        }

        private void BindLobby(LobbyManager lobby)
        {
            if (_lobby != null)
            {
                _lobby.RoundStarted -= HandleRoundStarted;
                _lobby.EndingShown -= HandleEndingShown;
            }

            _lobby = lobby;
            if (_lobby != null)
            {
                _lobby.RoundStarted += HandleRoundStarted;
                _lobby.EndingShown += HandleEndingShown;
                _cacheDirty = true;
            }
        }

        private void BindCycle(DayNightCycle cycle)
        {
            if (_cycle != null)
            {
                _cycle.PhaseChanged -= HandleCyclePhaseChanged;
            }

            _cycle = cycle;
            if (_cycle != null)
            {
                _cycle.PhaseChanged += HandleCyclePhaseChanged;
            }
        }

        private void BindEconomy(EconomyManager economy)
        {
            if (_economy != null)
            {
                _economy.GameOverStarted -= HandleGameOverStarted;
            }

            _economy = economy;
            if (_economy != null)
            {
                _economy.GameOverStarted += HandleGameOverStarted;
            }
        }

        private void Unbind()
        {
            BindLobby(null);
            BindCycle(null);
            BindEconomy(null);
            _farm = null;
        }

        private void HandleRoundStarted(int roundNumber)
        {
            _cacheDirty = true;
            if (_appliedContinue)
            {
                return;
            }

            _runActive = true;
            _runPlayers = null;
            _restoredClients.Clear();
            _lastSavedJson = null;
            _pendingSince = -1f;
            _pollTimer = 0f;
            ServerSaveNow();
        }

        private void HandleCyclePhaseChanged(DayNightChange change)
        {
            if (!IsHostActive || !_runActive)
            {
                return;
            }

            if (change.NewPhase == DayNightPhase.Night)
            {
                // End-of-day checkpoint: saved fields do not depend on the dungeon that is starting.
                ServerSaveNow();
            }
            else if (change.NewPhase == DayNightPhase.Day)
            {
                MarkPending();
            }
        }

        private void MarkPending()
        {
            if (_pendingSince < 0f)
            {
                _pendingSince = Time.unscaledTime;
            }
        }

        private void HandleGameOverStarted(GameOverReason reason)
        {
            _runActive = false;
            _runPlayers = null;
            _restoredClients.Clear();
            _pendingSince = -1f;
            _lastSavedJson = null;
            DeleteRunSave();
        }

        private void HandleEndingShown(GameEnding ending)
        {
            if (ending == GameEnding.None)
            {
                return;
            }

            _profile.RoyalBladeUnlocked = _profile.RoyalBladeUnlocked || ending == GameEnding.RoyalBlade;
            _profile.LastEnding = ending;
            _profile.LastEndingHolderNumber = _lobby != null ? Mathf.Max(0, _lobby.EndingHolderNumber) : 0;
            _profile.LastEndingUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
            WriteProfile();

            _runActive = false;
            _runPlayers = null;
            _restoredClients.Clear();
            _pendingSince = -1f;
            _lastSavedJson = null;
            DeleteRunSave();
        }

        private void DeleteRunSave()
        {
            if (_store != null)
            {
                _store.Delete(SaveRules.SaveFileName);
            }

            _cacheDirty = true;
        }

        /// <summary>
        /// Builds the DTO that would be saved right now. SavedAtUtc is left empty so the JSON of a
        /// snapshot is stable for change detection; WriteSnapshot stamps the timestamp.
        /// </summary>
        public SaveFileDto BuildSnapshot()
        {
            if (_lobby == null || _economy == null || _farm == null || _cycle == null)
            {
                return null;
            }

            var bySlot = new Dictionary<int, SavePlayerDto>();
            if (_runPlayers != null)
            {
                for (int i = 0; i < _runPlayers.Length; i++)
                {
                    SavePlayerDto carried = _runPlayers[i];
                    if (carried != null && carried.Slot >= 0 && carried.Slot < SaveRules.MaxPlayers)
                    {
                        bySlot[carried.Slot] = carried;
                    }
                }
            }

            if (networkManager != null)
            {
                var ids = new List<ulong>(networkManager.ConnectedClientsIds);
                ids.Sort();
                int count = Mathf.Min(ids.Count, SaveRules.MaxPlayers);
                for (int i = 0; i < count; i++)
                {
                    if (!networkManager.ConnectedClients.TryGetValue(ids[i], out NetworkClient client) || client.PlayerObject == null)
                    {
                        continue;
                    }

                    PlayerInventory inventory = client.PlayerObject.GetComponent<PlayerInventory>();
                    if (inventory == null || !inventory.IsSpawned)
                    {
                        continue;
                    }

                    SavePlayerDto record = inventory.CaptureSave(i);
                    PlayerCombat combat = client.PlayerObject.GetComponent<PlayerCombat>();
                    record.Hp = combat != null ? combat.Hp : CombatRules.MaxHp;
                    bySlot[i] = record;
                }
            }

            var players = new List<SavePlayerDto>(bySlot.Values);
            players.Sort((a, b) => a.Slot.CompareTo(b.Slot));
            return new SaveFileDto
            {
                Version = SaveRules.CurrentVersion,
                SavedAtUtc = string.Empty,
                DayNumber = _cycle.DayNumber,
                RoundNumber = _lobby.RoundNumber,
                Economy = _economy.CaptureSave(),
                Farm = _farm.CaptureSave(),
                Players = players.ToArray(),
            };
        }

        private bool WriteSnapshot()
        {
            SaveFileDto snapshot = BuildSnapshot();
            if (snapshot == null)
            {
                return false;
            }

            return WriteSnapshot(snapshot, SaveJson.ToJson(snapshot));
        }

        private bool WriteSnapshot(SaveFileDto snapshot, string snapshotJson)
        {
            if (_store == null || snapshot == null)
            {
                return false;
            }

            SaveFileDto toWrite = new SaveFileDto
            {
                Version = SaveRules.CurrentVersion,
                SavedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                DayNumber = snapshot.DayNumber,
                RoundNumber = snapshot.RoundNumber,
                Economy = snapshot.Economy,
                Farm = snapshot.Farm,
                Players = snapshot.Players,
            };

            if (!_store.Write(SaveRules.SaveFileName, SaveJson.ToJson(toWrite)))
            {
                return false;
            }

            _lastSavedJson = snapshotJson;
            _pendingSince = -1f;
            _pollTimer = 0f;
            _runPlayers = snapshot.Players ?? new SavePlayerDto[0];
            if (snapshot.DayNumber > _profile.HighestDayReached)
            {
                _profile.HighestDayReached = snapshot.DayNumber;
                WriteProfile();
            }

            _cacheDirty = true;
            return true;
        }

        private void UpdateAutosave()
        {
            bool canAutosave = IsHostActive
                && _runActive
                && _lobby.Phase == LobbyPhase.Playing
                && _cycle != null && _cycle.IsSpawned && _cycle.CurrentPhase == DayNightPhase.Day && !_cycle.IsPaused
                && _economy != null && !_economy.IsGameOver;
            if (!canAutosave)
            {
                _pendingSince = -1f;
                _pollTimer = 0f;
                return;
            }

            _pollTimer += Time.unscaledDeltaTime;
            if (_pollTimer < pollIntervalSeconds)
            {
                return;
            }

            _pollTimer = 0f;
            SaveFileDto snapshot = BuildSnapshot();
            if (snapshot == null)
            {
                return;
            }

            string json = SaveJson.ToJson(snapshot);
            if (_lastSavedJson != null && json == _lastSavedJson)
            {
                _pendingSince = -1f;
                return;
            }

            if (_pendingSince < 0f)
            {
                _pendingSince = Time.unscaledTime;
            }

            if (Time.unscaledTime - _pendingSince < autosaveDebounceSeconds)
            {
                return;
            }

            WriteSnapshot(snapshot, json);
        }

        /// <summary>Writes the current daytime state immediately. Only works while Playing and not game over.</summary>
        public bool ServerSaveNow()
        {
            if (!IsHostActive || !_runActive)
            {
                return false;
            }

            if (_lobby.Phase != LobbyPhase.Playing)
            {
                return false;
            }

            if (_economy == null || _economy.IsGameOver)
            {
                return false;
            }

            return WriteSnapshot();
        }

        /// <summary>Flush before quitting the game: only writes during the day (Night keeps the end-of-day checkpoint).</summary>
        public bool FlushBeforeQuit()
        {
            if (!IsHostActive || !_runActive)
            {
                return false;
            }

            if (_lobby.Phase != LobbyPhase.Playing)
            {
                return false;
            }

            if (_economy != null && _economy.IsGameOver)
            {
                return false;
            }

            if (_cycle == null || !_cycle.IsSpawned || _cycle.CurrentPhase != DayNightPhase.Day)
            {
                return false;
            }

            return WriteSnapshot();
        }

        public bool TryGetResumableSave(out SaveFileDto save)
        {
            save = null;
            if (!IsHostActive || _store == null)
            {
                return false;
            }

            if (!_store.TryRead(SaveRules.SaveFileName, out string raw) || string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            if (!SaveJson.TryFromJson(raw, out SaveFileDto dto))
            {
                QuarantineCorrupt(raw);
                return false;
            }

            dto = SaveRules.SanitizeSave(dto);
            if (dto == null)
            {
                QuarantineCorrupt(raw);
                return false;
            }

            save = dto;
            return true;
        }

        private void QuarantineCorrupt(string raw)
        {
            if (_store == null)
            {
                return;
            }

            _store.Write(SaveRules.CorruptFileName, raw ?? string.Empty);
            _store.Delete(SaveRules.SaveFileName);
            _cacheDirty = true;
        }

        /// <summary>
        /// Host-only Continue: restores the saved run onto the spawned managers and connected
        /// players, then resumes the lobby directly into Playing. Returns false when there is no
        /// valid save or the lobby is not in the Lobby phase.
        /// </summary>
        public bool ServerContinue()
        {
            if (!IsHostActive || _lobby.Phase != LobbyPhase.Lobby)
            {
                return false;
            }

            if (!TryGetResumableSave(out SaveFileDto save))
            {
                return false;
            }

            if (_cycle == null || _economy == null || _farm == null)
            {
                return false;
            }

            _appliedContinue = true;
            try
            {
                if (!_cycle.ServerRestoreDay(save.DayNumber))
                {
                    return false;
                }

                if (!_economy.ServerRestoreState(save.Economy))
                {
                    return false;
                }

                if (!_farm.ServerRestoreState(save.Farm))
                {
                    return false;
                }

                _restoredClients.Clear();
                RestoreConnectedPlayersFromSave(save);
                LobbyActionResult result = _lobby.ServerResumeRun(save.RoundNumber);
                if (result != LobbyActionResult.Ok)
                {
                    return false;
                }

                _runPlayers = save.Players ?? new SavePlayerDto[0];
                _runActive = true;
                _lastSavedJson = null;
                _pendingSince = -1f;
                _pollTimer = 0f;
                _cacheDirty = true;
                return true;
            }
            finally
            {
                _appliedContinue = false;
            }
        }

        private void RestoreConnectedPlayersFromSave(SaveFileDto save)
        {
            if (networkManager == null)
            {
                return;
            }

            var ids = new List<ulong>(networkManager.ConnectedClientsIds);
            ids.Sort();
            int count = Mathf.Min(ids.Count, SaveRules.MaxPlayers);
            for (int i = 0; i < count; i++)
            {
                ulong clientId = ids[i];
                if (!networkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
                {
                    continue;
                }

                PlayerInventory inventory = client.PlayerObject.GetComponent<PlayerInventory>();
                if (inventory == null || !inventory.IsSpawned)
                {
                    continue;
                }

                SavePlayerDto record = SaveRules.FindPlayerRecord(save.Players, i);
                if (record != null)
                {
                    ApplySavedRecord(inventory, client.PlayerObject.GetComponent<PlayerCombat>(), record);
                }
                else
                {
                    inventory.ServerResetForNewRound();
                    PlayerCombat combat = client.PlayerObject.GetComponent<PlayerCombat>();
                    if (combat != null)
                    {
                        combat.ServerResetHp();
                    }
                }

                _restoredClients.Add(clientId);
            }
        }

        /// <summary>Host-only New Game: deletes the old run save and starts a fresh Day 1 run via the lobby.</summary>
        public bool ServerNewGame()
        {
            if (!IsHostActive || _lobby.Phase != LobbyPhase.Lobby)
            {
                return false;
            }

            DeleteRunSave();
            _runActive = false;
            _runPlayers = null;
            _restoredClients.Clear();
            _lastSavedJson = null;
            _pendingSince = -1f;
            _pollTimer = 0f;
            _cacheDirty = true;
            return _lobby.ServerStartRound() == LobbyActionResult.Ok;
        }

        private void UpdateLateJoinRestore()
        {
            if (!_runActive || _runPlayers == null || networkManager == null)
            {
                return;
            }

            var ids = new List<ulong>(networkManager.ConnectedClientsIds);
            ids.Sort();
            int count = Mathf.Min(ids.Count, SaveRules.MaxPlayers);
            for (int i = 0; i < count; i++)
            {
                ulong clientId = ids[i];
                if (_restoredClients.Contains(clientId))
                {
                    continue;
                }

                if (!networkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
                {
                    continue;
                }

                PlayerInventory inventory = client.PlayerObject.GetComponent<PlayerInventory>();
                if (inventory == null || !inventory.IsSpawned)
                {
                    continue;
                }

                SavePlayerDto record = SaveRules.FindPlayerRecord(_runPlayers, i);
                if (record != null)
                {
                    ServerApplySavedRecordToClient(clientId, record);
                }

                _restoredClients.Add(clientId);
            }
        }

        public bool ServerApplySavedRecordToClient(ulong clientId, SavePlayerDto record)
        {
            if (networkManager == null || !networkManager.IsServer || !networkManager.IsListening || record == null)
            {
                return false;
            }

            if (!networkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return false;
            }

            PlayerInventory inventory = client.PlayerObject.GetComponent<PlayerInventory>();
            if (inventory == null || !inventory.IsSpawned)
            {
                return false;
            }

            return ApplySavedRecord(inventory, client.PlayerObject.GetComponent<PlayerCombat>(), record);
        }

        /// <summary>Server-only: apply one saved player record to the given inventory/combat pair.</summary>
        public static bool ApplySavedRecord(PlayerInventory inventory, PlayerCombat combat, SavePlayerDto record)
        {
            if (inventory == null || record == null)
            {
                return false;
            }

            bool ok = inventory.ServerRestoreState(record);
            if (combat != null)
            {
                combat.ServerRestoreHp(record.Hp);
            }

            return ok;
        }

        private void LoadProfile()
        {
            _profile = SaveRules.SanitizeProfile(null);
            if (_store == null)
            {
                return;
            }

            if (!_store.TryRead(SaveRules.ProfileFileName, out string raw) || string.IsNullOrWhiteSpace(raw))
            {
                return;
            }

            if (!SaveJson.TryFromJson(raw, out ProfileDto dto) || dto == null)
            {
                return;
            }

            _profile = SaveRules.SanitizeProfile(dto);
        }

        private void WriteProfile()
        {
            if (_store == null)
            {
                return;
            }

            _profile.Version = SaveRules.CurrentVersion;
            _store.Write(SaveRules.ProfileFileName, SaveJson.ToJson(_profile));
        }
    }
}
