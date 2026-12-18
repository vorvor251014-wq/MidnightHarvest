using System;
using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative monster spawner and melee resolver for Midnight Harvest (Plan 7).
    /// Lives on the DungeonManager prefab next to DungeonManager. Once the local DungeonRunView
    /// has built the active run's rooms, it spawns Combat-room monsters and the floor-5 boss from
    /// GetMonsterSpawnPoints, resolves player light attacks, rolls drops and unlocks the altar on
    /// the boss kill. Despawns everything when the run ends.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class MonsterDirector : NetworkBehaviour
    {
        private readonly List<MonsterAgent> _monsters = new List<MonsterAgent>();
        private readonly Dictionary<ulong, float> _lastAttackTime = new Dictionary<ulong, float>();
        private DungeonManager _dungeon;
        private bool _spawnedForRun;
        private bool _warnedMissingPrefabs;
        private int _spawnRunDay;
        private int _spawnRunSeed;

        public DungeonManager BoundDungeon => _dungeon;

        public int MonsterCount => _monsters.Count;

        public int AliveCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _monsters.Count; i++)
                {
                    if (_monsters[i] != null && _monsters[i].IsAlive)
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public event Action<ushort, MonsterKind, int, ulong, Vector3> MonsterDied;

        public event Action<ulong, bool> AttackPerformed;

        public MonsterAgent GetMonster(int index)
        {
            if (index < 0 || index >= _monsters.Count)
            {
                return null;
            }

            return _monsters[index];
        }

        public MonsterAgent FindMonster(int monsterId)
        {
            for (int i = 0; i < _monsters.Count; i++)
            {
                MonsterAgent m = _monsters[i];
                if (m != null && m.MonsterId == monsterId)
                {
                    return m;
                }
            }

            return null;
        }

        public override void OnNetworkSpawn()
        {
            if (!IsServer)
            {
                return;
            }

            _dungeon = GetComponent<DungeonManager>();
            if (_dungeon != null)
            {
                _dungeon.RunStarted += HandleRunStarted;
                _dungeon.RunEnded += HandleRunEnded;
            }
        }

        public override void OnNetworkDespawn()
        {
            if (_dungeon != null)
            {
                _dungeon.RunStarted -= HandleRunStarted;
                _dungeon.RunEnded -= HandleRunEnded;
            }

            DespawnAll();
            _dungeon = null;
        }

        private void HandleRunStarted(int day, int seed)
        {
            _spawnedForRun = false;
            _spawnRunDay = 0;
            _spawnRunSeed = 0;
        }

        private void HandleRunEnded()
        {
            DespawnAll();
            _spawnedForRun = false;
        }

        private void Update()
        {
            if (!IsSpawned || !IsServer)
            {
                return;
            }

            if (_dungeon == null)
            {
                _dungeon = GetComponent<DungeonManager>();
            }

            if (_dungeon == null || !_dungeon.IsActive)
            {
                if (_monsters.Count > 0)
                {
                    DespawnAll();
                }

                _spawnedForRun = false;
                return;
            }

            if (!_spawnedForRun || _spawnRunDay != _dungeon.RunDay || _spawnRunSeed != _dungeon.RunSeed)
            {
                TrySpawnForActiveRun();
            }
        }

        private DungeonRunView FindRunView()
        {
            foreach (DungeonRunView view in FindObjectsByType<DungeonRunView>(FindObjectsSortMode.None))
            {
                if (view != null && view.IsBuilt && view.BuiltDay == _dungeon.RunDay && view.BuiltSeed == _dungeon.RunSeed)
                {
                    return view;
                }
            }

            return null;
        }

        private bool IsPrefabRegistered(GameObject prefab, out NetworkObject networkObject)
        {
            networkObject = prefab != null ? prefab.GetComponent<NetworkObject>() : null;
            if (prefab == null || networkObject == null || NetworkManager == null || NetworkManager.NetworkConfig == null || NetworkManager.NetworkConfig.Prefabs == null)
            {
                return false;
            }

            foreach (NetworkPrefab entry in NetworkManager.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry != null && entry.Prefab == prefab)
                {
                    return true;
                }
            }

            return false;
        }

        private static readonly MonsterKind[] RequiredKinds =
        {
            MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden,
        };

        public bool TrySpawnForActiveRun()
        {
            if (!IsSpawned || !IsServer || _dungeon == null || !_dungeon.IsActive)
            {
                return false;
            }

            DungeonRunView view = FindRunView();
            if (view == null)
            {
                return false;
            }

            for (int i = 0; i < RequiredKinds.Length; i++)
            {
                GameObject prefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(RequiredKinds[i]));
                if (prefab == null || !IsPrefabRegistered(prefab, out _))
                {
                    if (!_warnedMissingPrefabs)
                    {
                        Debug.LogWarning("[MonsterDirector] Monster prefabs missing or not registered on NetworkManager; skipping spawn.");
                        _warnedMissingPrefabs = true;
                    }

                    MarkSpawnedForRun();
                    return false;
                }
            }

            _warnedMissingPrefabs = false;
            DespawnAll();
            int seed = _dungeon.RunSeed;
            DungeonRunLayout run = DungeonGenerator.GenerateRun(seed);
            int nextId = 0;
            int spawned = 0;
            for (int floor = 1; floor <= DungeonRules.FloorCount; floor++)
            {
                DungeonFloorLayout layout = run.GetFloor(floor);
                List<Vector3> points = view.GetMonsterSpawnPoints(floor);
                if (points.Count != layout.CellCount * DungeonRules.MonsterSpawnMarkerCount)
                {
                    Debug.LogWarning("[MonsterDirector] Unexpected spawn point count on floor " + floor + "; skipping floor.");
                    continue;
                }

                int level = DungeonRules.MonsterLevelForFloor(floor);
                for (int cellIndex = 0; cellIndex < layout.CellCount; cellIndex++)
                {
                    DungeonCell cell = layout.GetCell(cellIndex);
                    int count = MonsterRules.MonsterCountForRoom(cell.Kind);
                    if (count <= 0)
                    {
                        continue;
                    }

                    Vector3 roomCenter = DungeonRules.CellCenter(floor, cell.X, cell.Y);
                    for (int slot = 0; slot < count; slot++)
                    {
                        MonsterKind kind = cell.Kind == DungeonRoomKind.Finale
                            ? MonsterKind.RoyalWarden
                            : MonsterRules.MonsterKindForSpawn(floor, slot);
                        Vector3 spawnPos = points[cellIndex * DungeonRules.MonsterSpawnMarkerCount + slot];
                        Vector3 patrol = MonsterRules.PatrolTarget(kind, spawnPos, roomCenter);
                        MonsterAgent agent = SpawnMonster(kind, nextId, level, floor, spawnPos, patrol);
                        if (agent != null)
                        {
                            nextId++;
                            spawned++;
                        }
                    }
                }
            }

            MarkSpawnedForRun();
            return spawned > 0;
        }

        private void MarkSpawnedForRun()
        {
            _spawnedForRun = true;
            _spawnRunDay = _dungeon.RunDay;
            _spawnRunSeed = _dungeon.RunSeed;
        }

        private MonsterAgent SpawnMonster(MonsterKind kind, int monsterId, int level, int floor, Vector3 spawnPosition, Vector3 patrolPoint)
        {
            GameObject prefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind));
            if (prefab == null)
            {
                return null;
            }

            GameObject go = Instantiate(prefab, spawnPosition, Quaternion.identity);
            go.name = "Monster_" + monsterId + "_" + kind;
            NetworkObject no = go.GetComponent<NetworkObject>();
            if (no == null)
            {
                Destroy(go);
                return null;
            }

            no.Spawn(true);
            MonsterAgent agent = go.GetComponent<MonsterAgent>();
            if (agent == null)
            {
                no.Despawn(true);
                return null;
            }

            agent.ConfigureServer(monsterId, level, floor, spawnPosition, patrolPoint, this);
            _monsters.Add(agent);
            return agent;
        }

        public void DespawnAll()
        {
            if (_monsters.Count > 0)
            {
                MonsterAgent[] copy = _monsters.ToArray();
                _monsters.Clear();
                for (int i = 0; i < copy.Length; i++)
                {
                    MonsterAgent agent = copy[i];
                    if (agent == null)
                    {
                        continue;
                    }

                    NetworkObject no = agent.NetworkObject;
                    if (no != null && no.IsSpawned)
                    {
                        no.Despawn(true);
                    }
                    else if (agent.gameObject != null)
                    {
                        Destroy(agent.gameObject);
                    }
                }
            }

            _lastAttackTime.Clear();
        }

        public AttackResult ServerMeleeAttack(ulong attackerClientId, Vector3 aimDirection)
        {
            if (!IsSpawned || !IsServer)
            {
                return AttackResult.NotServer;
            }

            if (float.IsNaN(aimDirection.x) || float.IsNaN(aimDirection.y) || float.IsNaN(aimDirection.z)
                || float.IsInfinity(aimDirection.x) || float.IsInfinity(aimDirection.y) || float.IsInfinity(aimDirection.z))
            {
                return AttackResult.NotAllowed;
            }

            if (_dungeon == null)
            {
                _dungeon = GetComponent<DungeonManager>();
            }

            if (_dungeon == null || !_dungeon.IsActive)
            {
                return AttackResult.NotActive;
            }

            if (!_dungeon.TryGetPlayer(attackerClientId, out DungeonPlayerEntry entry) || entry.Status != DungeonPlayerStatus.InDungeon)
            {
                return AttackResult.NotAllowed;
            }

            if (_dungeon.IsCarryingBody(attackerClientId))
            {
                return AttackResult.CarryingBody;
            }

            if (NetworkManager == null || !NetworkManager.ConnectedClients.TryGetValue(attackerClientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return AttackResult.NotAllowed;
            }

            float now = Time.time;
            if (_lastAttackTime.TryGetValue(attackerClientId, out float last) && now - last < CombatRules.AttackCooldownSeconds - 0.0001f)
            {
                return AttackResult.OnCooldown;
            }

            _lastAttackTime[attackerClientId] = now;
            Transform attacker = client.PlayerObject.transform;
            Vector3 origin = attacker.position;
            Vector3 aim = new Vector3(aimDirection.x, 0f, aimDirection.z);
            if (aim.sqrMagnitude < 0.0001f)
            {
                aim = new Vector3(attacker.forward.x, 0f, attacker.forward.z);
            }

            if (aim.sqrMagnitude < 0.0001f)
            {
                aim = Vector3.forward;
            }

            aim.Normalize();
            float cosHalf = Mathf.Cos(CombatRules.MeleeConeDegrees * 0.5f * Mathf.Deg2Rad);
            MonsterAgent best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _monsters.Count; i++)
            {
                MonsterAgent m = _monsters[i];
                if (m == null || !m.IsAlive || m.Floor != entry.Floor)
                {
                    continue;
                }

                Vector3 to = m.transform.position - origin;
                to.y = 0f;
                float dist = to.magnitude;
                if (dist > CombatRules.MeleeRange + MonsterRules.HitRadius(m.Kind))
                {
                    continue;
                }

                if (dist > 0.001f && Vector3.Dot(aim, to / dist) < cosHalf)
                {
                    continue;
                }

                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = m;
                }
            }

            if (best == null)
            {
                AttackPerformed?.Invoke(attackerClientId, false);
                return AttackResult.Miss;
            }

            best.ServerApplyDamage(CombatRules.MeleeDamage, attackerClientId);
            AttackPerformed?.Invoke(attackerClientId, true);
            return AttackResult.Ok;
        }

        public void HandleMonsterDied(MonsterAgent agent, ulong killerClientId, int floor, Vector3 deathPosition)
        {
            _monsters.Remove(agent);
            if (_dungeon == null)
            {
                _dungeon = GetComponent<DungeonManager>();
            }

            if (_dungeon == null || agent == null)
            {
                return;
            }

            MonsterKind kind = agent.Kind;
            ushort monsterId = (ushort)agent.MonsterId;
            MonsterDefinition def = MonsterDatabase.Find(kind);
            int count = MonsterRules.RollDropCount(def, _dungeon.RunSeed, agent.MonsterId);
            if (count > 0 && def != null && def.DropPart != MonsterPartKind.None)
            {
                _dungeon.ServerAddPartDrop(def.DropPart, count, floor, deathPosition + Vector3.up * MonsterRules.DropHeightOffset);
            }

            if (kind == MonsterKind.RoyalWarden)
            {
                _dungeon.ServerMarkBossDefeated();
            }

            MonsterDied?.Invoke(monsterId, kind, floor, killerClientId, deathPosition);
        }
    }
}
