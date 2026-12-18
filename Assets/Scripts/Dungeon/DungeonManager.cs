using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative dungeon run for Midnight Harvest (Plan 6). The server owns every
    /// NetworkVariable/NetworkList (active flag, run day/seed, participants and relic pickups);
    /// clients send intents through [ServerRpc] only and read replicated state. The room layout is
    /// derived locally on every peer from the replicated RunSeed (DungeonGenerator). Night starts
    /// a run, extracting/dying until everyone is out ends it through DayNightCycle.ServerEndNight.
    /// Plan 7 hooks: ServerMarkDead + MonsterSpawn points in DungeonRunView.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class DungeonManager : NetworkBehaviour
    {
        [SerializeField] private int seedOverride = 0;

        private readonly NetworkVariable<bool> _isActive = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _runDay = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _runSeed = new NetworkVariable<int>(
            0, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkList<DungeonPlayerEntry> _players = new NetworkList<DungeonPlayerEntry>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkList<DungeonRelicEntry> _relics = new NetworkList<DungeonRelicEntry>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkList<DungeonPartEntry> _parts = new NetworkList<DungeonPartEntry>(
            null, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<bool> _bossDefeated = new NetworkVariable<bool>(
            false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<GameEnding> _ending = new NetworkVariable<GameEnding>(
            GameEnding.None, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<ulong> _endingHolder = new NetworkVariable<ulong>(
            EndingRules.NoHolder, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly HashSet<ulong> _syntheticParticipants = new HashSet<ulong>();

        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private bool _finishing;
        private bool _wiping;

        public bool IsActive => _isActive.Value;

        public int RunDay => _runDay.Value;

        public int RunSeed => _runSeed.Value;

        public int PlayerCount => _players.Count;

        public int RelicCount => _relics.Count;

        public int PartCount => _parts.Count;

        public bool BossDefeated => _bossDefeated.Value;

        public GameEnding Ending => _ending.Value;

        public bool HasEnding => _ending.Value != GameEnding.None;

        public ulong EndingHolderClientId => _endingHolder.Value;

        public DayNightCycle BoundCycle => _cycle;

        public EconomyManager BoundEconomy => _economy;

        public DungeonPlayerStatus LocalPlayerStatus
        {
            get
            {
                if (!IsSpawned || NetworkManager == null)
                {
                    return DungeonPlayerStatus.None;
                }

                return TryGetPlayer(NetworkManager.LocalClientId, out DungeonPlayerEntry entry) ? entry.Status : DungeonPlayerStatus.None;
            }
        }

        public int LocalFloor
        {
            get
            {
                if (!IsSpawned || NetworkManager == null)
                {
                    return 0;
                }

                return TryGetPlayer(NetworkManager.LocalClientId, out DungeonPlayerEntry entry) ? entry.Floor : 0;
            }
        }

        public event Action<int, int> RunStarted;

        public event Action RunEnded;

        public event Action<ulong, DungeonPlayerStatus, int> PlayerStateChanged;

        public event Action<ushort, ulong> RelicTaken;

        public event Action<ulong, int> PlayerDowned;

        public event Action<ulong, ulong> PlayerRevived;

        public event Action<ulong, ulong> BodyPickedUp;

        public event Action<ulong, ulong, int> BodyDropped;

        public event Action<ulong> PlayerLeftBehind;

        public event Action WipeStarted;

        public event Action BossDefeatedEvent;

        public event Action<ushort, ulong> PartTaken;

        public event Action<ushort, MonsterPartKind, int> PartDropAdded;

        public event Action<GameEnding, ulong> EndingReached;

        public void ConfigureServer(int forcedSeed)
        {
            seedOverride = Mathf.Max(0, forcedSeed);
        }

        public int EffectiveSeedForDay(int dayNumber)
        {
            return seedOverride > 0 ? seedOverride : DungeonRules.SeedForDay(dayNumber);
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            _isActive.Value = false;
            _runDay.Value = 0;
            _runSeed.Value = 0;
            _players.Clear();
            _relics.Clear();
            _parts.Clear();
            _bossDefeated.Value = false;
            _ending.Value = GameEnding.None;
            _endingHolder.Value = EndingRules.NoHolder;
            _syntheticParticipants.Clear();
            _wiping = false;
        }

        public override void OnNetworkDespawn()
        {
            BindCycle(null);
            _economy = null;
            _finishing = false;
            _wiping = false;
            _syntheticParticipants.Clear();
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

        public void BindEconomy(EconomyManager economy)
        {
            _economy = economy;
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

            if (_economy == null || !_economy.IsSpawned || _economy.NetworkManager != NetworkManager)
            {
                EconomyManager found = FindSpawnedEconomy();
                if (found != _economy)
                {
                    BindEconomy(found);
                }
            }

            if (IsServer)
            {
                UpdateServer();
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

        private void HandleCyclePhaseChanged(DayNightChange change)
        {
            if (!IsServer)
            {
                return;
            }

            if (change.NewPhase == DayNightPhase.Night)
            {
                if (_economy != null && _economy.IsGameOver)
                {
                    return;
                }

                ServerStartRun(change.DayNumber, EffectiveSeedForDay(change.DayNumber));
            }
            else if (change.NewPhase == DayNightPhase.Day)
            {
                ServerEndRun();
            }
        }

        private void UpdateServer()
        {
            if (!IsActive)
            {
                // Recovery: if Night is running without an active dungeon (e.g. the host restarted a
                // game-over run with R during an untimed Night, or the cycle spawned before binding),
                // start a run so players can still enter and end the night normally.
                // Plan 8: never resurrect a run while the lobby owns a paused Night (GameOver /
                // Ending / Lobby overlays) — otherwise the Ending overlay would restart floor 1.
                if (!_finishing && _cycle != null && _cycle.IsSpawned && !_cycle.IsPaused && _cycle.CurrentPhase == DayNightPhase.Night
                    && _economy != null && !_economy.IsGameOver)
                {
                    ServerStartRun(_cycle.DayNumber, EffectiveSeedForDay(_cycle.DayNumber));
                }

                return;
            }

            bool changed = false;
            var connected = new List<ulong>(NetworkManager.ConnectedClientsIds);
            for (int i = 0; i < connected.Count; i++)
            {
                ulong clientId = connected[i];
                if (IndexOfPlayer(clientId) >= 0)
                {
                    continue;
                }

                if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
                {
                    continue;
                }

                AddParticipantInternal(clientId);
                DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(_runSeed.Value, 1);
                TeleportClient(clientId, DungeonRules.StartSpawnPosition(floor1), DungeonRules.SpawnYaw);
                changed = true;
            }

            for (int i = 0; i < _players.Count; i++)
            {
                DungeonPlayerEntry entry = _players[i];
                if (_syntheticParticipants.Contains(entry.ClientId))
                {
                    continue;
                }

                if (entry.Status == DungeonPlayerStatus.InDungeon)
                {
                    if (!connected.Contains(entry.ClientId))
                    {
                        ReleaseCarriedBodies(entry.ClientId, entry.Floor);
                        _players[i] = new DungeonPlayerEntry(entry.ClientId, entry.Floor, DungeonPlayerStatus.Extracted);
                        PlayerStateChanged?.Invoke(entry.ClientId, DungeonPlayerStatus.Extracted, entry.Floor);
                        changed = true;
                    }
                }
                else if (entry.Status == DungeonPlayerStatus.Body)
                {
                    if (!connected.Contains(entry.ClientId))
                    {
                        MarkBodyAbandoned(i);
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                TryFinishRun();
            }
        }

        private void AddParticipantInternal(ulong clientId)
        {
            _players.Add(new DungeonPlayerEntry(clientId, 1, DungeonPlayerStatus.InDungeon));
            PlayerStateChanged?.Invoke(clientId, DungeonPlayerStatus.InDungeon, 1);
        }

        private void TeleportClient(ulong clientId, Vector3 position, float yawDegrees)
        {
            if (NetworkManager == null)
            {
                return;
            }

            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return;
            }

            DungeonAgent agent = client.PlayerObject.GetComponent<DungeonAgent>();
            if (agent != null)
            {
                agent.ServerTeleportTo(position, yawDegrees);
            }
        }

        private PlayerInventory GetPlayerInventory(ulong clientId)
        {
            if (NetworkManager == null)
            {
                return null;
            }

            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return null;
            }

            return client.PlayerObject.GetComponent<PlayerInventory>();
        }

        private int IndexOfPlayer(ulong clientId)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                if (_players[i].ClientId == clientId)
                {
                    return i;
                }
            }

            return -1;
        }

        private int IndexOfRelic(ushort relicId)
        {
            for (int i = 0; i < _relics.Count; i++)
            {
                if (_relics[i].RelicId == relicId)
                {
                    return i;
                }
            }

            return -1;
        }

        private List<DungeonPlayerEntry> SnapshotPlayers()
        {
            var snapshot = new List<DungeonPlayerEntry>(_players.Count);
            for (int i = 0; i < _players.Count; i++)
            {
                snapshot.Add(_players[i]);
            }

            return snapshot;
        }

        public bool TryGetPlayer(ulong clientId, out DungeonPlayerEntry entry)
        {
            int index = IndexOfPlayer(clientId);
            if (index >= 0)
            {
                entry = _players[index];
                return true;
            }

            entry = default(DungeonPlayerEntry);
            return false;
        }

        public DungeonPlayerEntry GetPlayer(int index)
        {
            if (index < 0 || index >= _players.Count)
            {
                return default(DungeonPlayerEntry);
            }

            return _players[index];
        }

        public bool TryGetRelic(ushort relicId, out DungeonRelicEntry entry)
        {
            int index = IndexOfRelic(relicId);
            if (index >= 0)
            {
                entry = _relics[index];
                return true;
            }

            entry = default(DungeonRelicEntry);
            return false;
        }

        public DungeonRelicEntry GetRelic(int index)
        {
            if (index < 0 || index >= _relics.Count)
            {
                return default(DungeonRelicEntry);
            }

            return _relics[index];
        }

        public bool IsRelicTaken(ushort relicId)
        {
            return TryGetRelic(relicId, out DungeonRelicEntry entry) && entry.Taken;
        }

        private int IndexOfPart(ushort dropId)
        {
            for (int i = 0; i < _parts.Count; i++)
            {
                if (_parts[i].DropId == dropId)
                {
                    return i;
                }
            }

            return -1;
        }

        public DungeonPartEntry GetPart(int index)
        {
            if (index < 0 || index >= _parts.Count)
            {
                return default(DungeonPartEntry);
            }

            return _parts[index];
        }

        public bool TryGetPart(ushort dropId, out DungeonPartEntry entry)
        {
            int index = IndexOfPart(dropId);
            if (index >= 0)
            {
                entry = _parts[index];
                return true;
            }

            entry = default(DungeonPartEntry);
            return false;
        }

        public bool IsPartTaken(ushort dropId)
        {
            return TryGetPart(dropId, out DungeonPartEntry entry) && entry.Taken;
        }

        public int GetPlayerNumber(ulong clientId)
        {
            int index = IndexOfPlayer(clientId);
            return index >= 0 ? index + 1 : 0;
        }

        public bool IsCarryingBody(ulong carrierClientId)
        {
            return TryGetCarriedBody(carrierClientId, out _);
        }

        public bool TryGetCarriedBody(ulong carrierClientId, out ulong bodyClientId)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                DungeonPlayerEntry entry = _players[i];
                if (entry.Status == DungeonPlayerStatus.Body && entry.CarrierClientId == carrierClientId)
                {
                    bodyClientId = entry.ClientId;
                    return true;
                }
            }

            bodyClientId = ulong.MaxValue;
            return false;
        }

        private bool TryGetPlayerObject(ulong clientId, out GameObject playerObject)
        {
            playerObject = null;
            if (NetworkManager == null)
            {
                return false;
            }

            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return false;
            }

            playerObject = client.PlayerObject.gameObject;
            return true;
        }

        public bool ServerStartRun(int dayNumber, int seed)
        {
            if (!IsSpawned || !IsServer || _isActive.Value || _finishing)
            {
                return false;
            }

            EnsureEconomy();
            if (_economy != null && _economy.IsGameOver)
            {
                return false;
            }

            int day = dayNumber > 0 ? dayNumber : 1;
            _runDay.Value = day;
            _runSeed.Value = seed;
            _players.Clear();
            _relics.Clear();
            _parts.Clear();
            _bossDefeated.Value = false;
            _ending.Value = GameEnding.None;
            _endingHolder.Value = EndingRules.NoHolder;
            _syntheticParticipants.Clear();
            _wiping = false;

            DungeonRunLayout run = DungeonGenerator.GenerateRun(seed);
            int relicId = 0;
            for (int floor = 1; floor <= 4; floor++)
            {
                DungeonFloorLayout layout = run.GetFloor(floor);
                for (int cellIndex = 0; cellIndex < layout.CellCount; cellIndex++)
                {
                    int count = DungeonRules.RelicSpotsForKind(layout.GetCell(cellIndex).Kind);
                    for (int slot = 0; slot < count; slot++)
                    {
                        _relics.Add(new DungeonRelicEntry(relicId++, floor, cellIndex, slot, false));
                    }
                }
            }

            var connected = new List<ulong>(NetworkManager.ConnectedClientsIds);
            for (int i = 0; i < connected.Count; i++)
            {
                if (NetworkManager.ConnectedClients.TryGetValue(connected[i], out NetworkClient client) && client.PlayerObject != null)
                {
                    AddParticipantInternal(connected[i]);
                }
            }

            _isActive.Value = true;
            if (_economy != null)
            {
                _economy.ServerSetInDungeon(true);
            }

            for (int i = 0; i < _players.Count; i++)
            {
                if (TryGetPlayerObject(_players[i].ClientId, out GameObject participantObject))
                {
                    PlayerCombat participantCombat = participantObject.GetComponent<PlayerCombat>();
                    if (participantCombat != null && participantCombat.IsSpawned)
                    {
                        participantCombat.ServerResetHp();
                    }
                }
            }

            Vector3 spawn = DungeonRules.StartSpawnPosition(run.GetFloor(1));
            for (int i = 0; i < _players.Count; i++)
            {
                TeleportClient(_players[i].ClientId, spawn, DungeonRules.SpawnYaw);
            }

            RunStarted?.Invoke(day, seed);
            return true;
        }

        public DungeonActionResult ServerDescend(ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int index = IndexOfPlayer(clientId);
            if (index < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry entry = _players[index];
            if (entry.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            int floor = entry.Floor;
            if (floor >= DungeonRules.FinaleFloor)
            {
                return DungeonActionResult.AtBottom;
            }

            int next = floor + 1;
            _players[index] = new DungeonPlayerEntry(clientId, next, DungeonPlayerStatus.InDungeon);
            PlayerStateChanged?.Invoke(clientId, DungeonPlayerStatus.InDungeon, next);
            MoveCarriedBody(clientId, next);
            DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(_runSeed.Value, next);
            TeleportClient(clientId, DungeonRules.StartSpawnPosition(layout), DungeonRules.SpawnYaw);
            return DungeonActionResult.Ok;
        }

        public DungeonActionResult ServerAscend(ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int index = IndexOfPlayer(clientId);
            if (index < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry entry = _players[index];
            if (entry.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            int floor = entry.Floor;
            if (floor <= 1)
            {
                return DungeonActionResult.AtTop;
            }

            int next = floor - 1;
            _players[index] = new DungeonPlayerEntry(clientId, next, DungeonPlayerStatus.InDungeon);
            PlayerStateChanged?.Invoke(clientId, DungeonPlayerStatus.InDungeon, next);
            MoveCarriedBody(clientId, next);
            DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(_runSeed.Value, next);
            TeleportClient(clientId, DungeonRules.StairsReturnPosition(layout), DungeonRules.SpawnYaw);
            return DungeonActionResult.Ok;
        }

        public DungeonActionResult ServerExtract(ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int index = IndexOfPlayer(clientId);
            if (index < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry entry = _players[index];
            if (entry.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            if (entry.Floor != 1)
            {
                return DungeonActionResult.NotOnFloor;
            }

            if (IsCarryingBody(clientId))
            {
                return DungeonActionResult.CarryingBody;
            }

            int floor = entry.Floor;
            _players[index] = new DungeonPlayerEntry(clientId, floor, DungeonPlayerStatus.Extracted);
            PlayerStateChanged?.Invoke(clientId, DungeonPlayerStatus.Extracted, floor);
            TeleportClient(clientId, DungeonRules.HomeSpawnPosition(index), DungeonRules.HomeSpawnYaw(index));
            TryFinishRun();
            return DungeonActionResult.Ok;
        }

        public DungeonActionResult ServerMarkDead(ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int index = IndexOfPlayer(clientId);
            if (index < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry entry = _players[index];
            if (entry.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            ReleaseCarriedBodies(clientId, entry.Floor);
            _players[index] = new DungeonPlayerEntry(clientId, entry.Floor, DungeonPlayerStatus.Body, DungeonPlayerEntry.NoCarrier);
            PlayerStateChanged?.Invoke(clientId, DungeonPlayerStatus.Body, entry.Floor);
            PlayerDowned?.Invoke(clientId, entry.Floor);
            TryFinishRun();
            return DungeonActionResult.Ok;
        }

        public DungeonActionResult ServerPickupBody(ulong bodyClientId, ulong carrierClientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int carrierIndex = IndexOfPlayer(carrierClientId);
            if (carrierIndex < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry carrier = _players[carrierIndex];
            if (carrier.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            int bodyIndex = IndexOfPlayer(bodyClientId);
            if (bodyIndex < 0)
            {
                return DungeonActionResult.InvalidBody;
            }

            DungeonPlayerEntry body = _players[bodyIndex];
            if (body.Status != DungeonPlayerStatus.Body)
            {
                return DungeonActionResult.InvalidBody;
            }

            if (body.CarrierClientId != DungeonPlayerEntry.NoCarrier)
            {
                return DungeonActionResult.BodyTaken;
            }

            if (IsCarryingBody(carrierClientId))
            {
                return DungeonActionResult.AlreadyCarrying;
            }

            if (body.Floor != carrier.Floor)
            {
                return DungeonActionResult.NotOnFloor;
            }

            _players[bodyIndex] = new DungeonPlayerEntry(bodyClientId, body.Floor, DungeonPlayerStatus.Body, carrierClientId);
            BodyPickedUp?.Invoke(bodyClientId, carrierClientId);
            return DungeonActionResult.Ok;
        }

        public DungeonActionResult ServerDropBody(ulong carrierClientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int carrierIndex = IndexOfPlayer(carrierClientId);
            if (carrierIndex < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry carrier = _players[carrierIndex];
            if (carrier.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            if (!TryGetCarriedBody(carrierClientId, out ulong bodyClientId))
            {
                return DungeonActionResult.NotCarrying;
            }

            int bodyIndex = IndexOfPlayer(bodyClientId);
            DungeonPlayerEntry body = _players[bodyIndex];
            _players[bodyIndex] = new DungeonPlayerEntry(bodyClientId, carrier.Floor, DungeonPlayerStatus.Body, DungeonPlayerEntry.NoCarrier);
            BodyDropped?.Invoke(bodyClientId, carrierClientId, carrier.Floor);
            return DungeonActionResult.Ok;
        }

        public DungeonActionResult ServerReviveCarriedBody(ulong carrierClientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int carrierIndex = IndexOfPlayer(carrierClientId);
            if (carrierIndex < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry carrier = _players[carrierIndex];
            if (carrier.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            if (carrier.Floor != 1)
            {
                return DungeonActionResult.NotOnFloor;
            }

            if (!TryGetCarriedBody(carrierClientId, out ulong bodyClientId))
            {
                return DungeonActionResult.NotCarrying;
            }

            int bodyIndex = IndexOfPlayer(bodyClientId);
            _players[bodyIndex] = new DungeonPlayerEntry(bodyClientId, 1, DungeonPlayerStatus.InDungeon, DungeonPlayerEntry.NoCarrier);
            PlayerStateChanged?.Invoke(bodyClientId, DungeonPlayerStatus.InDungeon, 1);
            PlayerRevived?.Invoke(bodyClientId, carrierClientId);
            DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(_runSeed.Value, 1);
            TeleportClient(bodyClientId, DungeonRules.ReviveSpawnPosition(floor1), DungeonRules.ReviveSpawnYaw);
            if (TryGetPlayerObject(bodyClientId, out GameObject revivedObject))
            {
                PlayerCombat revivedCombat = revivedObject.GetComponent<PlayerCombat>();
                if (revivedCombat != null && revivedCombat.IsSpawned)
                {
                    revivedCombat.ServerRevive();
                }
            }

            return DungeonActionResult.Ok;
        }

        public bool ServerMarkBossDefeated()
        {
            if (!IsSpawned || !IsServer || !_isActive.Value || _bossDefeated.Value)
            {
                return false;
            }

            _bossDefeated.Value = true;
            BossDefeatedEvent?.Invoke();
            return true;
        }

        /// <summary>
        /// Plan 8 hidden ending: a player claims the royal blade at the floor-5 altar after the
        /// boss fell. Server-only; one claim per run.
        /// </summary>
        public DungeonActionResult ServerClaimRoyalBlade(ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            if (_ending.Value != GameEnding.None)
            {
                return DungeonActionResult.EndingAlreadyClaimed;
            }

            if (!_bossDefeated.Value)
            {
                return DungeonActionResult.AltarSealed;
            }

            int index = IndexOfPlayer(clientId);
            if (index < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry entry = _players[index];
            if (entry.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.NotInDungeon;
            }

            if (entry.Floor != DungeonRules.FinaleFloor)
            {
                return DungeonActionResult.NotOnFloor;
            }

            _ending.Value = GameEnding.RoyalBlade;
            _endingHolder.Value = clientId;
            EndingReached?.Invoke(GameEnding.RoyalBlade, clientId);
            return DungeonActionResult.Ok;
        }

        public int ServerAddPartDrop(MonsterPartKind kind, int count, int floor, Vector3 position)
        {
            if (!IsSpawned || !IsServer || !_isActive.Value || kind == MonsterPartKind.None || count <= 0)
            {
                return -1;
            }

            int dropId = _parts.Count;
            if (dropId > ushort.MaxValue)
            {
                return -1;
            }

            _parts.Add(new DungeonPartEntry(dropId, kind, floor, count, position, false));
            PartDropAdded?.Invoke((ushort)dropId, kind, count);
            return dropId;
        }

        public DungeonActionResult ServerPickupPart(ushort dropId, ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int playerIndex = IndexOfPlayer(clientId);
            if (playerIndex < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry player = _players[playerIndex];
            if (player.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            int partIndex = IndexOfPart(dropId);
            if (partIndex < 0)
            {
                return DungeonActionResult.InvalidPart;
            }

            DungeonPartEntry entry = _parts[partIndex];
            if (entry.Taken)
            {
                return DungeonActionResult.PartTaken;
            }

            if (entry.Floor != player.Floor)
            {
                return DungeonActionResult.NotOnFloor;
            }

            PlayerInventory inventory = GetPlayerInventory(clientId);
            if (inventory == null || !inventory.IsSpawned)
            {
                return DungeonActionResult.NoInventory;
            }

            float addWeight = MonsterRules.PartWeight(entry.PartKind) * entry.Count;
            if (inventory.Weight + addWeight > inventory.Capacity + ItemRules.WeightEpsilon)
            {
                return DungeonActionResult.TooHeavy;
            }

            if (!inventory.ServerAddMonsterPart(entry.PartKind, entry.Count))
            {
                return DungeonActionResult.NoInventory;
            }

            entry.Taken = true;
            _parts[partIndex] = entry;
            PartTaken?.Invoke(dropId, clientId);
            return DungeonActionResult.Ok;
        }

        /// <summary>
        /// TEST SEAM (Plan 7, server-only, no RPC): adds a participant without a live connection so
        /// multiplayer body/revive/wipe rules can be tested in a single-process host. Synthetic ids
        /// are skipped by the disconnect sweep and cleared when the run ends.
        /// </summary>
        public bool ServerAddTestParticipant(ulong clientId)
        {
            if (!IsSpawned || !IsServer || !_isActive.Value || IndexOfPlayer(clientId) >= 0)
            {
                return false;
            }

            _syntheticParticipants.Add(clientId);
            _players.Add(new DungeonPlayerEntry(clientId, 1, DungeonPlayerStatus.InDungeon));
            PlayerStateChanged?.Invoke(clientId, DungeonPlayerStatus.InDungeon, 1);
            return true;
        }

        public DungeonActionResult ServerPickupRelic(ushort relicId, ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int playerIndex = IndexOfPlayer(clientId);
            if (playerIndex < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry player = _players[playerIndex];
            if (player.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            int relicIndex = IndexOfRelic(relicId);
            if (relicIndex < 0)
            {
                return DungeonActionResult.InvalidRelic;
            }

            DungeonRelicEntry entry = _relics[relicIndex];
            if (entry.Taken)
            {
                return DungeonActionResult.RelicTaken;
            }

            if (entry.Floor != player.Floor)
            {
                return DungeonActionResult.NotOnFloor;
            }

            PlayerInventory inventory = GetPlayerInventory(clientId);
            if (inventory == null || !inventory.IsSpawned)
            {
                return DungeonActionResult.NoInventory;
            }

            if (inventory.Weight + DungeonRules.RelicWeight > inventory.Capacity + ItemRules.WeightEpsilon)
            {
                return DungeonActionResult.TooHeavy;
            }

            if (!inventory.ServerAddRelic(entry.Floor))
            {
                return DungeonActionResult.NoInventory;
            }

            entry.Taken = true;
            _relics[relicIndex] = entry;
            RelicTaken?.Invoke(relicId, clientId);
            return DungeonActionResult.Ok;
        }

        public DungeonActionResult ServerSellRelics(ulong clientId)
        {
            if (!IsSpawned || !IsServer)
            {
                return DungeonActionResult.NotServer;
            }

            if (!_isActive.Value)
            {
                return DungeonActionResult.NotActive;
            }

            int index = IndexOfPlayer(clientId);
            if (index < 0)
            {
                return DungeonActionResult.NoParticipant;
            }

            DungeonPlayerEntry player = _players[index];
            if (player.Status != DungeonPlayerStatus.InDungeon)
            {
                return DungeonActionResult.AlreadyOut;
            }

            if (player.Floor != 1)
            {
                return DungeonActionResult.NotOnFloor;
            }

            PlayerInventory inventory = GetPlayerInventory(clientId);
            if (inventory == null || !inventory.IsSpawned)
            {
                return DungeonActionResult.NoInventory;
            }

            if (inventory.RelicCount <= 0)
            {
                return DungeonActionResult.NoRelics;
            }

            EconomyManager economy = EnsureEconomy();
            if (economy == null || !economy.IsSpawned)
            {
                return DungeonActionResult.NoEconomy;
            }

            if (economy.IsGameOver)
            {
                return DungeonActionResult.GameOver;
            }

            int value = inventory.RelicValue;
            if (value <= 0)
            {
                return DungeonActionResult.NoRelics;
            }

            EconomyActionResult added = economy.ServerAddSpecialMoney(value);
            if (added != EconomyActionResult.Ok)
            {
                if (added == EconomyActionResult.NotServer)
                {
                    return DungeonActionResult.NotServer;
                }

                if (added == EconomyActionResult.GameOver)
                {
                    return DungeonActionResult.GameOver;
                }

                return DungeonActionResult.InvalidOffer;
            }

            inventory.ServerClearRelics();
            return DungeonActionResult.Ok;
        }

        public bool ServerEndRun()
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            bool wasActive = _isActive.Value;
            if (!wasActive && _runDay.Value == 0 && _players.Count == 0 && _relics.Count == 0)
            {
                return false;
            }

            if (wasActive)
            {
                for (int i = 0; i < _players.Count; i++)
                {
                    if (_players[i].Status == DungeonPlayerStatus.Body)
                    {
                        if (_wiping)
                        {
                            DungeonPlayerEntry entry = _players[i];
                            _players[i] = new DungeonPlayerEntry(entry.ClientId, entry.Floor, DungeonPlayerStatus.Dead, DungeonPlayerEntry.NoCarrier);
                        }
                        else
                        {
                            MarkBodyAbandoned(i);
                        }
                    }
                }

                for (int i = 0; i < _players.Count; i++)
                {
                    DungeonPlayerEntry entry = _players[i];
                    if (entry.Status == DungeonPlayerStatus.InDungeon || entry.Status == DungeonPlayerStatus.Dead || entry.Status == DungeonPlayerStatus.Body)
                    {
                        TeleportClient(entry.ClientId, DungeonRules.HomeSpawnPosition(i), DungeonRules.HomeSpawnYaw(i));
                    }
                }
            }

            _isActive.Value = false;
            _players.Clear();
            _relics.Clear();
            _parts.Clear();
            _syntheticParticipants.Clear();
            _runDay.Value = 0;
            _runSeed.Value = 0;
            _bossDefeated.Value = false;
            _ending.Value = GameEnding.None;
            _endingHolder.Value = EndingRules.NoHolder;
            EconomyManager economy = EnsureEconomy();
            if (economy != null)
            {
                economy.ServerSetInDungeon(false);
            }

            if (wasActive)
            {
                RunEnded?.Invoke();
            }

            return true;
        }

        private void TryFinishRun()
        {
            if (!IsSpawned || !IsServer || !_isActive.Value || _finishing || _wiping)
            {
                return;
            }

            List<DungeonPlayerEntry> snapshot = SnapshotPlayers();
            if (snapshot.Count == 0)
            {
                return;
            }

            bool anyInDungeon = false;
            bool anyBody = false;
            bool anyExtracted = false;
            for (int i = 0; i < snapshot.Count; i++)
            {
                DungeonPlayerStatus status = snapshot[i].Status;
                if (status == DungeonPlayerStatus.InDungeon)
                {
                    anyInDungeon = true;
                }
                else if (status == DungeonPlayerStatus.Body)
                {
                    anyBody = true;
                }
                else if (status == DungeonPlayerStatus.Extracted)
                {
                    anyExtracted = true;
                }
            }

            if (anyInDungeon)
            {
                return;
            }

            if (anyBody)
            {
                if (!anyExtracted)
                {
                    HandleWipe();
                    return;
                }

                AbandonBodies();
            }

            _finishing = true;
            bool ended = false;
            if (_cycle != null && _cycle.IsSpawned)
            {
                ended = _cycle.ServerEndNight();
            }

            if (!ended && IsSpawned && IsServer)
            {
                ServerEndRun();
            }

            _finishing = false;
        }

        private void HandleWipe()
        {
            if (!IsSpawned || !IsServer || _wiping)
            {
                return;
            }

            _wiping = true;
            WipeStarted?.Invoke();
            bool triggered = false;
            EconomyManager economy = EnsureEconomy();
            if (economy != null && economy.IsSpawned)
            {
                EconomyActionResult result = economy.ServerTriggerWipe();
                triggered = result == EconomyActionResult.Ok || result == EconomyActionResult.GameOver;
            }

            // A bound LobbyManager reacts to GameOverStarted synchronously and ends the run itself.
            if (IsSpawned && IsServer && _isActive.Value)
            {
                ServerEndRun();
            }

            if (!triggered && _cycle != null && _cycle.IsSpawned)
            {
                _cycle.ServerEndNight();
            }

            ResetConnectedPlayersForWipe();
            _wiping = false;
        }

        private void ResetConnectedPlayersForWipe()
        {
            if (NetworkManager == null)
            {
                return;
            }

            var ids = new List<ulong>(NetworkManager.ConnectedClientsIds);
            for (int i = 0; i < ids.Count; i++)
            {
                if (!TryGetPlayerObject(ids[i], out GameObject playerObject))
                {
                    continue;
                }

                PlayerInventory inventory = playerObject.GetComponent<PlayerInventory>();
                if (inventory != null && inventory.IsSpawned)
                {
                    inventory.ServerResetForNewRound();
                }

                PlayerCombat combat = playerObject.GetComponent<PlayerCombat>();
                if (combat != null && combat.IsSpawned)
                {
                    combat.ServerResetHp();
                }
            }
        }

        private void AbandonBodies()
        {
            for (int i = 0; i < _players.Count; i++)
            {
                if (_players[i].Status == DungeonPlayerStatus.Body)
                {
                    MarkBodyAbandoned(i);
                }
            }
        }

        private bool MarkBodyAbandoned(int index)
        {
            if (index < 0 || index >= _players.Count)
            {
                return false;
            }

            DungeonPlayerEntry entry = _players[index];
            if (entry.Status != DungeonPlayerStatus.Body)
            {
                return false;
            }

            _players[index] = new DungeonPlayerEntry(entry.ClientId, entry.Floor, DungeonPlayerStatus.Dead, DungeonPlayerEntry.NoCarrier);
            PlayerStateChanged?.Invoke(entry.ClientId, DungeonPlayerStatus.Dead, entry.Floor);
            PlayerLeftBehind?.Invoke(entry.ClientId);
            PlayerInventory inventory = GetPlayerInventory(entry.ClientId);
            if (inventory != null && inventory.IsSpawned)
            {
                inventory.ServerDropAllCarried();
            }

            return true;
        }

        private void ReleaseCarriedBodies(ulong carrierClientId, int floor)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                DungeonPlayerEntry entry = _players[i];
                if (entry.Status == DungeonPlayerStatus.Body && entry.CarrierClientId == carrierClientId)
                {
                    _players[i] = new DungeonPlayerEntry(entry.ClientId, floor, DungeonPlayerStatus.Body, DungeonPlayerEntry.NoCarrier);
                    BodyDropped?.Invoke(entry.ClientId, carrierClientId, floor);
                }
            }
        }

        private void MoveCarriedBody(ulong carrierClientId, int newFloor)
        {
            for (int i = 0; i < _players.Count; i++)
            {
                DungeonPlayerEntry entry = _players[i];
                if (entry.Status == DungeonPlayerStatus.Body && entry.CarrierClientId == carrierClientId)
                {
                    _players[i] = new DungeonPlayerEntry(entry.ClientId, newFloor, DungeonPlayerStatus.Body, carrierClientId);
                    PlayerStateChanged?.Invoke(entry.ClientId, DungeonPlayerStatus.Body, newFloor);
                }
            }
        }

        public void RequestDescend()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestDescendServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestDescendServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerDescend(rpcParams.Receive.SenderClientId);
        }

        public void RequestAscend()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestAscendServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestAscendServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerAscend(rpcParams.Receive.SenderClientId);
        }

        public void RequestExtract()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestExtractServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestExtractServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerExtract(rpcParams.Receive.SenderClientId);
        }

        public void RequestPickupRelic(ushort relicId)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestPickupRelicServerRpc(relicId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestPickupRelicServerRpc(ushort relicId, ServerRpcParams rpcParams = default)
        {
            ServerPickupRelic(relicId, rpcParams.Receive.SenderClientId);
        }

        public void RequestSellRelics()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestSellRelicsServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestSellRelicsServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerSellRelics(rpcParams.Receive.SenderClientId);
        }

        public void RequestPickupPart(ushort dropId)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestPickupPartServerRpc(dropId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestPickupPartServerRpc(ushort dropId, ServerRpcParams rpcParams = default)
        {
            ServerPickupPart(dropId, rpcParams.Receive.SenderClientId);
        }

        public void RequestPickupBody(ulong bodyClientId)
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestPickupBodyServerRpc(bodyClientId);
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestPickupBodyServerRpc(ulong bodyClientId, ServerRpcParams rpcParams = default)
        {
            ServerPickupBody(bodyClientId, rpcParams.Receive.SenderClientId);
        }

        public void RequestDropBody()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestDropBodyServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestDropBodyServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerDropBody(rpcParams.Receive.SenderClientId);
        }

        public void RequestReviveCarried()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestReviveCarriedServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestReviveCarriedServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerReviveCarriedBody(rpcParams.Receive.SenderClientId);
        }

        public void RequestClaimRoyalBlade()
        {
            if (!IsSpawned || NetworkManager == null || !NetworkManager.IsListening)
            {
                return;
            }

            RequestClaimRoyalBladeServerRpc();
        }

        [ServerRpc(RequireOwnership = false)]
        private void RequestClaimRoyalBladeServerRpc(ServerRpcParams rpcParams = default)
        {
            ServerClaimRoyalBlade(rpcParams.Receive.SenderClientId);
        }
    }
}
