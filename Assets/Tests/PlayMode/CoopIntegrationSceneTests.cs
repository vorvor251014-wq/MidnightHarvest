using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Scene-level checks for the systems integrated into Coop_Test after Mode A ended:
    /// Plan 8 CraftingTable, Plan 9 SaveManager on NetworkManager, and the barn/fence art pass.
    /// </summary>
    public class CoopIntegrationSceneTests
    {
        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static Collider[] EnabledColliders(GameObject root)
        {
            Collider[] all = root.GetComponentsInChildren<Collider>(false);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].enabled && !all[i].isTrigger)
                {
                    count++;
                }
            }

            var result = new Collider[count];
            int index = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].enabled && !all[i].isTrigger)
                {
                    result[index++] = all[i];
                }
            }

            return result;
        }

        private static Bounds UnionBounds(Collider[] colliders)
        {
            Assert.Greater(colliders.Length, 0, "Expected at least one enabled solid collider.");
            Bounds bounds = colliders[0].bounds;
            for (int i = 1; i < colliders.Length; i++)
            {
                bounds.Encapsulate(colliders[i].bounds);
            }

            return bounds;
        }

        private static bool Overlaps(Bounds a, Bounds b)
        {
            // Shrink slightly so touching faces are not reported as an overlap.
            a.Expand(-0.04f);
            b.Expand(-0.04f);
            return a.Intersects(b);
        }

        private static void AssertNoOverlap(string what, GameObject a, GameObject b)
        {
            Collider[] ca = EnabledColliders(a);
            Collider[] cb = EnabledColliders(b);
            foreach (Collider x in ca)
            {
                foreach (Collider y in cb)
                {
                    Assert.IsFalse(Overlaps(x.bounds, y.bounds),
                        what + ": " + a.name + "/" + x.name + " overlaps " + b.name + "/" + y.name);
                }
            }
        }

        [UnityTest]
        public IEnumerator Scene_HasCraftingTable_AtRecommendedSpot_WithInteractComponents()
        {
            yield return LoadCoopScene();

            GameObject table = GameObject.Find("CraftingTable");
            Assert.IsNotNull(table, "CraftingTable (Resources/Crafting/CraftingTable.prefab) is missing from Coop_Test.");
            Assert.AreSame(table.transform, table.transform.root, "CraftingTable must be a standalone scene object (not under NetworkManager).");
            Assert.LessOrEqual((table.transform.position - new Vector3(8f, 0f, 3f)).magnitude, 0.001f, "CraftingTable must sit at (8, 0, 3).");
            Assert.AreEqual(0f, Mathf.Abs(Mathf.DeltaAngle(90f, table.transform.eulerAngles.y)), 0.01f, "CraftingTable yaw must be 90.");

            CraftingTableView view = table.GetComponent<CraftingTableView>();
            Assert.IsNotNull(view, "CraftingTable needs CraftingTableView.");
            Assert.AreEqual("workbench", view.StationId);
            CraftingStationController controller = table.GetComponent<CraftingStationController>();
            Assert.IsNotNull(controller, "CraftingTable needs CraftingStationController.");
            Assert.AreEqual(CraftRules.InteractRange, controller.InteractRange, 0.001f);
            BoxCollider box = table.GetComponent<BoxCollider>();
            Assert.IsNotNull(box, "CraftingTable needs a root BoxCollider for the E raycast.");
            Assert.IsTrue(box.enabled);
            Assert.IsFalse(box.isTrigger);
            Assert.IsNotNull(table.transform.Find("CraftingHud"), "CraftingTable prefab must carry its CraftingHud child.");
            Assert.IsNotNull(table.GetComponentInChildren<CraftingHud>(true));
            Assert.IsNotNull(table.transform.Find("Body"), "CraftingTable prefab must carry its Body visual child.");

            Assert.AreEqual(1, Object.FindObjectsByType<CraftingStationController>(FindObjectsSortMode.None).Length,
                "Coop_Test must contain exactly one workbench.");
        }

        [UnityTest]
        public IEnumerator Scene_HasSaveManager_OnNetworkManager()
        {
            yield return LoadCoopScene();

            GameObject nmGo = GameObject.Find("NetworkManager");
            Assert.IsNotNull(nmGo);
            NetworkManager nm = nmGo.GetComponent<NetworkManager>();
            Assert.IsNotNull(nm);
            SaveManager save = nmGo.GetComponent<SaveManager>();
            Assert.IsNotNull(save, "SaveManager (\"Save Manager\") is missing from NetworkManager in Coop_Test.");
            Assert.IsTrue(save.enabled, "SaveManager on NetworkManager must be enabled.");
            Assert.AreSame(nm, save.BoundNetworkManager, "SaveManager must be bound to the scene NetworkManager.");
            // NGO moves each loaded NetworkManager to DontDestroyOnLoad, so earlier tests in the same
            // PlayMode session can leave other managers resident; check this manager's own components.
            SaveManager[] onManager = nmGo.GetComponents<SaveManager>();
            Assert.AreEqual(1, onManager.Length, "NetworkManager must carry exactly one SaveManager component.");
            Assert.AreSame(save, onManager[0]);
        }

        [UnityTest]
        public IEnumerator Scene_HasBarnAndFence_WithoutOverlappingProtectedObjectsOrSpawns()
        {
            yield return LoadCoopScene();
            Physics.SyncTransforms();

            GameObject barn = GameObject.Find("Barn_01");
            Assert.IsNotNull(barn, "Barn_01 missing from Coop_Test.");
            Assert.LessOrEqual((barn.transform.position - new Vector3(-5.2f, 0f, 3.6f)).magnitude, 0.001f, "Barn_01 must sit at the agreed home-zone spot (the prefab carries the 2 mm z-fight lift itself).");
            Assert.AreEqual(0f, Mathf.Abs(Mathf.DeltaAngle(0f, barn.transform.eulerAngles.y)), 0.01f, "Barn_01 yaw must be 0.");

            GameObject fence = GameObject.Find("Fence_Field0Enclosure");
            Assert.IsNotNull(fence, "Fence_Field0Enclosure missing from Coop_Test.");
            Assert.LessOrEqual((fence.transform.position - new Vector3(-14f, 0f, -36f)).magnitude, 0.01f, "Fence_Field0Enclosure must sit at the Field_0 centre (-14, 0, -36).");
            Assert.AreEqual(0f, Mathf.Abs(Mathf.DeltaAngle(0f, fence.transform.eulerAngles.y)), 0.01f, "Fence_Field0Enclosure yaw must be 0.");

            Bounds barnBounds = UnionBounds(EnabledColliders(barn));
            Assert.LessOrEqual(barnBounds.max.y, 4.0f, "Barn_01 must fit under the 4.0 m room ceiling.");
            Assert.LessOrEqual(barnBounds.max.x, 10f);
            Assert.LessOrEqual(barnBounds.max.z, 10f);
            Assert.GreaterOrEqual(barnBounds.min.x, -10f);
            Assert.GreaterOrEqual(barnBounds.min.z, -10f);

            // Approved 11-field layout: Farm/Field_0..Field_10/Plots/Plot_*.
            // Field_0 (free, 4x6 = 24 squares) is enclosed by Fence_Field0Enclosure.
            Transform farmRoot = GameObject.Find("Farm")?.transform;
            Assert.IsNotNull(farmRoot, "Farm root missing.");
            Transform field0 = farmRoot.Find("Field_0/Plots");
            Assert.IsNotNull(field0, "Farm/Field_0/Plots missing.");
            Assert.AreEqual(24, field0.childCount, "Field_0 holds 24 squares (6x4).");
            for (int i = 0; i < 24; i++)
            {
                Transform plot = field0.Find("Plot_" + i);
                Assert.IsNotNull(plot, "Missing Farm/Field_0/Plots/Plot_" + i);
                Assert.IsNotNull(plot.GetComponent<BoxCollider>(), "Field_0 Plot_" + i + " must keep its BoxCollider.");
                AssertNoOverlap("Barn vs plot", barn, plot.gameObject);
                AssertNoOverlap("Fence vs plot", fence, plot.gameObject);
            }

            for (int field = 1; field <= 10; field++)
            {
                Transform plots = farmRoot.Find("Field_" + field + "/Plots");
                Assert.IsNotNull(plots, "Farm/Field_" + field + "/Plots is missing.");
                Assert.AreEqual(16, plots.childCount, "Field_" + field + " must hold 16 squares (4x4).");
                for (int i = 0; i < 16; i++)
                {
                    Transform plot = plots.Find("Plot_" + i);
                    Assert.IsNotNull(plot, "Missing Farm/Field_" + field + "/Plots/Plot_" + i);
                    Assert.IsNotNull(plot.GetComponent<BoxCollider>(), "Field_" + field + " Plot_" + i + " must have a BoxCollider.");
                    AssertNoOverlap("Barn vs square", barn, plot.gameObject);
                }
            }
            foreach (string stationPath in new[]
                     {
                         "Economy/Stations/Station_SeedShop",
                         "Economy/Stations/Station_RiceBuyer",
                         "ItemShop/Stations/Station_ManaPotion",
                         "ItemShop/Stations/Station_WaterSprayer",
                         "ItemShop/Stations/Station_StormStaff",
                         "ItemShop/Stations/Station_ManaRootRing",
                         "ItemShop/Stations/Station_BagUpgrade",
                     })
            {
                GameObject station = GameObject.Find(stationPath);
                Assert.IsNotNull(station, "Missing " + stationPath);
                AssertNoOverlap("Barn vs station", barn, station);
                AssertNoOverlap("Fence vs station", fence, station);
            }

            GameObject table = GameObject.Find("CraftingTable");
            Assert.IsNotNull(table);
            AssertNoOverlap("Barn vs crafting table", barn, table);
            AssertNoOverlap("Fence vs crafting table", fence, table);

            // Active greybox decor must not poke into the new art.
            foreach (Transform child in GameObject.Find("Environment/Pillars").transform)
            {
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }

                AssertNoOverlap("Barn vs pillar", barn, child.gameObject);
                AssertNoOverlap("Fence vs pillar", fence, child.gameObject);
            }

            foreach (Transform child in GameObject.Find("Environment/Props").transform)
            {
                if (!child.gameObject.activeSelf)
                {
                    continue;
                }

                AssertNoOverlap("Barn vs prop", barn, child.gameObject);
                AssertNoOverlap("Fence vs prop", fence, child.gameObject);
            }

            // Player spawn slots (PlayerSlots) must stay clear of the barn, fence and workbench.
            for (int i = 0; i < 4; i++)
            {
                Vector3 pos = PlayerSlots.SpawnPosition(i);
                Collider[] hits = Physics.OverlapCapsule(pos + new Vector3(0f, 0.4f, 0f), pos + new Vector3(0f, 1.5f, 0f), 0.35f, ~0, QueryTriggerInteraction.Ignore);
                foreach (Collider hit in hits)
                {
                    Transform root = hit.transform.root;
                    Assert.IsTrue(root.name == "Environment", "Spawn slot " + i + " is blocked by " + root.name + "/" + hit.name + ".");
                }
            }
        }
    }
}


