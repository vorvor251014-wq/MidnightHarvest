using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Phase 1 acceptance tests: loads Phase1_Test and drives the player through virtual
    /// Input System devices (keyboard / mouse), checking walk, sprint, jump, mouse look and
    /// cursor lock behaviour end to end.
    /// </summary>
    public class FirstPersonControllerPlayModeTests : InputTestFixture
    {
        private const string SceneName = "Phase1_Test";
        private const float MouseSensitivity = 0.12f; // matches FirstPersonController default

        private Keyboard _keyboard;
        private Mouse _mouse;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private IEnumerator LoadTestScene()
        {
            // Always reload: each test gets a fresh Player whose InputActions bind to the
            // virtual keyboard/mouse created in Setup() for that test.
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            // Let Awake/Start settle and the controller drop onto the floor.
            for (int i = 0; i < 6; i++)
            {
                yield return null;
            }
        }

        private static FirstPersonController GetPlayer(out GameObject player)
        {
            player = GameObject.Find("Player");
            Assert.IsNotNull(player, "Player object missing from Phase1_Test.");
            FirstPersonController fpc = player.GetComponent<FirstPersonController>();
            Assert.IsNotNull(fpc, "FirstPersonController missing on Player.");
            return fpc;
        }

        private static Transform GetCamera(FirstPersonController fpc)
        {
            Transform cam = fpc.transform.Find("Main Camera");
            Assert.IsNotNull(cam, "Main Camera child missing on Player.");
            return cam;
        }

        private static float SignedPitch(Transform cam)
        {
            float x = cam.localEulerAngles.x;
            return x > 180f ? x - 360f : x;
        }

        private static float AngleDelta(float from, float to)
        {
            return Mathf.DeltaAngle(from, to);
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end)
            {
                yield return null;
            }
        }

        /// <summary>
        /// Feeds one mouse-delta frame through the Input System the way real mouse motion arrives:
        /// the delta is queued during onBeforeUpdate of the dynamic update, so it is applied after
        /// the per-frame delta reset and is visible to gameplay Update() in the same frame.
        /// </summary>
        private IEnumerator ApplyMouseDelta(Vector2 delta)
        {
            bool queued = false;
            System.Action onBefore = null;
            onBefore = () =>
            {
                if (!Application.isPlaying)
                {
                    InputSystem.onBeforeUpdate -= onBefore;
                    return;
                }
                if (InputState.currentUpdateType != InputUpdateType.Dynamic)
                {
                    return;
                }
                InputSystem.onBeforeUpdate -= onBefore;
                InputSystem.QueueDeltaStateEvent(_mouse.delta, delta);
                queued = true;
            };
            InputSystem.onBeforeUpdate += onBefore;

            float deadline = Time.time + 1f;
            while (!queued && Time.time < deadline)
            {
                yield return null;
            }
            Assert.IsTrue(queued, "Mouse delta event was never queued.");
            // Let the frame containing the delta finish and the controller consume it.
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasRoomLightsPlayer_AndStartsWithLockedCursor()
        {
            yield return LoadTestScene();
            FirstPersonController fpc = GetPlayer(out GameObject player);

            // Room structure and obstacles exist with colliders.
            foreach (string path in new[]
                     {
                         "Environment/Structure/Floor",
                         "Environment/Structure/Ceiling",
                         "Environment/Structure/Wall_North",
                         "Environment/Structure/Wall_South",
                         "Environment/Structure/Wall_East",
                         "Environment/Structure/Wall_West",
                         "Environment/Pillars/Pillar_NW",
                         "Environment/Props/Crate_A",
                     })
            {
                GameObject go = GameObject.Find(path);
                Assert.IsNotNull(go, "Missing scene object: " + path);
                Assert.IsNotNull(go.GetComponent<Collider>(), "No collider on " + path);
            }

            // Room dimensions: 20 x 20 m interior.
            BoxCollider floor = GameObject.Find("Environment/Structure/Floor").GetComponent<BoxCollider>();
            float floorWidth = floor.size.x * floor.transform.localScale.x;
            float floorDepth = floor.size.z * floor.transform.localScale.z;
            Assert.GreaterOrEqual(floorWidth, 20f, "Room must be at least 20 m wide.");
            Assert.GreaterOrEqual(floorDepth, 20f, "Room must be at least 20 m deep.");

            // At least one enabled light source.
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            int enabledLights = 0;
            foreach (Light light in lights)
            {
                if (light.enabled && light.intensity > 0f)
                {
                    enabledLights++;
                }
            }
            Assert.GreaterOrEqual(enabledLights, 1, "Scene needs at least one light source.");

            // Camera is wired and the player is standing on the floor.
            Transform cam = GetCamera(fpc);
            Assert.IsNotNull(cam.GetComponent<Camera>(), "Main Camera has no Camera component.");
            Assert.IsTrue(fpc.IsGrounded, "Player should be grounded shortly after scene start.");
            Assert.AreEqual(0.03f, player.transform.position.y, 0.03f, "Player should rest on the floor.");

            // Cursor locked on Play.
            Assert.IsTrue(fpc.IsCursorLocked, "Cursor should be locked when play starts.");
            Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState);
            Assert.IsFalse(Cursor.visible);
        }

        [UnityTest]
        public IEnumerator Walk_MovesForwardAtAbout4mps()
        {
            yield return LoadTestScene();
            FirstPersonController fpc = GetPlayer(out GameObject player);

            Vector3 start = player.transform.position;
            float startYaw = player.transform.eulerAngles.y;

            Press(_keyboard.wKey);
            yield return null;
            yield return null;
            yield return WaitSeconds(0.75f);

            Assert.AreEqual(4f, fpc.HorizontalSpeed, 0.05f, "Walk speed should be ~4 m/s.");
            Vector3 end = player.transform.position;

            // Facing +X at spawn, so the player should travel along +X only.
            Assert.Greater(end.x - start.x, 2.3f, "Player did not walk forward far enough.");
            Assert.Less(Mathf.Abs(end.z - start.z), 0.05f, "Player drifted sideways while walking.");
            Assert.AreEqual(startYaw, player.transform.eulerAngles.y, 0.01f, "Walking must not rotate the player.");

            Release(_keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(0f, fpc.HorizontalSpeed, 0.01f, "Player should stop after releasing W.");
        }

        [UnityTest]
        public IEnumerator Sprint_WithShiftReachesAbout6_5mps()
        {
            yield return LoadTestScene();
            FirstPersonController fpc = GetPlayer(out GameObject player);

            Vector3 start = player.transform.position;

            Press(_keyboard.wKey);
            yield return null; // InputTestFixture queues events; let W apply before pressing Shift.
            Press(_keyboard.leftShiftKey);
            yield return null;
            yield return null;
            yield return WaitSeconds(0.6f);

            string diag = string.Format(
                "speed={0:F2} pos={1} locked={2} wKey={3} shiftKey={4} cursor={5} frame={6}",
                fpc.HorizontalSpeed, player.transform.position.ToString("F3"), fpc.IsCursorLocked,
                _keyboard.wKey.isPressed, _keyboard.leftShiftKey.isPressed, Cursor.lockState, Time.frameCount);
            Assert.AreEqual(6.5f, fpc.HorizontalSpeed, 0.05f, "Sprint speed should be ~6.5 m/s. " + diag);
            Assert.Greater(player.transform.position.x - start.x, 2.8f, "Sprint displacement too small. " + diag);

            Release(_keyboard.leftShiftKey);
            Release(_keyboard.wKey);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Jump_RisesAbout1_2m_AndLandsBackOnFloor()
        {
            yield return LoadTestScene();
            FirstPersonController fpc = GetPlayer(out GameObject player);

            float baseY = player.transform.position.y;
            float maxY = baseY;
            bool wasAirborne = false;

            Press(_keyboard.spaceKey);
            float end = Time.time + 1.3f;
            int frames = 0;
            while (Time.time < end)
            {
                if (frames == 3)
                {
                    Release(_keyboard.spaceKey);
                }
                frames++;
                float y = player.transform.position.y;
                if (y > maxY)
                {
                    maxY = y;
                }
                if (!fpc.IsGrounded && y > baseY + 0.05f)
                {
                    wasAirborne = true;
                }
                yield return null;
            }
            Release(_keyboard.spaceKey);

            float apex = maxY - baseY;
            Assert.IsTrue(wasAirborne, "Player never left the ground after pressing Space.");
            Assert.Greater(apex, 1.0f, "Jump apex too low.");
            Assert.Less(apex, 1.4f, "Jump apex too high.");
            Assert.IsTrue(fpc.IsGrounded, "Player should have landed.");
            Assert.AreEqual(baseY, player.transform.position.y, 0.03f, "Player should land back on the floor.");
        }

        [UnityTest]
        public IEnumerator MouseLook_RotatesYawAndPitch_AndClampsPitch()
        {
            yield return LoadTestScene();
            FirstPersonController fpc = GetPlayer(out GameObject player);
            Transform cam = GetCamera(fpc);

            float yaw0 = player.transform.eulerAngles.y;
            float pitch0 = SignedPitch(cam);
            Assert.AreEqual(0f, pitch0, 0.01f, "Camera should start level.");

            // Horizontal mouse movement -> yaw.
            yield return ApplyMouseDelta(new Vector2(100f, 0f));
            float yaw1 = player.transform.eulerAngles.y;
            float expectedYaw = 100f * MouseSensitivity;
            Assert.AreEqual(expectedYaw, AngleDelta(yaw0, yaw1), 0.5f,
                string.Format("Yaw did not match mouse X * sensitivity. yaw0={0:F2} yaw1={1:F2}", yaw0, yaw1));

            // Vertical mouse movement -> pitch. Input System mouse delta Y is positive when the
            // mouse moves up, so pushing the mouse up tilts the camera up (negative X euler).
            yield return ApplyMouseDelta(new Vector2(0f, 50f));
            float pitch1 = SignedPitch(cam);
            Assert.AreEqual(-50f * MouseSensitivity, pitch1 - pitch0, 0.5f,
                string.Format("Pitch did not match mouse Y * sensitivity. pitch0={0:F2} pitch1={1:F2}", pitch0, pitch1));

            // Mouse pushed far down (negative delta Y) clamps looking down at +85 degrees.
            yield return ApplyMouseDelta(new Vector2(0f, -5000f));
            float pitch2 = SignedPitch(cam);
            Assert.AreEqual(85f, pitch2, 0.1f, "Pitch should clamp at +85 degrees, was " + pitch2.ToString("F2"));

            // Mouse pushed far up (positive delta Y) clamps looking up at -85 degrees.
            yield return ApplyMouseDelta(new Vector2(0f, 5000f));
            float pitch3 = SignedPitch(cam);
            Assert.AreEqual(-85f, pitch3, 0.1f, "Pitch should clamp at -85 degrees, was " + pitch3.ToString("F2"));
        }

        [UnityTest]
        public IEnumerator Escape_UnlocksCursor_AndLeftClickRelocks()
        {
            yield return LoadTestScene();
            FirstPersonController fpc = GetPlayer(out GameObject player);

            Assert.IsTrue(fpc.IsCursorLocked);

            // Esc unlocks.
            Press(_keyboard.escapeKey);
            yield return null;
            yield return null;
            Release(_keyboard.escapeKey);
            yield return null;

            Assert.IsFalse(fpc.IsCursorLocked, "Esc should unlock the cursor.");
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState);
            Assert.IsTrue(Cursor.visible);

            // While unlocked, movement input is ignored and mouse look does not rotate the view.
            Vector3 before = player.transform.position;
            float yawBefore = player.transform.eulerAngles.y;
            Press(_keyboard.wKey);
            Move(_mouse.position, new Vector2(500f, 300f), new Vector2(200f, 0f));
            yield return WaitSeconds(0.25f);
            Release(_keyboard.wKey);
            Vector3 after = player.transform.position;
            Assert.AreEqual(before.x, after.x, 0.001f, "Player should not move in X while cursor is unlocked.");
            Assert.AreEqual(before.z, after.z, 0.001f, "Player should not move in Z while cursor is unlocked.");
            Assert.AreEqual(yawBefore, player.transform.eulerAngles.y, 0.01f, "Look should be disabled while unlocked.");

            // Left click re-locks.
            Press(_mouse.leftButton);
            yield return null;
            yield return null;
            Release(_mouse.leftButton);
            yield return null;

            Assert.IsTrue(fpc.IsCursorLocked, "Left click should re-lock the cursor.");
            Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState);
            Assert.IsFalse(Cursor.visible);
        }
    }
}
