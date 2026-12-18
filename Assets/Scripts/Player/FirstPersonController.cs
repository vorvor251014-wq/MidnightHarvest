using UnityEngine;
using UnityEngine.InputSystem;

namespace ChromaDemo
{
    /// <summary>
    /// Minimal first-person controller for ChromaDemo (Phase 1).
    /// CharacterController for movement, Input System actions defined in code.
    /// WASD move, mouse look, Left Shift sprint, Space jump, Esc unlocks the cursor
    /// (left click re-locks it).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Camera child that pitches up/down. Assigned by the Phase 1 scene builder.")]
        [SerializeField] private Camera playerCamera;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 4f;
        [SerializeField] private float sprintSpeed = 6.5f;
        [SerializeField] private float jumpHeight = 1.2f;
        [SerializeField] private float gravity = -20f;
        [Tooltip("How quickly horizontal speed reaches the target (m/s^2).")]
        [SerializeField] private float acceleration = 60f;
        [Range(0f, 1f)]
        [Tooltip("Multiplier applied to acceleration while airborne.")]
        [SerializeField] private float airControl = 0.35f;
        [SerializeField] private float coyoteTime = 0.1f;
        [SerializeField] private float jumpBufferTime = 0.12f;

        [Header("Look")]
        [Tooltip("Degrees of rotation per pixel of mouse movement.")]
        [SerializeField] private float mouseSensitivity = 0.12f;
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        private CharacterController _controller;

        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _sprintAction;
        private InputAction _jumpAction;
        private InputAction _unlockAction;
        private InputAction _relockAction;

        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private float _yaw;
        private float _pitch;
        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private bool _cursorDesiredLocked;
        private bool _inputBlocked;
        private PlayerInventory _inventory;
        private bool _reportedSprinting;
        private float _speedMultiplier = 1f;

        /// <summary>True while gameplay owns the cursor (mouse look active).</summary>
        public bool IsCursorLocked => _cursorDesiredLocked;

        /// <summary>Optional movement speed factor (Plan 7: carrying a body slows the carrier).</summary>
        public float SpeedMultiplier
        {
            get => _speedMultiplier;
            set => _speedMultiplier = Mathf.Clamp(value, 0.1f, 2f);
        }

        /// <summary>True while a lobby/UI overlay suppresses movement, jump, look and cursor relock.</summary>
        public bool IsInputBlocked => _inputBlocked;

        /// <summary>
        /// Blocks/unblocks gameplay input from UI overlays (lobby, game over, settings). While blocked
        /// the controller ignores cursor unlock/relock actions, movement, jump and sprint.
        /// </summary>
        public void SetInputBlocked(bool blocked)
        {
            if (_inputBlocked == blocked)
            {
                return;
            }

            _inputBlocked = blocked;
            if (blocked)
            {
                _horizontalVelocity = Vector3.zero;
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                if (_reportedSprinting && _inventory != null && _inventory.IsSpawned)
                {
                    _inventory.NotifySprinting(false);
                }

                _reportedSprinting = false;
            }
        }

        /// <summary>Current horizontal speed in m/s (useful for HUD / tests).</summary>
        public float HorizontalSpeed => new Vector2(_horizontalVelocity.x, _horizontalVelocity.z).magnitude;

        /// <summary>True when the CharacterController is touching the floor.</summary>
        public bool IsGrounded => _controller != null && _controller.isGrounded;

        /// <summary>
        /// Keeps the cached look yaw in step after an external teleport (e.g. dungeon transitions)
        /// so the next mouse movement does not snap the view back to the pre-teleport heading.
        /// </summary>
        public void SyncLookYaw(float yawDegrees)
        {
            _yaw = yawDegrees;
        }

        /// <summary>
        /// Clears accumulated fall/jump motion after an external teleport so the player does not
        /// carry a large downward velocity into the new position (dungeon teleport race guard).
        /// </summary>
        public void ResetVerticalMotion()
        {
            _verticalVelocity = 0f;
            _horizontalVelocity = Vector3.zero;
            _coyoteTimer = 0f;
            _jumpBufferTimer = 0f;
        }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _inventory = GetComponent<PlayerInventory>();
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
            }

            BuildActions();

            _yaw = transform.eulerAngles.y;
            if (playerCamera != null)
            {
                float eulerX = playerCamera.transform.localEulerAngles.x;
                _pitch = eulerX > 180f ? eulerX - 360f : eulerX;
            }
        }

        private void BuildActions()
        {
            _moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Vector2");
            _moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");

            _lookAction = new InputAction("Look", InputActionType.Value, "<Mouse>/delta", expectedControlType: "Vector2");
            _sprintAction = new InputAction("Sprint", InputActionType.Button, "<Keyboard>/leftShift");
            _jumpAction = new InputAction("Jump", InputActionType.Button, "<Keyboard>/space");
            _unlockAction = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
            _relockAction = new InputAction("RelockCursor", InputActionType.Button, "<Mouse>/leftButton");
        }

        private void OnEnable()
        {
            _moveAction.Enable();
            _lookAction.Enable();
            _sprintAction.Enable();
            _jumpAction.Enable();
            _unlockAction.Enable();
            _relockAction.Enable();
        }

        private void OnDisable()
        {
            _moveAction.Disable();
            _lookAction.Disable();
            _sprintAction.Disable();
            _jumpAction.Disable();
            _unlockAction.Disable();
            _relockAction.Disable();

            if (_reportedSprinting && _inventory != null && _inventory.IsSpawned)
            {
                _inventory.NotifySprinting(false);
            }

            _reportedSprinting = false;
            UnlockCursor();
        }

        private void Start()
        {
            LockCursor();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && _cursorDesiredLocked && !_inputBlocked)
            {
                ApplyCursorState(true);
            }
        }

        /// <summary>Locks the cursor for gameplay (mouse look + movement).</summary>
        public void LockCursor()
        {
            _cursorDesiredLocked = true;
            ApplyCursorState(true);
        }

        /// <summary>Unlocks the cursor (UI overlay / menus); movement and look stop.</summary>
        public void UnlockCursor()
        {
            _cursorDesiredLocked = false;
            ApplyCursorState(false);
        }

        private static void ApplyCursorState(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            HandleCursorInput();
            if (_inputBlocked)
            {
                return;
            }

            if (_cursorDesiredLocked)
            {
                UpdateLook();
            }

            UpdateMovement(dt);
        }

        private void HandleCursorInput()
        {
            if (_inputBlocked)
            {
                return;
            }

            if (_cursorDesiredLocked)
            {
                if (_unlockAction.WasPressedThisFrame())
                {
                    UnlockCursor();
                }
            }
            else if (_relockAction.WasPressedThisFrame())
            {
                LockCursor();
            }
        }

        private void UpdateLook()
        {
            Vector2 look = _lookAction.ReadValue<Vector2>();
            if (look.sqrMagnitude <= 0f)
            {
                return;
            }

            _yaw += look.x * mouseSensitivity;
            _pitch = Mathf.Clamp(_pitch - look.y * mouseSensitivity, minPitch, maxPitch);

            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (playerCamera != null)
            {
                playerCamera.transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }
        }

        private void UpdateMovement(float dt)
        {
            // While a teleport holds the CharacterController disabled (waiting for the destination
            // floor colliders), skip movement so no gravity accumulates in mid-air.
            if (_controller == null || !_controller.enabled)
            {
                return;
            }

            bool grounded = _controller.isGrounded;

            if (grounded)
            {
                _coyoteTimer = coyoteTime;
                if (_verticalVelocity < 0f)
                {
                    // Small downward bias keeps the controller glued to slopes/steps.
                    _verticalVelocity = -2f;
                }
            }
            else
            {
                _coyoteTimer -= dt;
            }

            // Jump buffering: a press slightly before landing still counts.
            if (_jumpAction.WasPressedThisFrame())
            {
                _jumpBufferTimer = jumpBufferTime;
            }
            else
            {
                _jumpBufferTimer -= dt;
            }

            bool canJump = _inventory == null || !_inventory.IsSpawned || _inventory.CanJump;
            if (_jumpBufferTimer > 0f && _coyoteTimer > 0f && canJump)
            {
                _verticalVelocity = Mathf.Sqrt(2f * Mathf.Abs(gravity) * jumpHeight);
                _jumpBufferTimer = 0f;
                _coyoteTimer = 0f;
                if (_inventory != null && _inventory.IsSpawned)
                {
                    _inventory.NotifyJump();
                }
            }

            _verticalVelocity += gravity * dt;

            Vector2 move = _cursorDesiredLocked ? _moveAction.ReadValue<Vector2>() : Vector2.zero;
            move = Vector2.ClampMagnitude(move, 1f);

            Vector3 forward = transform.forward;
            forward.y = 0f;
            forward.Normalize();
            Vector3 right = transform.right;
            right.y = 0f;
            right.Normalize();

            Vector3 wishDir = forward * move.y + right * move.x;
            if (wishDir.sqrMagnitude > 1f)
            {
                wishDir.Normalize();
            }

            bool hasInventory = _inventory != null && _inventory.IsSpawned;
            bool wantsSprint = _sprintAction.IsPressed() && move.y > 0.1f;
            bool sprinting = wantsSprint && (!hasInventory || _inventory.CanSprint);
            if (hasInventory && sprinting != _reportedSprinting)
            {
                _reportedSprinting = sprinting;
                _inventory.NotifySprinting(sprinting);
            }

            float targetSpeed = (sprinting ? sprintSpeed : walkSpeed) * _speedMultiplier;
            float accel = grounded ? acceleration : acceleration * airControl;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, wishDir * targetSpeed, accel * dt);

            Vector3 motion = _horizontalVelocity;
            motion.y = _verticalVelocity;
            _controller.Move(motion * dt);
        }
    }
}
