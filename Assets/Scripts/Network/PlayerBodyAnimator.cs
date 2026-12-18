using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Procedural walk cycle for the primitive third-person body. Driven by the replicated
    /// horizontal speed so remote copies swing their limbs without any animation clips.
    /// </summary>
    public sealed class PlayerBodyAnimator : MonoBehaviour
    {
        public const float SwingDegrees = 35f;
        public const float FullSwingSpeed = 4f;

        [SerializeField] private Transform leftLeg;
        [SerializeField] private Transform rightLeg;
        [SerializeField] private Transform leftArm;
        [SerializeField] private Transform rightArm;

        public float Phase { get; private set; }

        public void Configure(Transform leftLeg, Transform rightLeg, Transform leftArm, Transform rightArm)
        {
            this.leftLeg = leftLeg;
            this.rightLeg = rightLeg;
            this.leftArm = leftArm;
            this.rightArm = rightArm;
        }

        public static float Angle(float phase, float speed)
        {
            return Mathf.Sin(phase) * SwingDegrees * Mathf.Clamp01(speed / FullSwingSpeed);
        }

        public static float NextPhase(float phase, float speed, float deltaTime)
        {
            return speed < 0.1f ? 0f : phase + deltaTime * (6f + speed);
        }

        public void Tick(float speed, float deltaTime)
        {
            Phase = NextPhase(Phase, speed, deltaTime);
            float angle = Angle(Phase, speed);

            if (leftLeg != null) leftLeg.localRotation = Quaternion.Euler(angle, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            if (leftArm != null) leftArm.localRotation = Quaternion.Euler(-angle, 0f, 0f);
            if (rightArm != null) rightArm.localRotation = Quaternion.Euler(angle, 0f, 0f);
        }
    }
}
