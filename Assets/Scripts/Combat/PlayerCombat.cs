using System;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Server-authoritative player health and downed/carry handling for Midnight Harvest
    /// (Plan 7). Lives on the NetworkPlayer prefab. The server owns HP; clients send only input
    /// intents (LMB attacks; dropping a carried body is the shared E interact handled by
    /// DungeonInteractor when no other interactable is targeted). The owner-only view disables
    /// FirstPersonController while downed and drags the body behind its carrier.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class PlayerCombat : NetworkBehaviour
    {
        [SerializeField] private Camera playerCamera;

        private readonly NetworkVariable<float> _hp = new NetworkVariable<float>(
            CombatRules.StartingHp, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

        private FirstPersonController _fpc;
        private DungeonManager _dungeon;
        private MonsterDirector _monsters;
        private CombatHud _hud;
        private InputAction _attackAction;
        private PlayerInventory _inventory;
        private bool _actionsEnabled;
        private bool _wasDowned;
        private float _lastAttackTime = -999f;

        public float Hp => _hp.Value;

        public float MaxHp => CombatRules.MaxHp;

        public bool IsDownedLocal { get; private set; }

        public bool IsCarryingBodyLocal { get; private set; }

        public ulong CarriedBodyClientIdLocal { get; private set; } = DungeonPlayerEntry.NoCarrier;

        public float LastAttackTime => _lastAttackTime;

        public DungeonManager BoundDungeon => _dungeon;

        public MonsterDirector BoundMonsters => _monsters;

        public Transform CameraTransform => playerCamera != null ? playerCamera.transform : transform;

        public event Action<ulong, float, float> DamageTaken;

        public event Action<ulong> Died;

        public event Action<ulong> Revived;

        private void Awake()
        {
            _fpc = GetComponent<FirstPersonController>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>(true);
            }

            _attackAction = new InputAction("CombatAttack", InputActionType.Button, "<Mouse>/leftButton");
        }

        private void OnEnable()
        {
            if (IsSpawned && IsOwner)
            {
                EnableActions();
            }
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                _hp.Value = CombatRules.StartingHp;
            }

            if (IsOwner)
            {
                EnableActions();
            }
        }

        private void OnDisable()
        {
            if (_hud != null && _hud.BoundCombat == this)
            {
                _hud.Unbind();
            }

            _hud = null;
            DisableActions();
        }

        public override void OnDestroy()
        {
            DisableActions();
            if (_attackAction != null)
            {
                _attackAction.Dispose();
                _attackAction = null;
            }

            base.OnDestroy();
        }

        public float ServerApplyDamage(float amount)
        {
            if (!IsSpawned || !IsServer || amount <= 0f)
            {
                return 0f;
            }

            if (_hp.Value <= 0f)
            {
                return 0f;
            }

            float before = _hp.Value;
            _hp.Value = Mathf.Max(0f, before - amount);
            float dealt = before - _hp.Value;
            DamageTaken?.Invoke(OwnerClientId, dealt, _hp.Value);
            if (_hp.Value <= 0f)
            {
                _hp.Value = 0f;
                Died?.Invoke(OwnerClientId);
                DungeonManager dungeon = EnsureDungeon();
                if (dungeon != null)
                {
                    dungeon.ServerMarkDead(OwnerClientId);
                }
            }

            return dealt;
        }

        public bool ServerRevive(float hp = CombatRules.ReviveHp)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            _hp.Value = Mathf.Clamp(hp, 1f, CombatRules.MaxHp);
            Revived?.Invoke(OwnerClientId);
            return true;
        }

        public bool ServerResetHp()
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            _hp.Value = CombatRules.MaxHp;
            return true;
        }

        /// <summary>Server-only (Plan 9): restore saved HP; non-finite or non-positive values restore to full.</summary>
        public bool ServerRestoreHp(float hp)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            float safe = float.IsNaN(hp) || float.IsInfinity(hp) || hp <= 0f ? CombatRules.MaxHp : hp;
            _hp.Value = Mathf.Clamp(safe, 1f, CombatRules.MaxHp);
            return true;
        }

        public void RequestDropBody()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            EnsureDungeon();
            if (_dungeon != null && _dungeon.IsSpawned)
            {
                _dungeon.RequestDropBody();
            }
        }

        private PlayerInventory ResolveInventory()
        {
            if (_inventory == null)
            {
                _inventory = GetComponent<PlayerInventory>();
            }

            return _inventory;
        }

        /// <summary>
        /// True when a Left Click would use the selected item instead of falling back to melee
        /// (the selected gear item is Active and there is enough mana for it).
        /// </summary>
        public bool LeftClickUsesSelectedItem()
        {
            PlayerInventory inventory = ResolveInventory();
            return inventory != null && inventory.IsSpawned
                && ItemRules.CheckUseActive(inventory.SelectedItem, inventory.Mana) == ItemActionResult.Ok;
        }

        public bool TryAttack()
        {
            if (!IsSpawned || !IsOwner)
            {
                return false;
            }

            if (Time.time - _lastAttackTime < CombatRules.AttackCooldownSeconds)
            {
                return false;
            }

            EnsureDungeon();
            if (_dungeon == null || !_dungeon.IsSpawned || _dungeon.LocalPlayerStatus != DungeonPlayerStatus.InDungeon)
            {
                return false;
            }

            if (_dungeon.IsCarryingBody(NetworkManager.LocalClientId))
            {
                return false;
            }

            Vector3 aim = playerCamera != null ? playerCamera.transform.forward : transform.forward;
            _lastAttackTime = Time.time;
            RequestAttackServerRpc(aim);
            return true;
        }

        [ServerRpc]
        private void RequestAttackServerRpc(Vector3 aimDirection)
        {
            MonsterDirector director = EnsureMonsters();
            if (director != null)
            {
                director.ServerMeleeAttack(OwnerClientId, aimDirection);
            }
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (!_actionsEnabled)
            {
                EnableActions();
            }

            EnsureDungeon();
            EnsureHud();
            bool inRun = _dungeon != null && _dungeon.IsSpawned;
            DungeonPlayerStatus status = inRun ? _dungeon.LocalPlayerStatus : DungeonPlayerStatus.None;
            bool downed = status == DungeonPlayerStatus.Body;
            ulong bodyId = DungeonPlayerEntry.NoCarrier;
            bool carrying = inRun && _dungeon.TryGetCarriedBody(NetworkManager.LocalClientId, out bodyId);
            CarriedBodyClientIdLocal = carrying ? bodyId : DungeonPlayerEntry.NoCarrier;
            IsDownedLocal = downed;
            IsCarryingBodyLocal = carrying;

            if (downed)
            {
                if (_fpc != null && _fpc.enabled)
                {
                    _fpc.enabled = false;
                }

                if (inRun && _dungeon.TryGetPlayer(NetworkManager.LocalClientId, out DungeonPlayerEntry self)
                    && self.Status == DungeonPlayerStatus.Body && self.CarrierClientId != DungeonPlayerEntry.NoCarrier)
                {
                    FollowCarrier(self.CarrierClientId);
                }
            }
            else
            {
                if (_fpc != null && !_fpc.enabled)
                {
                    _fpc.enabled = true;
                    if (_wasDowned && Cursor.lockState != CursorLockMode.Locked)
                    {
                        _fpc.LockCursor();
                    }
                }
            }

            if (_fpc != null && _fpc.enabled)
            {
                _fpc.SpeedMultiplier = carrying ? CombatRules.CarrySpeedMultiplier : 1f;
                if (!downed && _fpc.IsCursorLocked)
                {
                    if (_attackAction != null && !carrying && _attackAction.WasPressedThisFrame())
                    {
                        // Owner request: Left Click uses the selected usable item; when the hand is
                        // empty or the selected item is not usable (passive / not enough mana) the
                        // click falls back to the normal melee attack.
                        PlayerInventory inventory = ResolveInventory();
                        if (inventory != null && inventory.IsSpawned
                            && ItemRules.CheckUseActive(inventory.SelectedItem, inventory.Mana) == ItemActionResult.Ok)
                        {
                            inventory.RequestUseSelected();
                        }
                        else
                        {
                            TryAttack();
                        }
                    }
                }
            }

            _wasDowned = downed;
        }

        private void FollowCarrier(ulong carrierClientId)
        {
            if (NetworkManager == null)
            {
                return;
            }

            if (!NetworkManager.ConnectedClients.TryGetValue(carrierClientId, out NetworkClient client) || client.PlayerObject == null)
            {
                return;
            }

            Transform carrier = client.PlayerObject.transform;
            Vector3 target = carrier.position - carrier.forward * CombatRules.BodyFollowDistance;
            target.y = carrier.position.y;
            transform.rotation = Quaternion.Euler(0f, carrier.eulerAngles.y, 0f);
            SetPositionKeepingController(target);
        }

        private void SetPositionKeepingController(Vector3 position)
        {
            CharacterController controller = GetComponent<CharacterController>();
            bool restore = controller != null && controller.enabled;
            if (restore)
            {
                controller.enabled = false;
            }

            transform.position = position;
            Physics.SyncTransforms();
            if (restore)
            {
                controller.enabled = true;
            }
        }

        private DungeonManager EnsureDungeon()
        {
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

                _dungeon = found;
            }

            return _dungeon;
        }

        private void EnsureHud()
        {
            if (_hud == null)
            {
                _hud = FindFirstObjectByType<CombatHud>();
            }

            if (_hud != null && _hud.BoundCombat != this)
            {
                _hud.Bind(this);
            }
        }

        private MonsterDirector EnsureMonsters()
        {
            if (_monsters == null || !_monsters.IsSpawned || _monsters.NetworkManager != NetworkManager)
            {
                MonsterDirector found = null;
                foreach (MonsterDirector candidate in FindObjectsByType<MonsterDirector>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == NetworkManager)
                    {
                        found = candidate;
                        break;
                    }
                }

                _monsters = found;
            }

            return _monsters;
        }

        private void EnableActions()
        {
            if (_actionsEnabled)
            {
                return;
            }

            if (_attackAction != null)
            {
                _attackAction.Enable();
            }

            _actionsEnabled = true;
        }

        private void DisableActions()
        {
            if (!_actionsEnabled)
            {
                return;
            }

            if (_attackAction != null)
            {
                _attackAction.Disable();
            }

            _actionsEnabled = false;
        }
    }
}
