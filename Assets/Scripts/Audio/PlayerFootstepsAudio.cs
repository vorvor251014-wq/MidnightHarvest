using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Local footstep / jump / land one-shots for the local first-person controller (SoundDesignDoc §4 E).
    /// Reads the existing FirstPersonController state (HorizontalSpeed, IsGrounded) without modifying it.
    /// Phase A is local 2D only; remote players' 3D footsteps arrive with AudioNet in Phase B.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerFootstepsAudio : MonoBehaviour
    {
        public const float WalkSpeedThreshold = 0.5f;
        /// <summary>FirstPersonController.walkSpeed (4 m/s) + margin; above this counts as sprinting.</summary>
        public const float SprintSpeedThreshold = 4.6f;
        public const float WalkStepIntervalSeconds = 0.5f;
        public const float SprintStepIntervalSeconds = 0.33f;

        [SerializeField] private FirstPersonController controller;

        private float _stepTimer;
        private bool _wasGrounded = true;

        public FirstPersonController Controller => controller;
        public int StepCount { get; private set; }
        public int JumpCount { get; private set; }
        public int LandCount { get; private set; }

        private void Awake()
        {
            if (controller == null)
            {
                controller = GetComponent<FirstPersonController>();
            }

            _wasGrounded = controller == null || controller.IsGrounded;
        }

        private void Update()
        {
            if (controller == null || !controller.enabled)
            {
                return;
            }

            Tick(Time.deltaTime);
        }

        /// <summary>Public so tests can also drive the state machine deterministically.</summary>
        public void Tick(float deltaTime)
        {
            if (controller == null || deltaTime <= 0f)
            {
                return;
            }

            bool grounded = controller.IsGrounded;
            float speed = controller.HorizontalSpeed;

            if (!grounded && _wasGrounded)
            {
                // Phase A placeholder: leaving the ground counts as a jump (FirstPersonController has no jump event yet).
                JumpCount++;
                Sfx.Play2D(SfxId.PlayerJump);
            }

            if (!grounded)
            {
                _stepTimer = 0f;
            }
            else
            {
                if (!_wasGrounded)
                {
                    LandCount++;
                    Sfx.Play2D(SfxId.PlayerLand);
                }

                if (speed > WalkSpeedThreshold)
                {
                    bool sprint = speed > SprintSpeedThreshold;
                    float interval = sprint ? SprintStepIntervalSeconds : WalkStepIntervalSeconds;
                    _stepTimer += deltaTime;
                    if (_stepTimer >= interval)
                    {
                        _stepTimer -= interval;
                        if (_stepTimer > interval)
                        {
                            _stepTimer = 0f;
                        }

                        Sfx.Play2D(sprint ? SfxId.PlayerFootstepSprint : SfxId.PlayerFootstepWalk);
                        StepCount++;
                    }
                }
                else
                {
                    _stepTimer = 0f;
                }
            }

            _wasGrounded = grounded;
        }
    }
}
