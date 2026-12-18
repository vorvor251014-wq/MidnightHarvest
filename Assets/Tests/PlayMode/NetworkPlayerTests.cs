using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class NetworkPlayerTests
    {
        private GameObject _instance;
        private GameObject _floor;

        private GameObject CreatePlayer()
        {
            GameObject prefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            Assert.IsNotNull(prefab, "Missing Resources/Network/NetworkPlayer.prefab");
            _instance = Object.Instantiate(prefab);
            return _instance;
        }

        private void CreateFloor()
        {
            _floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floor.name = "TestFloor";
            _floor.transform.position = new Vector3(0f, -0.25f, 0f);
            _floor.transform.localScale = new Vector3(21f, 0.5f, 21f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_instance != null) Object.Destroy(_instance);
            if (_floor != null) Object.Destroy(_floor);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Prefab_HasNetworkComponents_WithOwnerAuthority()
        {
            GameObject p = CreatePlayer();
            NetworkObject networkObject = p.GetComponent<NetworkObject>();
            Assert.IsNotNull(networkObject);
            Assert.AreNotEqual(0u, networkObject.PrefabIdHash, "NetworkObject prefab hash must be non-zero or standalone builds cannot spawn players.");
            NetworkTransform nt = p.GetComponent<NetworkTransform>();
            Assert.IsNotNull(nt);
            Assert.AreEqual(NetworkTransform.AuthorityModes.Owner, nt.AuthorityMode);
            Assert.IsTrue(nt.Interpolate);
            CharacterController cc = p.GetComponent<CharacterController>();
            Assert.AreEqual(1.8f, cc.height, 0.001f);
            Assert.AreEqual(0.35f, cc.radius, 0.001f);
            FirstPersonController fpc = p.GetComponent<FirstPersonController>();
            Assert.IsNotNull(fpc);
            Assert.IsFalse(fpc.enabled, "Controller must start disabled so remote copies never run it.");
            Transform cam = p.transform.Find("Main Camera");
            Assert.IsNotNull(cam);
            Assert.IsFalse(cam.gameObject.activeSelf, "First-person camera must start inactive on the prefab.");
            Assert.IsNotNull(cam.GetComponent<AudioListener>());
            Assert.IsTrue(p.transform.Find("BodyVisual").gameObject.activeSelf);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ApplyLocalSetup_EnablesOwnView_AndKeepsSpawnTransform()
        {
            GameObject p = CreatePlayer();
            CreateFloor();
            // Simulate the server-assigned spawn transform applied before OnNetworkSpawn.
            p.transform.SetPositionAndRotation(PlayerSlots.SpawnPosition(1), PlayerSlots.SpawnRotation(1));
            NetworkPlayer np = p.GetComponent<NetworkPlayer>();
            np.ApplyLocalSetup();
            yield return null;
            Assert.IsTrue(p.GetComponent<FirstPersonController>().enabled);
            Assert.IsTrue(p.GetComponent<CharacterController>().enabled);
            Assert.IsTrue(p.transform.Find("Main Camera").gameObject.activeInHierarchy);
            Assert.IsFalse(p.transform.Find("BodyVisual").gameObject.activeSelf);
            Assert.AreEqual(PlayerSlots.SpawnPosition(1).x, p.transform.position.x, 0.05f);
            Assert.AreEqual(PlayerSlots.SpawnPosition(1).z, p.transform.position.z, 0.05f);
            Assert.AreEqual(270f, p.transform.eulerAngles.y, 0.5f);
            float deadline = Time.realtimeSinceStartup + 2f;
            while (!p.GetComponent<CharacterController>().isGrounded && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(p.GetComponent<CharacterController>().isGrounded);
            Assert.AreEqual(0.03f, p.transform.position.y, 0.05f);
        }

        [UnityTest]
        public IEnumerator ApplyRemoteSetup_DisablesInputAndCamera_AndDoesNotTouchCursor()
        {
            GameObject p = CreatePlayer();
            NetworkPlayer np = p.GetComponent<NetworkPlayer>();
            Cursor.lockState = CursorLockMode.None;
            np.ApplyRemoteSetup();
            yield return null;
            Assert.IsFalse(p.GetComponent<FirstPersonController>().enabled);
            Assert.IsFalse(p.GetComponent<CharacterController>().enabled);
            Transform cam = p.transform.Find("Main Camera");
            Assert.IsFalse(cam.gameObject.activeInHierarchy);
            Assert.IsFalse(cam.GetComponent<AudioListener>().isActiveAndEnabled);
            Assert.IsTrue(p.transform.Find("BodyVisual").gameObject.activeSelf);
            Assert.AreEqual(CursorLockMode.None, Cursor.lockState, "Spawning a remote player must not unlock the local cursor.");
        }
    }
}
