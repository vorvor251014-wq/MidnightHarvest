using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class LobbyInputBlockTests : InputTestFixture
    {
        private Keyboard _keyboard;
        private Mouse _mouse;
        private GameObject _playerGo;
        private GameObject _floorGo;
        private FirstPersonController _fpc;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        private static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        [UnityTest]
        public IEnumerator BlockedFpc_DoesNotRelockOnClick_Move_OrJump_AndUnblocksCleanly()
        {
            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "BlockTestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _playerGo = new GameObject("BlockTestPlayer");
            _playerGo.transform.position = new Vector3(0f, 0.05f, 0f);
            CharacterController controller = _playerGo.AddComponent<CharacterController>();
            controller.height = 1.8f;
            controller.radius = 0.35f;
            controller.center = new Vector3(0f, 0.9f, 0f);
            _fpc = _playerGo.AddComponent<FirstPersonController>();
            yield return null;
            yield return null;
            yield return WaitSeconds(0.15f);

            Assert.IsTrue(_fpc.IsCursorLocked, "Normal gameplay starts with the cursor locked.");
            Assert.IsFalse(_fpc.IsInputBlocked);

            _fpc.SetInputBlocked(true);
            _fpc.UnlockCursor();
            Assert.IsTrue(_fpc.IsInputBlocked);
            Assert.IsFalse(_fpc.IsCursorLocked);

            Press(_mouse.leftButton);
            yield return null;
            yield return null;
            Release(_mouse.leftButton);
            yield return null;
            yield return null;
            Assert.IsFalse(_fpc.IsCursorLocked, "Blocked FPC must not relock the cursor on left click.");

            Vector3 beforeJump = _playerGo.transform.position;
            Press(_keyboard.spaceKey);
            yield return null;
            yield return null;
            Release(_keyboard.spaceKey);
            yield return WaitSeconds(0.25f);
            Assert.LessOrEqual(_playerGo.transform.position.y - beforeJump.y, 0.05f, "Blocked FPC must not jump in the lobby.");

            Press(_keyboard.wKey);
            yield return WaitSeconds(0.25f);
            Release(_keyboard.wKey);
            Assert.Less(Mathf.Abs(_playerGo.transform.position.x - beforeJump.x), 0.05f, "Blocked FPC must not walk in the lobby.");

            _fpc.SetInputBlocked(false);
            _fpc.LockCursor();
            Assert.IsFalse(_fpc.IsInputBlocked);
            Assert.IsTrue(_fpc.IsCursorLocked);

            yield return null;
            UnityEngine.Object.Destroy(_playerGo);
            UnityEngine.Object.Destroy(_floorGo);
            yield return null;
        }
    }
}
