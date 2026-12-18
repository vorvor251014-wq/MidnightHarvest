using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class VillageSceneTests
    {
        [UnityTest]
        public IEnumerator Village_HasMarketAndBuyer_AndOnlyOneRiceStation()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            GameObject village = GameObject.Find("Village");
            Assert.IsNotNull(village);
            foreach (string name in new[] { "Village_RiceMarket", "Village_Signpost", "Village_Well", "Village_House_A", "Village_House_B", "Village_House_C", "Villager_RiceBuyer" })
                Assert.IsNotNull(village.transform.Find(name), "Missing village object " + name);

            Transform npc = village.transform.Find("Villager_RiceBuyer");
            Assert.AreEqual(-47.65f, npc.position.z, 0.01f);
            Assert.Greater(npc.GetComponentsInChildren<Renderer>(true).Length, 0);
            GameObject rice = GameObject.Find("Economy/Stations/Station_RiceBuyer");
            Assert.IsNotNull(rice);
            Assert.AreEqual(-45.93f, rice.transform.position.z, 0.01f);
            Assert.AreEqual(EconomyStationKind.RiceBuyer, rice.GetComponent<EconomyStationView>().Kind);
            Assert.IsNotNull(rice.GetComponent<BoxCollider>());
            int buyers = 0;
            foreach (EconomyStationView view in Object.FindObjectsByType<EconomyStationView>(FindObjectsSortMode.None))
                if (view.Kind == EconomyStationKind.RiceBuyer) buyers++;
            Assert.AreEqual(1, buyers, "The old home rice stall must not remain as a second selling point.");
            GameObject seed = GameObject.Find("Economy/Stations/Station_SeedShop");
            Assert.IsNotNull(seed);
            Assert.AreEqual(-8.9f, seed.transform.position.z, 0.01f, "Seed shop remains at home.");

            Physics.SyncTransforms();
            Assert.IsTrue(Physics.Raycast(new Vector3(0f, 1.55f, -44.4f), Vector3.back, out RaycastHit hit, 2.5f, ~0, QueryTriggerInteraction.Ignore));
            Assert.AreSame(rice.GetComponent<EconomyStationView>(), hit.collider.GetComponentInParent<EconomyStationView>(),
                "The customer-side look ray should reach the rice station, not a decorative collider.");
        }

        [UnityTest]
        public IEnumerator Village_EntranceHasWalkableApproachAroundSign()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            Physics.SyncTransforms();
            Assert.IsFalse(Physics.SphereCast(new Vector3(4f, 1f, -40.5f), 0.3f, Vector3.back, out RaycastHit first, 4f, ~0, QueryTriggerInteraction.Ignore),
                "Entrance approach blocked by " + (first.collider != null ? first.collider.name : "unknown"));
            Assert.IsFalse(Physics.SphereCast(new Vector3(4f, 1f, -44.5f), 0.3f, Vector3.left, out RaycastHit second, 4f, ~0, QueryTriggerInteraction.Ignore),
                "Market approach blocked by " + (second.collider != null ? second.collider.name : "unknown"));
        }
    }
}
