using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerBodyAnimatorTests
    {
        [Test]
        public void Angle_IsZeroWhenStill_AndFullAtWalkSpeed()
        {
            Assert.AreEqual(0f, PlayerBodyAnimator.Angle(Mathf.PI * 0.5f, 0f), 0.001f);
            Assert.AreEqual(PlayerBodyAnimator.SwingDegrees, PlayerBodyAnimator.Angle(Mathf.PI * 0.5f, PlayerBodyAnimator.FullSwingSpeed), 0.001f);
            Assert.AreEqual(PlayerBodyAnimator.SwingDegrees, PlayerBodyAnimator.Angle(Mathf.PI * 0.5f, 6.5f), 0.001f, "Sprint must not exceed full swing.");
            Assert.AreEqual(-PlayerBodyAnimator.SwingDegrees, PlayerBodyAnimator.Angle(Mathf.PI * 1.5f, 4f), 0.001f);
            Assert.AreEqual(35f, PlayerBodyAnimator.SwingDegrees, 0.001f);
        }

        [Test]
        public void NextPhase_ResetsWhenStill_AndAdvancesFasterWithSpeed()
        {
            Assert.AreEqual(0f, PlayerBodyAnimator.NextPhase(2f, 0f, 0.1f), 0.0001f);
            Assert.Greater(PlayerBodyAnimator.NextPhase(0.5f, 6.5f, 0.1f), PlayerBodyAnimator.NextPhase(0.5f, 4f, 0.1f));
            Assert.Greater(PlayerBodyAnimator.NextPhase(0.5f, 4f, 0.1f), 0.5f);
        }

        [UnityTest]
        public IEnumerator Tick_SwingsLimbs_AndReturnsToNeutralWhenStill()
        {
            var root = new GameObject("Animator");
            var leftLeg = new GameObject("L").transform;
            var rightLeg = new GameObject("R").transform;
            var leftArm = new GameObject("LA").transform;
            var rightArm = new GameObject("RA").transform;
            leftLeg.SetParent(root.transform, false);
            rightLeg.SetParent(root.transform, false);
            leftArm.SetParent(root.transform, false);
            rightArm.SetParent(root.transform, false);
            var animator = root.AddComponent<PlayerBodyAnimator>();
            animator.Configure(leftLeg, rightLeg, leftArm, rightArm);

            animator.Tick(4f, 0.1f);
            float leg = Mathf.DeltaAngle(0f, leftLeg.localEulerAngles.x);
            Assert.Greater(Mathf.Abs(leg), 0.1f);
            Assert.AreEqual(-leg, Mathf.DeltaAngle(0f, rightLeg.localEulerAngles.x), 0.01f);
            Assert.AreEqual(-leg, Mathf.DeltaAngle(0f, leftArm.localEulerAngles.x), 0.01f);
            Assert.AreEqual(leg, Mathf.DeltaAngle(0f, rightArm.localEulerAngles.x), 0.01f);

            animator.Tick(0f, 0.1f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, leftLeg.localEulerAngles.x), 0.01f);
            Object.Destroy(root);
            yield return null;
        }
    }
}
