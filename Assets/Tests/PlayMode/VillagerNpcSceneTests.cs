using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Guards the static NPCs placed in Coop_Test (root "Villagers"):
    /// - two warm-palette merchant models (Character_PlayerModel: 20 renderers, M_Char_* materials,
    ///   standing behind their stall(s) facing the customer side) serve the remaining stations:
    ///   Villager_SeedAndRiceMerchant (home SeedShop only) and Villager_ItemMerchant (five north stalls).
    ///   The separate village rice buyer stands at the new market;
    /// - Villager_CastleGuard (NPC_CastleGuard prefab) stands in front of the King's castle gate and
    ///   carries the only interact box child "TaxStation" (BoxCollider + EconomyStationView
    ///   Kind=TaxCollector) so E on the guard opens the tax ShopWindow — tax payment moved here from
    ///   the removed Station_TaxCollector stall / Villager_TaxCollector merchant;
    /// - NPC roots stay collider-free and script-free, so movement and E-raycasts only hit the
    ///   TaxStation child, and nobody pokes through the room walls.
    /// (The villager model Character_Villager_Baked is the PLAYER character now, not an NPC here.)
    /// </summary>
    public class VillagerNpcSceneTests
    {
        // Station centres sit at |z| = 8.9, wall inner face at |z| = 10.05. Merchant half-depth is
        // 0.744 -> back offset = (10.05 - 8.9 - 0.02 margin) - 0.744 = 0.386 m.
        private const float ExpectedMerchantBackOffset = 0.386f;
        private const float WallInnerZ = 10.05f;

        // Columns: NPC name, station paths separated by '|', yaw.
        // The home merchant serves seeds; rice is sold at the village market.
        // All five item stalls share one merchant at the row centre (behind the middle stall).
        private static readonly string[,] Expected =
        {
            { "Villager_SeedAndRiceMerchant", "Economy/Stations/Station_SeedShop", "0" },
            { "Villager_ItemMerchant", "ItemShop/Stations/Station_ManaPotion|ItemShop/Stations/Station_WaterSprayer|ItemShop/Stations/Station_StormStaff|ItemShop/Stations/Station_ManaRootRing|ItemShop/Stations/Station_BagUpgrade", "180" },
        };

        private static readonly string[] RemovedNames =
        {
            "Villager_SeedSeller", "Villager_RiceBuyer",
            "Villager_ManaPotionSeller", "Villager_WaterSprayerSeller", "Villager_StormStaffSeller",
            "Villager_ManaRootRingSeller", "Villager_BagUpgradeSeller",
            "Villager_TaxCollector",
            "NPC_Villager_Station",
        };

        [UnityTest]
        public IEnumerator Scene_HasVillagerNpcsBehindStations_WithoutColliders()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameObject root = GameObject.Find("Villagers");
            Assert.IsNotNull(root, "Villagers root missing from Coop_Test (run ChromaDemo/Coop/Rebuild Coop_Test Scene or ChromaDemo/Art/Place Villagers In Coop_Test).");
            Assert.AreEqual(Expected.GetLength(0) + 1, root.transform.childCount, "Two station merchants + the castle guard; the freestanding villager and the old tax collector NPC were removed.");

            for (int r = 0; r < RemovedNames.Length; r++)
            {
                Assert.IsNull(root.transform.Find(RemovedNames[r]), RemovedNames[r] + " was removed/merged away and must not exist.");
            }

            for (int i = 0; i < Expected.GetLength(0); i++)
            {
                string villagerName = Expected[i, 0];
                string[] stationPaths = Expected[i, 1].Split('|');
                float yaw = float.Parse(Expected[i, 2], System.Globalization.CultureInfo.InvariantCulture);

                Transform villager = root.transform.Find(villagerName);
                Assert.IsNotNull(villager, "Missing NPC " + villagerName);
                Vector3 anchor = Vector3.zero;
                for (int p = 0; p < stationPaths.Length; p++)
                {
                    GameObject station = GameObject.Find(stationPaths[p]);
                    Assert.IsNotNull(station, "Missing station " + stationPaths[p]);
                    anchor += station.transform.position;
                }

                anchor /= stationPaths.Length;

                Renderer[] renderers = villager.GetComponentsInChildren<Renderer>(true);
                Assert.AreEqual(20, renderers.Length, villagerName + " should be an instance of the warm-palette merchant model Character_PlayerModel (20 renderers).");
                for (int r = 0; r < renderers.Length; r++)
                {
                    Material material = renderers[r].sharedMaterial;
                    Assert.IsNotNull(material, villagerName + " renderer " + r + " has no material.");
                    Assert.IsTrue(material.name.StartsWith("M_Char_"), villagerName + " should use warm-palette merchant materials (M_Char_*), found " + material.name);
                }

                Assert.AreEqual(0, villager.GetComponentsInChildren<Collider>(true).Length, villagerName + " must stay collider-free (no movement block, no E-raycast change).");
                Assert.IsNull(villager.GetComponentInChildren<MonoBehaviour>(true), villagerName + " is static decor only (no scripts).");
                Assert.AreEqual(0f, villager.position.y, 0.01f, villagerName + " feet rest on the floor.");
                Assert.AreEqual(yaw, Mathf.Round(villager.eulerAngles.y), 0.5f, villagerName + " faces the customer side of its stall.");

                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, forward);
                Vector3 delta = anchor - villager.position;
                delta.y = 0f;
                Assert.AreEqual(ExpectedMerchantBackOffset, Vector3.Dot(delta, forward), 0.03f, villagerName + " stands directly behind its station, clear of the wall.");
                Assert.AreEqual(0f, Vector3.Dot(delta, right), 0.02f, villagerName + " is centred on its station.");

                Bounds bounds = ComputeBounds(villager);
                Assert.LessOrEqual(bounds.max.z, WallInnerZ + 0.01f, villagerName + " stays out of the wall.");
                Assert.GreaterOrEqual(bounds.min.z, -(WallInnerZ + 0.01f), villagerName + " stays out of the wall.");
                Assert.AreEqual(1.8f, bounds.size.y, 0.03f, villagerName + " is 1.8 m tall.");
            }

            // ---- Castle guard at the King's castle gate (tax payment point) ----
            Transform guard = root.transform.Find("Villager_CastleGuard");
            Assert.IsNotNull(guard, "Villager_CastleGuard missing from Villagers.");
            Assert.AreEqual(0f, guard.position.y, 0.01f, "Guard feet rest on the floor.");
            Assert.AreEqual(2.2f, guard.position.x, 0.01f, "Guard stands in front of the right gate pier.");
            Assert.AreEqual(43.2f, guard.position.z, 0.01f, "Guard stands in front of the castle gate.");
            Assert.AreEqual(180f, Mathf.Round(guard.eulerAngles.y), 0.5f, "Guard faces the yard.");
            Assert.GreaterOrEqual(guard.GetComponentsInChildren<Renderer>(true).Length, 30, "Guard uses the NPC_CastleGuard prefab (model + helm/spear/shield/tabard).");
            Assert.IsNull(guard.GetComponent<Collider>(), "Guard root is decoration; only the TaxStation child has a collider.");
            Assert.IsNull(guard.GetComponent<MonoBehaviour>(), "Guard root carries no scripts; only the TaxStation child has EconomyStationView.");
            MonoBehaviour[] guardScripts = guard.GetComponentsInChildren<MonoBehaviour>(true);
            Assert.AreEqual(1, guardScripts.Length, "Only the TaxStation child carries a script.");
            Assert.IsInstanceOf<EconomyStationView>(guardScripts[0]);

            Transform taxStation = guard.Find("TaxStation");
            Assert.IsNotNull(taxStation, "Villager_CastleGuard must carry a TaxStation child for E-interaction.");
            BoxCollider box = taxStation.GetComponent<BoxCollider>();
            Assert.IsNotNull(box, "TaxStation needs a BoxCollider for the E-raycast.");
            Assert.Greater(box.size.y, 1.4f, "TaxStation collider covers the guard body.");
            EconomyStationView view = taxStation.GetComponent<EconomyStationView>();
            Assert.IsNotNull(view, "TaxStation needs EconomyStationView.");
            Assert.AreEqual(EconomyStationKind.TaxCollector, view.Kind, "Tax payment happens at the castle guard.");

            // The old tax stall is gone: a single, unambiguous payment point.
            Assert.IsNull(GameObject.Find("Economy/Stations/Station_TaxCollector"), "Old Station_TaxCollector stall must be removed (tax moved to the castle guard).");
        }

        private static Bounds ComputeBounds(Transform root)
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }
    }
}
