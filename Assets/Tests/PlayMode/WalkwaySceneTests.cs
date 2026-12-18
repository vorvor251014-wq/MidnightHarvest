using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using System.Collections;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Scenario art guards for the owner request "เพิ่มทางเดินไปปราสาทกับร้านค้า เอาพุ่มไม้ที่ขวางทางเดินออก":
    ///  - Outdoor_Walkways prefab (Dr.animal's WalkwayArtBuilder) is instantiated under the Outdoor
    ///    root at the origin, has visible path meshes and NO colliders (it never blocks movement);
    ///  - the hedge bushes that blocked the northern (castle) and southern (village / shops)
    ///    openings are removed from Outdoor_TreeRing (Bush_10/11/12 and Bush_32/33/34);
    ///  - a character-sized capsule (radius 0.33 m, chest height) can walk from the yard centre to
    ///    the castle gate + guard, every shop front, the village / rice buyer and all 11 farm
    ///    fields (Field_0 behind its East fence gate, Fields 1..10 at x = ±64).
    /// </summary>
    public class WalkwaySceneTests
    {
        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator OutdoorWalkways_Installed_BushesOpened_AndAllRoutesWalkable()
        {
            yield return LoadCoopScene();
            Physics.SyncTransforms();

            GameObject outdoor = GameObject.Find("Outdoor");
            Assert.IsNotNull(outdoor, "Outdoor root missing from Coop_Test.");
            Transform walkways = outdoor.transform.Find("Outdoor_Walkways");
            Assert.IsNotNull(walkways, "Outdoor/Outdoor_Walkways prefab instance is missing (integrate via CoopTestSceneBuilder OutdoorPrefabs).");
            Assert.Less(walkways.localPosition.magnitude, 0.01f, "Outdoor_Walkways sits at the Outdoor root origin (world coords).");
            Assert.Greater(walkways.GetComponentsInChildren<Renderer>(true).Length, 10, "Outdoor_Walkways brings the path stone/curb/glow meshes.");
            Assert.AreEqual(0, walkways.GetComponentsInChildren<Collider>(true).Length, "Walkway art has no colliders (never blocks the player).");

            foreach (string group in new[]
                     {
                         "Plaza_Hub", "Path_Yard_to_CastleGate", "Path_ShopLane_ItemShop", "Path_Plaza_to_FarmPath",
                         "Path_Branch_SeedShop", "Path_FarmPath_to_Village",
                     })
            {
                Assert.IsNotNull(walkways.Find(group), "Walkway group missing: " + group);
            }

            // Hedge bushes opened for the castle / village openings.
            Transform bushes = outdoor.transform.Find("Outdoor_TreeRing/Bushes");
            Assert.IsNotNull(bushes, "Outdoor_TreeRing/Bushes missing.");
            foreach (string removed in new[] { "Bush_10", "Bush_11", "Bush_12", "Bush_32", "Bush_33", "Bush_34" })
            {
                Assert.IsNull(bushes.Find(removed), removed + " still blocks the pathway opening (should be removed from Outdoor_TreeRing).");
            }
            Assert.GreaterOrEqual(bushes.childCount, 30, "The rest of the hedge ring is kept.");

            // Capsule walkability (BFS over a 0.5 m grid) from the yard centre.
            var targets = new List<KeyValuePair<string, Vector2>>
            {
                new KeyValuePair<string, Vector2>("YardCenter", new Vector2(0f, 0f)),
                new KeyValuePair<string, Vector2>("CastleGateInside", new Vector2(0f, 43.2f)),
                new KeyValuePair<string, Vector2>("CastleGuardFront", new Vector2(0.3f, 41.8f)),
                new KeyValuePair<string, Vector2>("ItemShopFront_ManaPotion", new Vector2(-6.8f, 7.3f)),
                new KeyValuePair<string, Vector2>("ItemShopFront_BagUpgrade", new Vector2(-1.2f, 7.3f)),
                new KeyValuePair<string, Vector2>("ShopLaneMid", new Vector2(-4f, 7.6f)),
                new KeyValuePair<string, Vector2>("SeedShopFront", new Vector2(-6.8f, -7.6f)),
                new KeyValuePair<string, Vector2>("RiceBuyerFront", new Vector2(0f, -44.6f)),
                new KeyValuePair<string, Vector2>("VillageLane", new Vector2(0f, -50f)),
                new KeyValuePair<string, Vector2>("Field0_EastGate", new Vector2(-7.5f, -36.0f)),
                new KeyValuePair<string, Vector2>("Field0_Center", new Vector2(-14f, -36f)),
            };
            for (int field = 0; field <= 10; field++)
            {
                float fx = field == 0 ? -14f : (field <= 5 ? 64f : -64f);
                float fz = field == 0 ? -36f : -32f + (field <= 5 ? field - 1 : field - 6) * 16f;
                targets.Add(new KeyValuePair<string, Vector2>("Field_" + field + "_Center", new Vector2(fx, fz)));
            }

            targets.Add(new KeyValuePair<string, Vector2>("EastApproach_Field1", new Vector2(56f, -32f)));
            targets.Add(new KeyValuePair<string, Vector2>("WestApproach_Field6", new Vector2(-56f, -32f)));

            List<string> unreachable;
            Dictionary<string, int> distances = ComputeReachableFromYard(0.5f, 0.33f, targets, out unreachable);
            Assert.IsEmpty(unreachable, "Unreachable on foot (capsule 0.33 m): " + string.Join(", ", unreachable));
            foreach (var kv in distances)
            {
                if (kv.Key == "YardCenter") continue;
                Assert.Greater(kv.Value, 0, kv.Key + " should be a positive walk distance from the yard centre.");
            }

            // Sanity: walk distances are in the expected ballpark (catches teleports / broken grids).
            Assert.That(distances["CastleGateInside"], Is.InRange(30f, 90f), "Castle gate walk distance from yard centre.");
            Assert.That(distances["RiceBuyerFront"], Is.InRange(30f, 90f), "Rice buyer / village walk distance.");
            Assert.That(distances["Field_0_Center"], Is.InRange(30f, 90f), "Field_0 walk distance (through its east gate).");
            Assert.That(distances["Field_1_Center"], Is.InRange(60f, 140f), "East Field_1 walk distance.");
            Assert.That(distances["Field_6_Center"], Is.InRange(60f, 140f), "West Field_6 walk distance.");
        }

        /// <summary>
        /// Grid BFS over the static colliders: a cell is walkable when a capsule from chest to
        /// head height (radius) does not overlap any non-trigger collider. Returns walked distance
        /// (metres) for each target that is reachable from the yard centre (0, 0).
        /// </summary>
        private static Dictionary<string, int> ComputeReachableFromYard(float step, float radius, List<KeyValuePair<string, Vector2>> targets, out List<string> unreachable)
        {
            unreachable = new List<string>();
            var result = new Dictionary<string, int>();
            const float xMin = -70f, xMax = 70f, zMin = -74f, zMax = 76f;
            int nx = Mathf.RoundToInt((xMax - xMin) / step) + 1;
            int nz = Mathf.RoundToInt((zMax - zMin) / step) + 1;
            var blocked = new bool[nx * nz];
            for (int iz = 0; iz < nz; iz++)
            {
                float z = zMin + iz * step;
                for (int ix = 0; ix < nx; ix++)
                {
                    float x = xMin + ix * step;
                    blocked[iz * nx + ix] = Physics.CheckCapsule(new Vector3(x, 0.52f, z), new Vector3(x, 1.35f, z), radius, ~0, QueryTriggerInteraction.Ignore);
                }
            }

            var dist = new int[nx * nz];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            int start = CellIndex(0f, 0f, xMin, zMin, step, nx, nz);
            if (start < 0 || blocked[start])
            {
                // Fall back to the nearest free cell around the yard centre.
                for (int r = 1; r <= 6 && start < 0; r++)
                {
                    foreach (var off in new[] { new Vector2(r * step, 0), new Vector2(-r * step, 0), new Vector2(0, r * step), new Vector2(0, -r * step) })
                    {
                        int c = CellIndex(off.x, off.y, xMin, zMin, step, nx, nz);
                        if (c >= 0 && !blocked[c]) { start = c; break; }
                    }
                }
            }

            Assert.GreaterOrEqual(start, 0, "The yard centre must be walkable.");
            var queue = new Queue<int>();
            dist[start] = 0;
            queue.Enqueue(start);
            int[] dx = { 1, -1, 0, 0 };
            int[] dz = { 0, 0, 1, -1 };
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                int cx = cur % nx;
                int cz = cur / nx;
                for (int k = 0; k < 4; k++)
                {
                    int ax = cx + dx[k];
                    int az = cz + dz[k];
                    if (ax < 0 || ax >= nx || az < 0 || az >= nz) continue;
                    int ni = az * nx + ax;
                    if (blocked[ni] || dist[ni] >= 0) continue;
                    dist[ni] = dist[cur] + 1;
                    queue.Enqueue(ni);
                }
            }

            foreach (var target in targets)
            {
                int idx = CellIndex(target.Value.x, target.Value.y, xMin, zMin, step, nx, nz);
                if (idx < 0 || blocked[idx] || dist[idx] < 0)
                {
                    unreachable.Add(target.Key + " (" + target.Value.x.ToString("F1") + ", " + target.Value.y.ToString("F1") + ")");
                }
                else
                {
                    result[target.Key] = Mathf.RoundToInt(dist[idx] * step);
                }
            }

            return result;
        }

        private static int CellIndex(float x, float z, float xMin, float zMin, float step, int nx, int nz)
        {
            int ix = Mathf.RoundToInt((x - xMin) / step);
            int iz = Mathf.RoundToInt((z - zMin) / step);
            if (ix < 0 || ix >= nx || iz < 0 || iz >= nz) return -1;
            return iz * nx + ix;
        }
    }
}
