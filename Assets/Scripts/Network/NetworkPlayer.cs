using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Networked player character. The owner moves its own CharacterController locally and
    /// publishes its horizontal speed; NetworkTransform (Owner authority) syncs position and
    /// rotation. Remote copies disable input, physics and the camera, and only animate the body.
    /// </summary>
    [RequireComponent(typeof(NetworkObject))]
    public sealed class NetworkPlayer : NetworkBehaviour
    {
        [SerializeField] private FirstPersonController controller;
        [SerializeField] private CharacterController characterController;
        [SerializeField] private GameObject firstPersonRig;
        [SerializeField] private GameObject bodyVisual;
        [SerializeField] private PlayerBodyAnimator bodyAnimator;

        private readonly NetworkVariable<float> _moveSpeed = new NetworkVariable<float>(
            0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public float MoveSpeed => _moveSpeed.Value;

        public override void OnNetworkSpawn()
        {
            if (IsOwner)
            {
                ApplyLocalSetup();
            }
            else
            {
                ApplyRemoteSetup();
            }
        }

        public void ApplyLocalSetup()
        {
            // The spawn position/rotation is assigned by the server's approval response and already
            // applied to the transform before this runs; the owner only enables its own view here.
            firstPersonRig.SetActive(true);
            bodyVisual.SetActive(false);
            // The spawn transform is assigned before OnNetworkSpawn; sync it to physics now so the
            // first CharacterController.Move cannot start from a stale physics position.
            Physics.SyncTransforms();
            // Enable last: FirstPersonController.Awake reads the spawn rotation and Start locks the cursor.
            controller.enabled = true;
        }

        public void ApplyRemoteSetup()
        {
            controller.enabled = false;
            characterController.enabled = false;
            firstPersonRig.SetActive(false);
            bodyVisual.SetActive(true);
        }

        private void Update()
        {
            if (!IsSpawned)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            if (IsOwner)
            {
                if (!controller.enabled)
                {
                    return;
                }

                float speed = controller.HorizontalSpeed;
                if (Mathf.Abs(_moveSpeed.Value - speed) > 0.05f)
                {
                    _moveSpeed.Value = speed;
                }
            }
            else
            {
                bodyAnimator.Tick(_moveSpeed.Value, dt);
            }
        }
    }
}
