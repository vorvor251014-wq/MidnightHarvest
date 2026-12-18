using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class PlayerStaminaMovementTests : InputTestFixture
    {
        private const ushort TestPort = 47915;
        private Keyboard _keyboard;
        private GameObject _managerGo;
        private GameObject _floorGo;
        private NetworkManager _manager;
        private NetworkPlayer _player;
        private FirstPersonController _fpc;
        private PlayerInventory _inventory;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private void StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(40f, 0.5f, 40f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());
        }

        private IEnumerator WaitForPlayer()
        {
            _player = null;
            _fpc = null;
            _inventory = null;
            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _fpc == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _fpc = _player.GetComponent<FirstPersonController>();
                    _inventory = _player.GetComponent<PlayerInventory>();
                }
                if (_player == null || _fpc == null || _inventory == null) yield return null;
            }

            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_fpc, "FirstPersonController missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            Assert.IsTrue(_inventory.IsOwner);
            yield return WaitUntil(() => _fpc.enabled && _fpc.IsCursorLocked && _fpc.IsGrounded, 3f);
            yield return WaitUntil(() => Mathf.Abs(_inventory.Stamina - ItemRules.MaxStamina) < 1f, 3f);
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            yield return null;
            yield return null;
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None))
            {
                UnityEngine.Object.Destroy(leftover.gameObject);
            }
            NetworkPlayer leftoverPlayer = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            if (leftoverPlayer != null) UnityEngine.Object.Destroy(leftoverPlayer.gameObject);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Sprint_WithShift_DrainsStamina_StopsAtZero_AndRecovers()
        {
            StartHost();
            yield return WaitForPlayer();
            Assert.AreEqual(100f, _inventory.Stamina, 1f);

            Press(_keyboard.wKey);
            yield return null;
            Press(_keyboard.leftShiftKey);
            yield return WaitUntil(() => _inventory.IsSprinting && Mathf.Abs(_fpc.HorizontalSpeed - 6.5f) < 0.1f, 3f);
            Assert.AreEqual(6.5f, _fpc.HorizontalSpeed, 0.1f);

            // Drain deterministically to zero through the server tick while sprinting.
            _inventory.ServerTick(10f);
            Assert.AreEqual(0f, _inventory.Stamina, 0.001f);
            Assert.IsFalse(_inventory.IsSprinting);
            Assert.IsFalse(_inventory.CanSprint);
            yield return WaitUntil(() => Mathf.Abs(_fpc.HorizontalSpeed - 4f) < 0.1f, 2f);
            Assert.AreEqual(4f, _fpc.HorizontalSpeed, 0.1f, "Zero stamina forces walking speed.");

            Release(_keyboard.leftShiftKey);
            Release(_keyboard.wKey);
            yield return null;
            yield return null;

            _inventory.ServerTick(1f);
            _inventory.ServerTick(1f);
            Assert.GreaterOrEqual(_inventory.Stamina, 11f, "Stamina regenerates after the 1 s delay.");
            Assert.IsTrue(_inventory.CanSprint);

            Press(_keyboard.wKey);
            yield return null;
            Press(_keyboard.leftShiftKey);
            yield return WaitUntil(() => _inventory.IsSprinting && Mathf.Abs(_fpc.HorizontalSpeed - 6.5f) < 0.1f, 3f);
            Assert.AreEqual(6.5f, _fpc.HorizontalSpeed, 0.1f, "Sprinting is allowed again once stamina has recovered.");
            Release(_keyboard.leftShiftKey);
            Release(_keyboard.wKey);
        }

        [UnityTest]
        public IEnumerator Jump_SpendsStamina_AndIsBlockedWhenExhausted()
        {
            StartHost();
            yield return WaitForPlayer();
            float baseY = _player.transform.position.y;
            Assert.GreaterOrEqual(_inventory.Stamina, 99f);

            Press(_keyboard.spaceKey);
            bool airborne = false;
            float deadline = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_player.transform.position.y > baseY + 0.3f) airborne = true;
                if (airborne && _fpc.IsGrounded) break;
                yield return null;
            }
            Release(_keyboard.spaceKey);
            Assert.IsTrue(airborne, "Jump must work at full stamina.");
            Assert.AreEqual(88f, _inventory.Stamina, 2f, "Jump costs 12 stamina at zero load.");
            yield return WaitUntil(() => _fpc.IsGrounded, 2f);

            _inventory.ServerSetSprinting(true);
            _inventory.ServerTick(100f);
            Assert.AreEqual(0f, _inventory.Stamina, 0.001f);
            Assert.IsFalse(_inventory.CanJump);

            Press(_keyboard.spaceKey);
            bool jumpedWhileExhausted = false;
            float waitEnd = Time.realtimeSinceStartup + 0.35f;
            while (Time.realtimeSinceStartup < waitEnd)
            {
                if (_player.transform.position.y > baseY + 0.2f) jumpedWhileExhausted = true;
                yield return null;
            }
            Release(_keyboard.spaceKey);
            Assert.IsFalse(jumpedWhileExhausted, "Jump must be blocked at zero stamina.");
            yield return null;

            _inventory.ServerTick(1f);
            Assert.That(_inventory.Stamina, Is.InRange(5.5f, 9f));
            Assert.IsFalse(_inventory.CanJump, "6 stamina is below the 12 stamina jump cost.");
            Press(_keyboard.spaceKey);
            yield return null;
            yield return null;
            bool jumpedAtSix = _player.transform.position.y > baseY + 0.2f;
            Release(_keyboard.spaceKey);
            Assert.IsFalse(jumpedAtSix, "Jump needs 12 stamina.");
            yield return null;

            _inventory.ServerTick(1f);
            Assert.GreaterOrEqual(_inventory.Stamina, 11.9f);
            Assert.IsTrue(_inventory.CanJump);
            Press(_keyboard.spaceKey);
            bool jumpedAfterRegen = false;
            deadline = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < deadline)
            {
                if (_player.transform.position.y > baseY + 0.3f)
                {
                    jumpedAfterRegen = true;
                    break;
                }
                yield return null;
            }
            Release(_keyboard.spaceKey);
            Assert.IsTrue(jumpedAfterRegen, "Jump becomes available once stamina reaches the cost.");
        }
    }
}
