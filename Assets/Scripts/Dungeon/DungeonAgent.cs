using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Per-player dungeon helper (Plan 6). Lives on the NetworkPlayer prefab. The server moves a
    /// player by calling ServerTeleportTo: when the server is also the owner (host player) the
    /// teleport is applied immediately; for a remote owner the client receives TeleportOwnerClientRpc
    /// and only the owner applies it. Movement/character authority stays owner-driven (Plan 1).
    ///
    /// Floor-race guard: a remote client can receive the teleport RPC before its local DungeonRunView
    /// has built the destination floor colliders (day-to-night run start on a real client). If the
    /// CharacterController were re-enabled immediately the player would fall through the missing
    /// floor forever. Instead the controller is held disabled until support exists below (with a
    /// timeout), and a fall-recovery safety net re-teleports an in-dungeon owner that still ends up
    /// far below the floors back to the current floor's start spawn.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class DungeonAgent : NetworkBehaviour
    {
        public const float FallRecoveryY = -10f;
        public const float HoldMaxSeconds = 3f;
        private const float GroundProbeDistance = 2.5f;
        private const float GroundProbeLift = 0.25f;

        private readonly RaycastHit[] _groundHits = new RaycastHit[8];
        private bool _holdingController;
        private float _holdTimer;
        private DungeonManager _manager;

        public int TeleportCount { get; private set; }

        public int FallRecoveryCount { get; private set; }

        /// <summary>True while the CharacterController stays disabled waiting for floor colliders.</summary>
        public bool IsHoldingController => _holdingController;

        public Vector3 LastTeleportPosition { get; private set; }

        public float LastTeleportYaw { get; private set; }

        public bool ServerTeleportTo(Vector3 position, float yawDegrees)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            if (IsOwner)
            {
                ApplyTeleport(position, yawDegrees);
                return true;
            }

            TeleportOwnerClientRpc(position, yawDegrees);
            return true;
        }

        [ClientRpc]
        private void TeleportOwnerClientRpc(Vector3 position, float yawDegrees)
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            ApplyTeleport(position, yawDegrees);
        }

        public void ApplyTeleport(Vector3 position, float yawDegrees)
        {
            CharacterController controller = GetComponent<CharacterController>();
            bool restore = controller != null && controller.enabled;
            if (restore)
            {
                controller.enabled = false;
            }

            transform.position = position;
            transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            FirstPersonController fpc = GetComponent<FirstPersonController>();
            if (fpc != null)
            {
                fpc.SyncLookYaw(yawDegrees);
                fpc.ResetVerticalMotion();
            }

            Physics.SyncTransforms();
            _holdingController = false;
            _holdTimer = 0f;
            if (restore)
            {
                if (HasSupportBelow(position))
                {
                    controller.enabled = true;
                }
                else
                {
                    // Destination floor colliders are not there yet (run view still building on
                    // this peer). Keep the controller disabled; Update releases it once ground exists.
                    _holdingController = true;
                }
            }

            TeleportCount++;
            LastTeleportPosition = position;
            LastTeleportYaw = yawDegrees;
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner)
            {
                return;
            }

            if (_holdingController)
            {
                _holdTimer += Time.deltaTime;
                if (_holdTimer >= HoldMaxSeconds || HasSupportBelow(transform.position))
                {
                    ReleaseControllerHold();
                }
            }

            if (!_holdingController && transform.position.y < FallRecoveryY)
            {
                TryRecoverFromFall();
            }
        }

        private void ReleaseControllerHold()
        {
            _holdingController = false;
            _holdTimer = 0f;
            CharacterController controller = GetComponent<CharacterController>();
            if (controller != null)
            {
                controller.enabled = true;
            }
        }

        private bool HasSupportBelow(Vector3 position)
        {
            Vector3 origin = position + Vector3.up * GroundProbeLift;
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, GroundProbeDistance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hitCount; i++)
            {
                Collider candidate = _groundHits[i].collider;
                if (candidate == null)
                {
                    continue;
                }

                Transform candidateTransform = candidate.transform;
                if (candidateTransform == transform || candidateTransform.IsChildOf(transform))
                {
                    continue;
                }

                return true;
            }

            return false;
        }

        private void TryRecoverFromFall()
        {
            if (_manager == null)
            {
                _manager = Object.FindFirstObjectByType<DungeonManager>();
            }

            if (_manager == null || !_manager.IsSpawned || !_manager.IsActive)
            {
                return;
            }

            if (_manager.LocalPlayerStatus != DungeonPlayerStatus.InDungeon)
            {
                return;
            }

            int floor = _manager.LocalFloor;
            if (floor < 1 || floor > DungeonRules.FloorCount)
            {
                return;
            }

            DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(_manager.RunSeed, floor);
            FallRecoveryCount++;
            ApplyTeleport(DungeonRules.StartSpawnPosition(layout), DungeonRules.SpawnYaw);
        }
    }
}
