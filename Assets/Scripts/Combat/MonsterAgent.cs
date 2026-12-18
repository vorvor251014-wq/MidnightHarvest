using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative monster for Midnight Harvest (Plan 7). Lives on the monster prefabs
    /// (Resources/Network/Monsters). The server ticks the simple AI (Patrol -> Chase -> Attack
    /// with windup -> Return, leash-bound to its spawn room) and applies skill damage to players;
    /// clients only read the replicated HP/level/floor/state and follow NetworkTransform.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class MonsterAgent : NetworkBehaviour
    {
        [SerializeField] private MonsterKind kind = MonsterKind.None;

        private readonly NetworkVariable<float> _hp = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<float> _maxHp = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _level = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _floor = new NetworkVariable<int>(
            1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<int> _monsterId = new NetworkVariable<int>(
            -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);
        private readonly NetworkVariable<MonsterAiState> _state = new NetworkVariable<MonsterAiState>(
            MonsterAiState.Patrol, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private MonsterDirector _director;
        private Vector3 _spawnPosition;
        private Vector3 _patrolPoint;
        private bool _patrolToPatrolPoint = true;
        private ulong _targetClientId = DungeonPlayerEntry.NoCarrier;
        private bool _engaged;
        private float _attackTimer;
        private float _windupTimer;
        private bool _windupActive;
        private MonsterSkillKind _pendingSkill = MonsterSkillKind.None;
        private bool _dead;
        private float _slowTimer;
        private float _slowMultiplier = 1f;

        public MonsterKind Kind => kind;

        public int MonsterId => _monsterId.Value;

        public int Level => _level.Value;

        public int Floor => _floor.Value;

        public float Hp => _hp.Value;

        public float MaxHp => _maxHp.Value;

        public MonsterAiState State => _state.Value;

        public bool IsAlive => !_dead && _hp.Value > 0f;

        public Vector3 SpawnPosition => _spawnPosition;

        public Vector3 PatrolPoint => _patrolPoint;

        public ulong TargetClientId => _targetClientId;

        public bool IsWindingUp => _windupActive;

        public bool IsSlowed => _slowTimer > 0f && _slowMultiplier < 1f;

        public float SlowMultiplier => _slowTimer > 0f ? _slowMultiplier : 1f;

        public event Action<MonsterAgent, ulong, float, float> Damaged;

        public event Action<MonsterAgent, ulong> Died;

        public event Action<MonsterAgent, MonsterSkillKind, ulong> AttackStarted;

        public event Action<MonsterAgent, MonsterSkillKind, ulong, float> AttackHit;

        public void ConfigureServer(int monsterId, int level, int floor, Vector3 spawnPosition, Vector3 patrolPoint, MonsterDirector director)
        {
            if (!IsServer)
            {
                return;
            }

            MonsterDefinition def = MonsterDatabase.Find(kind);
            if (def != null)
            {
                Vector3 forward = patrolPoint - spawnPosition;
                forward.y = 0f;
                float yaw = forward.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(forward.normalized).eulerAngles.y : 0f;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            else
            {
                transform.rotation = Quaternion.identity;
            }

            _monsterId.Value = monsterId;
            _level.Value = level;
            _floor.Value = floor;
            _maxHp.Value = MonsterRules.MaxHp(def, level);
            _hp.Value = _maxHp.Value;
            _state.Value = MonsterAiState.Patrol;
            _spawnPosition = spawnPosition;
            _patrolPoint = patrolPoint;
            _director = director;
            _dead = false;
            _slowTimer = 0f;
            _slowMultiplier = 1f;
            _attackTimer = 0f;
            _windupActive = false;
            _windupTimer = 0f;
            _pendingSkill = MonsterSkillKind.None;
            _targetClientId = DungeonPlayerEntry.NoCarrier;
            _engaged = false;
            _patrolToPatrolPoint = true;
            transform.position = spawnPosition;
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
            if (!IsSpawned || !IsServer || _dead || dt <= 0f)
            {
                return;
            }

            TickSlow(dt);

            MonsterDefinition def = MonsterDatabase.Find(kind);
            if (def == null)
            {
                return;
            }

            DungeonManager dungeon = _director != null ? _director.BoundDungeon : null;
            if (dungeon == null || !dungeon.IsActive)
            {
                return;
            }

            _attackTimer = Mathf.Max(0f, _attackTimer - dt);
            if (_windupActive)
            {
                _state.Value = MonsterAiState.Attack;
                _windupTimer -= dt;
                if (_windupTimer <= 0f)
                {
                    _windupActive = false;
                    _attackTimer = def.AttackIntervalSeconds;
                    MonsterSkillKind skill = _pendingSkill;
                    _pendingSkill = MonsterSkillKind.None;
                    _state.Value = MonsterAiState.Attack;
                    ResolveAttack(def, dungeon, skill);
                }

                return;
            }

            ulong target = PickTarget(def, dungeon);
            _targetClientId = target;
            if (target != DungeonPlayerEntry.NoCarrier && TryGetTargetPosition(target, dungeon, out Vector3 targetPos))
            {
                _engaged = true;
                float dist = MonsterRules.HorizontalDistance(transform.position, targetPos);
                FaceTowards(targetPos);
                if (dist <= MonsterRules.AttackTriggerRange(def))
                {
                    _state.Value = MonsterAiState.Attack;
                    if (_attackTimer <= 0f)
                    {
                        MonsterSkillKind skill = MonsterRules.ChooseSkill(def, dist);
                        if (skill != MonsterSkillKind.None)
                        {
                            _windupActive = true;
                            _windupTimer = def.WindupSeconds;
                            _pendingSkill = skill;
                            AttackStarted?.Invoke(this, skill, target);
                        }
                    }

                    return;
                }

                _state.Value = MonsterAiState.Chase;
                MoveTowards(targetPos, def.MoveSpeed * SlowMultiplier, dt, def.LeashRange);
                return;
            }

            if (_engaged)
            {
                _state.Value = MonsterAiState.Return;
                MoveTowards(_spawnPosition, def.MoveSpeed * SlowMultiplier, dt, def.LeashRange);
                if (MonsterRules.HorizontalDistance(transform.position, _spawnPosition) <= 0.15f)
                {
                    Vector3 snapped = _spawnPosition;
                    snapped.y = transform.position.y;
                    transform.position = snapped;
                    _engaged = false;
                    _patrolToPatrolPoint = true;
                }

                return;
            }

            _state.Value = MonsterAiState.Patrol;
            Vector3 dest = _patrolToPatrolPoint ? _patrolPoint : _spawnPosition;
            if (MonsterRules.HorizontalDistance(transform.position, dest) <= 0.15f)
            {
                _patrolToPatrolPoint = !_patrolToPatrolPoint;
                dest = _patrolToPatrolPoint ? _patrolPoint : _spawnPosition;
            }

            MoveTowards(dest, def.MoveSpeed * MonsterRules.PatrolSpeedFactor * SlowMultiplier, dt, def.LeashRange);
        }

        private ulong PickTarget(MonsterDefinition def, DungeonManager dungeon)
        {
            if (MonsterRules.HorizontalDistance(transform.position, _spawnPosition) > def.LeashRange + 0.01f)
            {
                return DungeonPlayerEntry.NoCarrier;
            }

            ulong best = DungeonPlayerEntry.NoCarrier;
            float bestDist = float.MaxValue;
            for (int i = 0; i < dungeon.PlayerCount; i++)
            {
                DungeonPlayerEntry entry = dungeon.GetPlayer(i);
                if (entry.Status != DungeonPlayerStatus.InDungeon || entry.Floor != _floor.Value)
                {
                    continue;
                }

                if (!TryGetTargetPosition(entry.ClientId, dungeon, out Vector3 pos))
                {
                    continue;
                }

                float dist = MonsterRules.HorizontalDistance(transform.position, pos);
                if (dist > def.AggroRange)
                {
                    continue;
                }

                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = entry.ClientId;
                }
            }

            return best;
        }

        private bool TryGetTargetPosition(ulong clientId, DungeonManager dungeon, out Vector3 position)
        {
            position = Vector3.zero;
            if (dungeon == null || dungeon.NetworkManager == null)
            {
                return false;
            }

            if (!dungeon.NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return false;
            }

            position = client.PlayerObject.transform.position;
            return true;
        }

        private void MoveTowards(Vector3 dest, float speed, float dt, float leash)
        {
            Vector3 pos = transform.position;
            Vector3 delta = dest - pos;
            delta.y = 0f;
            float len = delta.magnitude;
            if (len < 0.0001f || speed <= 0f)
            {
                return;
            }

            float step = Mathf.Min(speed * dt, len);
            Vector3 next = pos + delta / len * step;
            Vector3 fromSpawn = next - _spawnPosition;
            fromSpawn.y = 0f;
            if (fromSpawn.magnitude > leash)
            {
                next = _spawnPosition + fromSpawn.normalized * leash;
            }

            next.y = pos.y;
            transform.position = next;
            FaceTowards(dest);
        }

        private void FaceTowards(Vector3 target)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        private void ResolveAttack(MonsterDefinition def, DungeonManager dungeon, MonsterSkillKind skill)
        {
            ulong target = _targetClientId;
            if (target == DungeonPlayerEntry.NoCarrier)
            {
                return;
            }

            if (!dungeon.TryGetPlayer(target, out DungeonPlayerEntry entry) || entry.Status != DungeonPlayerStatus.InDungeon || entry.Floor != _floor.Value)
            {
                return;
            }

            if (!TryGetTargetPlayerObject(target, dungeon, out GameObject playerObject))
            {
                return;
            }

            PlayerCombat combat = playerObject.GetComponent<PlayerCombat>();
            if (combat == null || !combat.IsSpawned)
            {
                return;
            }

            if (!MonsterRules.SkillHits(skill, transform.position, transform.forward, playerObject.transform.position, def))
            {
                return;
            }

            float damage = MonsterRules.SkillDamage(def, _level.Value, skill);
            AttackHit?.Invoke(this, skill, target, damage);
            if (skill == MonsterSkillKind.ManaBite)
            {
                PlayerInventory inventory = playerObject.GetComponent<PlayerInventory>();
                if (inventory != null && inventory.IsSpawned)
                {
                    inventory.ServerDrainMana(CombatRules.ManaSlimeManaDrain);
                }
            }

            combat.ServerApplyDamage(damage);
        }

        private bool TryGetTargetPlayerObject(ulong clientId, DungeonManager dungeon, out GameObject playerObject)
        {
            playerObject = null;
            if (dungeon == null || dungeon.NetworkManager == null)
            {
                return false;
            }

            if (!dungeon.NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return false;
            }

            playerObject = client.PlayerObject.gameObject;
            return true;
        }

        /// <summary>
        /// Plan 8: slows the monster (soak / root). Server-only. Keeps the strongest active slow
        /// and the longest remaining time. Returns false when rejected or multiplier >= 1.
        /// </summary>
        public bool ServerApplySlow(float multiplier, float seconds)
        {
            if (!IsSpawned || !IsServer || _dead || seconds <= 0f)
            {
                return false;
            }

            float m = Mathf.Clamp(multiplier, 0.05f, 1f);
            if (m >= 1f)
            {
                return false;
            }

            if (_slowTimer <= 0f)
            {
                _slowMultiplier = m;
                _slowTimer = seconds;
            }
            else
            {
                _slowMultiplier = Mathf.Min(_slowMultiplier, m);
                _slowTimer = Mathf.Max(_slowTimer, seconds);
            }

            return true;
        }

        private void TickSlow(float dt)
        {
            if (_slowTimer <= 0f)
            {
                return;
            }

            _slowTimer = Mathf.Max(0f, _slowTimer - dt);
            if (_slowTimer <= 0f)
            {
                _slowMultiplier = 1f;
            }
        }

        public bool ServerApplyDamage(float amount, ulong attackerClientId)
        {
            if (!IsSpawned || !IsServer || _dead || amount <= 0f)
            {
                return false;
            }

            float before = _hp.Value;
            _hp.Value = Mathf.Max(0f, before - amount);
            Damaged?.Invoke(this, attackerClientId, before - _hp.Value, _hp.Value);
            if (_hp.Value <= 0f)
            {
                ServerDie(attackerClientId);
                return true;
            }

            return false;
        }

        private void ServerDie(ulong killerClientId)
        {
            _dead = true;
            _windupActive = false;
            _state.Value = MonsterAiState.Dead;
            _hp.Value = 0f;
            int floor = _floor.Value;
            Vector3 deathPos = transform.position;
            MonsterDirector director = _director;
            Died?.Invoke(this, killerClientId);
            if (director != null)
            {
                director.HandleMonsterDied(this, killerClientId, floor, deathPos);
            }

            if (IsSpawned && NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
        }
    }
}
