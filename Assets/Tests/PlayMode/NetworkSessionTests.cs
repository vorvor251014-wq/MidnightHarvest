using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class NetworkSessionTests
    {
        private GameObject _go;
        private NetworkManager _manager;
        private NetworkSession _session;

        private void CreateManager()
        {
            _go = new GameObject("NetworkManager");
            _go.SetActive(false);
            _manager = _go.AddComponent<NetworkManager>();
            _go.AddComponent<UnityTransport>();
            _session = _go.AddComponent<NetworkSession>();
            _go.SetActive(true);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_session != null && _session.IsActive) _session.Leave();
            if (_go != null) UnityEngine.Object.Destroy(_go);
            yield return null;
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        [Test]
        public void DisconnectStatus_AppendsReasonWhenPresent()
        {
            Assert.AreEqual(NetworkSession.DisconnectedStatus, NetworkSession.DisconnectStatus(string.Empty));
            Assert.AreEqual(NetworkSession.DisconnectedStatus, NetworkSession.DisconnectStatus(null));
            Assert.AreEqual("Disconnected: Server is full (4 players max).",
                NetworkSession.DisconnectStatus("Server is full (4 players max)."));
        }

        [UnityTest]
        public IEnumerator StartHost_BeginsHosting_AndReportsPlayerCount()
        {
            CreateManager();
            Assert.IsTrue(_session.StartHost(47771));
            yield return WaitUntil(() => _manager.IsHost && _manager.IsListening && _manager.ConnectedClientsIds.Count == 1
                && _session.Status == NetworkSession.HostingStatus(47771, 1));
            Assert.IsTrue(_session.IsActive);
            Assert.AreEqual(NetworkSession.HostingStatus(47771, 1), _session.Status);
        }

        [UnityTest]
        public IEnumerator Leave_ShutsDown_AndReportsDisconnected()
        {
            CreateManager();
            Assert.IsTrue(_session.StartHost(47772));
            yield return WaitUntil(() => _manager.IsHost && _manager.ConnectedClientsIds.Count == 1);
            _session.Leave();
            yield return WaitUntil(() => !_manager.IsListening && !_session.IsActive);
            Assert.AreEqual(NetworkSession.DisconnectedStatus, _session.Status);
        }

        [UnityTest]
        public IEnumerator RejectsInvalidInput_AndIgnoresReentry()
        {
            CreateManager();
            Assert.IsFalse(_session.StartHost(0));
            Assert.AreEqual(NetworkSession.InvalidPortStatus, _session.Status);
            Assert.IsFalse(_session.StartClient("   ", 47773));
            Assert.AreEqual(NetworkSession.EmptyAddressStatus, _session.Status);

            Assert.IsTrue(_session.StartHost(47773));
            yield return WaitUntil(() => _manager.IsHost && _manager.ConnectedClientsIds.Count == 1
                && _session.Status == NetworkSession.HostingStatus(47773, 1));

            Assert.IsFalse(_session.StartHost(47774), "Starting a second session while active must fail.");
            Assert.IsFalse(_session.StartClient("127.0.0.1", 47774));
            Assert.AreEqual(NetworkSession.HostingStatus(47773, 1), _session.Status);

            _session.Leave();
            yield return WaitUntil(() => !_manager.IsListening);
            _session.Leave(); // no-op when idle
            Assert.AreEqual(NetworkSession.DisconnectedStatus, _session.Status);
        }
    }
}
