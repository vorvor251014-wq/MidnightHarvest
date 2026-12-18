using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class CoopHostPlayModeTests : InputTestFixture
    {
        private const ushort TestPort = 47791;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private NetworkManager _nm;
        private NetworkSession _session;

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

        private IEnumerator StartHostInCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            _nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            _session = UnityEngine.Object.FindFirstObjectByType<NetworkSession>();
            Assert.IsNotNull(_nm);
            Assert.IsNotNull(_session);
            Assert.IsTrue(_session.StartHost(TestPort));
            float deadline = Time.realtimeSinceStartup + 5f;
            while (!(_nm.IsHost && _nm.LocalClient != null && _nm.LocalClient.PlayerObject != null) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.IsNotNull(_nm.LocalClient, "Local client missing.");
            Assert.IsNotNull(_nm.LocalClient.PlayerObject, "Host player was not spawned.");
        }

        private IEnumerator StopHost()
        {
            _session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (_nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_BootstrapsSession_AndSpawnsLocalOwnerPlayer()
        {
            yield return StartHostInCoopScene();
            NetworkPlayer owner = _nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            Assert.IsNotNull(owner);
            Assert.IsTrue(owner.IsOwner);
            Assert.AreEqual(NetworkSession.HostingStatus(TestPort, 1), _session.Status);
            Assert.AreEqual(1, _nm.ConnectedClientsIds.Count);
            Assert.IsTrue(owner.GetComponent<FirstPersonController>().enabled);
            Assert.IsTrue(owner.GetComponent<CharacterController>().enabled);
            Assert.IsTrue(owner.transform.Find("Main Camera").gameObject.activeInHierarchy);
            Assert.IsFalse(owner.transform.Find("BodyVisual").gameObject.activeSelf);

            yield return WaitSeconds(0.5f);
            CharacterController cc = owner.GetComponent<CharacterController>();
            Assert.IsTrue(cc.isGrounded);
            Assert.AreEqual(PlayerSlots.SpawnPosition(0).x, owner.transform.position.x, 0.1f);
            Assert.AreEqual(PlayerSlots.SpawnPosition(0).z, owner.transform.position.z, 0.1f);

            yield return StopHost();
            Assert.IsFalse(_session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, _session.Status);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>());
        }

        [UnityTest]
        public IEnumerator Host_LocalPlayer_Walks_AndPublishesMoveSpeed()
        {
            yield return StartHostInCoopScene();
            NetworkPlayer owner = _nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            yield return WaitSeconds(0.3f);
            Vector3 start = owner.transform.position;

            Press(_keyboard.wKey);
            yield return null;
            yield return null;
            yield return WaitSeconds(0.75f);
            Assert.Greater(owner.transform.position.x - start.x, 2.3f, "Owner player did not walk forward on +X.");
            Assert.Greater(owner.MoveSpeed, 3.5f, "MoveSpeed NetworkVariable was not published while walking.");
            Release(_keyboard.wKey);
            yield return WaitSeconds(0.4f);
            Assert.Less(owner.MoveSpeed, 0.1f, "MoveSpeed should return to ~0 after stopping.");

            yield return StopHost();
        }
    }
}
