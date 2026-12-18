using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Pickup collider for a downed player's body (Midnight Harvest — Plan 7). Lives on the
    /// BodyPickup child of the NetworkPlayer prefab. The BoxCollider is enabled only while the
    /// owner is a Body lying in the dungeon and nobody is carrying it, so DungeonInteractor can
    /// raycast it to offer "Carry Player N's body".
    /// </summary>
    public sealed class DungeonBodyView : MonoBehaviour
    {
        [SerializeField] private NetworkObject ownerNetworkObject;

        private BoxCollider _collider;
        private DungeonManager _manager;
        private ulong _overrideClientId = ulong.MaxValue;

        public ulong ClientId
        {
            get
            {
                if (_overrideClientId != ulong.MaxValue)
                {
                    return _overrideClientId;
                }

                if (ownerNetworkObject == null)
                {
                    ownerNetworkObject = GetComponentInParent<NetworkObject>();
                }

                return ownerNetworkObject != null ? ownerNetworkObject.OwnerClientId : 0UL;
            }
        }

        public bool IsPickupActive => _collider != null && _collider.enabled;

        private void Awake()
        {
            _collider = GetComponent<BoxCollider>();
            if (_collider != null)
            {
                _collider.enabled = false;
            }
        }

        public void ConfigureOwner(ulong clientId)
        {
            _overrideClientId = clientId;
        }

        private void Update()
        {
            DungeonManager manager = ResolveManager();
            bool active = false;
            if (manager != null && manager.IsActive && manager.TryGetPlayer(ClientId, out DungeonPlayerEntry entry))
            {
                active = entry.Status == DungeonPlayerStatus.Body && entry.CarrierClientId == DungeonPlayerEntry.NoCarrier;
            }

            SetPickupActive(active);
        }

        private DungeonManager ResolveManager()
        {
            if (_manager != null && _manager.IsSpawned)
            {
                return _manager;
            }

            foreach (DungeonManager candidate in FindObjectsByType<DungeonManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsSpawned)
                {
                    _manager = candidate;
                    break;
                }
            }

            return _manager;
        }

        private void SetPickupActive(bool active)
        {
            if (_collider == null || _collider.enabled == active)
            {
                return;
            }

            _collider.enabled = active;
            if (active)
            {
                IgnoreEnabledCharacterControllers();
            }
        }

        private void IgnoreEnabledCharacterControllers()
        {
            foreach (CharacterController controller in FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
            {
                if (controller != null && controller.enabled)
                {
                    Physics.IgnoreCollision(controller, _collider, true);
                }
            }
        }
    }
}
