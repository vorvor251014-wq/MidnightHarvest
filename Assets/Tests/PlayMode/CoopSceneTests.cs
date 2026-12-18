using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class CoopSceneTests
    {
        [UnityTest]
        public IEnumerator Scene_HasConfiguredNetworkManager_WithPlayerPrefab_AndApproval()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            GameObject nmGo = GameObject.Find("NetworkManager");
            Assert.IsNotNull(nmGo, "NetworkManager object missing from Coop_Test.");
            NetworkManager nm = nmGo.GetComponent<NetworkManager>();
            Assert.IsNotNull(nm);
            UnityTransport transport = nmGo.GetComponent<UnityTransport>();
            Assert.IsNotNull(transport);
            Assert.IsNotNull(nmGo.GetComponent<NetworkSession>());
            Assert.IsTrue(nm.NetworkConfig.ConnectionApproval);
            Assert.AreSame(transport, nm.NetworkConfig.NetworkTransport);
            GameObject prefab = nm.NetworkConfig.PlayerPrefab;
            Assert.IsNotNull(prefab);
            Assert.IsNotNull(prefab.GetComponent<NetworkPlayer>());
            Assert.IsNotNull(prefab.GetComponent<NetworkObject>());
            Assert.IsNotNull(GameObject.Find("Environment/Structure/Floor"));
            Assert.IsNotNull(GameObject.Find("Lighting/Light_CeilingWarm"));
        }

        [UnityTest]
        public IEnumerator Scene_HasConnectionMenu_AndNoStaticPlayer()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
            Assert.IsNull(GameObject.Find("Player"), "Coop_Test must not contain a static Player.");
            Assert.IsNull(Object.FindFirstObjectByType<NetworkPlayer>());
            ConnectionMenu menu = Object.FindFirstObjectByType<ConnectionMenu>();
            Assert.IsNotNull(menu);
            Transform canvas = menu.transform.Find("ConnectionCanvas");
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.GetComponent<Canvas>().renderMode);
            const string panel = "ConnectionCanvas/ConnectionPanel/";
            Assert.IsFalse(menu.IsPanelVisible, "Co-op panel stays hidden until the COOP main-menu button reveals it.");
            Assert.AreEqual("127.0.0.1", menu.transform.Find(panel + "AddressInput").GetComponent<InputField>().text);
            Assert.AreEqual("7777", menu.transform.Find(panel + "PortInput").GetComponent<InputField>().text);
            Assert.IsNotNull(menu.transform.Find(panel + "HostButton").GetComponent<Button>());
            Assert.IsNotNull(menu.transform.Find(panel + "JoinButton").GetComponent<Button>());
            Assert.IsNotNull(menu.transform.Find(panel + "LeaveButton").GetComponent<Button>());
            Assert.IsNotNull(menu.transform.Find(panel + "CloseButton").GetComponent<Button>());
            Assert.AreEqual(NetworkSession.DisconnectedStatus, menu.transform.Find(panel + "StatusText").GetComponent<Text>().text);
            menu.ShowPanel();
            yield return null;
            Assert.IsTrue(menu.IsPanelVisible);
            Assert.IsNotNull(GameObject.Find(panel + "HostButton"), "Shown co-op panel is active and findable.");
            menu.HidePanel();
            yield return null;
            Assert.IsFalse(menu.IsPanelVisible);
        }
    }
}
