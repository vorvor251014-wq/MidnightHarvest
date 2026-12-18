using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    /// <summary>
    /// Scene guards for the King's castle + chessboard farm pass in Coop_Test:
    /// - Castle_Front (Dr.animal prefab) stands on the far side of the meadow facing the yard,
    ///   with a walk-through gate passage and solid piers/towers/walls;
    /// - tax payment lives on the castle guard (checked in VillagerNpcSceneTests/EconomySceneTests);
    /// - Farm/Plots/Plot_0..23 = free Field 1 (24 squares, 4x6); Farm/Fields/Field_2..11 = 10
    ///   locked 4x4 fields (16 lightweight squares + one cover each): alternating light/dark soil, a wooden
    ///   frame and an (inactive by default) LockOverlay, while names, transforms, BoxColliders and
    ///   FarmPlotView components stay untouched.
    /// </summary>
    public class CastleSceneTests
    {
        [UnityTest]
        public IEnumerator Scene_HasCastleFront_OnFarSideOfMeadow_WithOpenGatePassage()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameObject castle = GameObject.Find("Castle_Front");
            Assert.IsNotNull(castle, "Castle_Front missing from Coop_Test (run ChromaDemo/Coop/Rebuild Coop_Test Scene).");
            Assert.AreEqual(0f, castle.transform.position.x, 0.01f);
            Assert.AreEqual(0f, castle.transform.position.y, 0.01f);
            Assert.AreEqual(45f, castle.transform.position.z, 0.01f, "Castle stands on the far side of the meadow.");
            Assert.AreEqual(180f, Mathf.Round(castle.transform.eulerAngles.y), 0.5f, "Castle front faces the yard (-Z).");

            Renderer[] renderers = castle.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(renderers.Length, 50, "Castle_Front is the assembled facade (gate + towers + walls).");
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            Assert.Greater(bounds.size.x, 26f, "Castle facade is ~27.4 m wide.");
            Assert.Greater(bounds.max.y, 6.5f, "Castle towers rise ~7-8 m.");
            Assert.Greater(bounds.min.z, 41f, "Castle sits beyond the inner tree ring (z >= 41).");

            Collider[] colliders = castle.GetComponentsInChildren<Collider>(true);
            Assert.GreaterOrEqual(colliders.Length, 8, "Castle keeps its wall/tower/pier colliders.");

            // Gate passage: a walk-through gap on the castle axis x = 0 (no solid in the opening).
            Physics.SyncTransforms();
            bool blocked = Physics.Raycast(new Vector3(0f, 1.5f, 41.5f), Vector3.forward, out RaycastHit hit, 6.5f, ~0, QueryTriggerInteraction.Ignore);
            Assert.IsFalse(blocked, "Gate passage must stay open for walking (hit " + (blocked ? hit.collider.name : "-") + ").");
            // Piers beside the opening are solid.
            Assert.IsTrue(Physics.Raycast(new Vector3(2.2f, 1.5f, 42f), Vector3.forward, out _, 6f, ~0, QueryTriggerInteraction.Ignore), "Right gate pier blocks movement.");
            Assert.IsTrue(Physics.Raycast(new Vector3(-2.2f, 1.5f, 42f), Vector3.forward, out _, 6f, ~0, QueryTriggerInteraction.Ignore), "Left gate pier blocks movement.");

            // The old tax stall is gone; the guard stands in front of the right pier.
            Assert.IsNull(GameObject.Find("Economy/Stations/Station_TaxCollector"));
            GameObject guard = GameObject.Find("Villagers/Villager_CastleGuard");
            Assert.IsNotNull(guard);
            Assert.Less(guard.transform.position.z, bounds.min.z, "Guard waits in front of the castle gate (yard side).");
        }

        [UnityTest]
        public IEnumerator Scene_ApprovedFarmFields_ElevenFields_184Squares_WithArtAndFences()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;

            GameObject farmGo = GameObject.Find("Farm");
            Assert.IsNotNull(farmGo);
            Transform farm = farmGo.transform;
            // Approved layout (owner + Belon + Dr.animal): Farm/Field_0..Field_10 + Fence_Field0Enclosure.
            Assert.IsNotNull(farm.Find("Field_0"), "Farm/Field_0 missing.");
            Assert.IsNull(farm.Find("Plots"), "The old single Farm/Plots root is replaced by the 11 fields.");
            Assert.IsNull(farm.Find("Fields"), "The old Farm/Fields root is replaced by Field_0..Field_10.");
            Assert.IsNull(GameObject.Find("Fence_FarmEnclosure"), "The old yard fence is replaced by Fence_Field0Enclosure.");

            // ---- Field_0 (free 4x6 = 24 squares, centred at (-14, 0, -36)) ----
            Transform field0 = farm.Find("Field_0");
            Assert.Less(Vector3.Distance(new Vector3(-14f, 0f, -36f), field0.localPosition), 0.01f, "Field_0 sits at (-14, 0, -36).");
            Transform plots0 = field0.Find("Plots");
            Assert.IsNotNull(plots0, "Field_0/Plots missing.");
            Assert.AreEqual(24, plots0.childCount, "Field_0 holds 24 squares (6 columns x 4 rows).");

            var light0 = new bool[24];
            for (int i = 0; i < 24; i++)
            {
                Transform plot = plots0.Find("Plot_" + i);
                Assert.IsNotNull(plot, "Missing Farm/Field_0/Plots/Plot_" + i);
                FarmPlotView view = plot.GetComponent<FarmPlotView>();
                Assert.IsNotNull(view, "Plot_" + i + " keeps its FarmPlotView.");
                Assert.AreEqual(i, view.PlotIndex, "Field_0 global square indexes are 0..23 (row-major 6 wide).");
                BoxCollider box = plot.GetComponent<BoxCollider>();
                Assert.IsNotNull(box, "Plot_" + i + " keeps its BoxCollider.");
                Assert.AreEqual(1.1f, box.size.x, 0.001f);
                Assert.AreEqual(1.1f, box.size.z, 0.001f);

                int col = i % 6;
                int row = i / 6;
                Vector3 expected = new Vector3((col - 2.5f) * 1.9f, 0f, (row - 1.5f) * 2.1f);
                Assert.Less(Vector3.Distance(expected, plot.localPosition), 0.01f, "Field_0 Plot_" + i + " local cell position.");

                Material dry = ReadMaterial(view, "drySoilMaterial");
                Material wet = ReadMaterial(view, "wetSoilMaterial");
                Assert.IsNotNull(dry, "Plot_" + i + " drySoilMaterial missing.");
                Assert.IsNotNull(wet, "Plot_" + i + " wetSoilMaterial missing.");
                bool light = dry.name.Contains("CheckerLight");
                light0[i] = light;
                Assert.AreEqual(light, wet.name.Contains("CheckerLight") && wet.name.Contains("Wet"), "Wet checker variant matches dry for Plot_" + i + ".");

                Renderer soil = plot.Find("Soil")?.GetComponent<Renderer>();
                Assert.IsNotNull(soil, "Plot_" + i + " keeps its Soil renderer.");
                Assert.AreSame(dry, soil.sharedMaterial, "Soil starts with the checker dry material.");
                Renderer crop = plot.Find("Crop")?.GetComponent<Renderer>();
                Assert.IsNotNull(crop, "Plot_" + i + " keeps its Crop renderer.");
                Assert.IsFalse(crop.enabled, "Crops start hidden.");

                Transform checkerArt = plot.Find("CheckerArt");
                Assert.IsNotNull(checkerArt, "Plot_" + i + " must carry the lightweight CheckerArt (one wooden frame mesh).");
                Assert.Greater(checkerArt.GetComponentsInChildren<Renderer>(true).Length, 0, "CheckerArt has a frame renderer.");
                Assert.AreEqual(0, checkerArt.GetComponentsInChildren<Collider>(true).Length, "CheckerArt is visual only.");
                Assert.IsNull(plot.Find("LockOverlay"), "Field_0 is free: no LockOverlay on its squares.");
            }

            AssertCheckerAlternates(light0, 6, 4, "Field_0");
            int lightCount0 = 0;
            for (int i = 0; i < light0.Length; i++) if (light0[i]) lightCount0++;
            Assert.AreEqual(12, lightCount0, "Field_0 has 12 light and 12 dark checker squares.");

            // ---- Fields 1..10 (locked 4x4 = 16 squares each; 1..5 at x=+64, 6..10 at x=-64) ----
            for (int field = 1; field <= 10; field++)
            {
                Transform fieldRoot = farm.Find("Field_" + field);
                Assert.IsNotNull(fieldRoot, "Missing Farm/Field_" + field);
                float fx = field <= 5 ? 64f : -64f;
                int rowIdx = field <= 5 ? field - 1 : field - 6;
                Vector3 expectedCenter = new Vector3(fx, 0f, -32f + rowIdx * 16f);
                Assert.Less(Vector3.Distance(expectedCenter, fieldRoot.localPosition), 0.01f, "Field_" + field + " centre.");

                Transform plots = fieldRoot.Find("Plots");
                Assert.IsNotNull(plots, "Field_" + field + "/Plots missing.");
                Assert.AreEqual(16, plots.childCount, "Field_" + field + " holds 16 squares (4x4).");

                var light = new bool[16];
                int signs = 0;
                for (int local = 0; local < 16; local++)
                {
                    Transform plot = plots.Find("Plot_" + local);
                    Assert.IsNotNull(plot, "Missing Farm/Field_" + field + "/Plots/Plot_" + local);
                    int global = 24 + (field - 1) * 16 + local;
                    FarmPlotView view = plot.GetComponent<FarmPlotView>();
                    Assert.IsNotNull(view, "Field_" + field + " Plot_" + local + " keeps its FarmPlotView.");
                    Assert.AreEqual(global, view.PlotIndex, "Global square index for Field_" + field + " Plot_" + local + ".");
                    BoxCollider box = plot.GetComponent<BoxCollider>();
                    Assert.IsNotNull(box, "Field_" + field + " Plot_" + local + " keeps its BoxCollider.");
                    Assert.AreEqual(1.1f, box.size.x, 0.001f);
                    Assert.AreEqual(1.1f, box.size.z, 0.001f);

                    int col = local % 4;
                    int row = local / 4;
                    Vector3 expected = new Vector3((col - 1.5f) * 1.9f, 0f, (row - 1.5f) * 2.1f);
                    Assert.Less(Vector3.Distance(expected, plot.localPosition), 0.01f, "Field_" + field + " Plot_" + local + " local cell position.");

                    Material dry = ReadMaterial(view, "drySoilMaterial");
                    Material wet = ReadMaterial(view, "wetSoilMaterial");
                    Assert.IsNotNull(dry);
                    Assert.IsNotNull(wet);
                    light[local] = dry.name.Contains("CheckerLight");
                    Assert.AreEqual(light[local], wet.name.Contains("CheckerLight") && wet.name.Contains("Wet"), "Wet checker variant for Field_" + field + " Plot_" + local + ".");
                    Renderer soil = plot.Find("Soil")?.GetComponent<Renderer>();
                    Assert.IsNotNull(soil);
                    Assert.AreSame(dry, soil.sharedMaterial);
                    Renderer crop = plot.Find("Crop")?.GetComponent<Renderer>();
                    Assert.IsNotNull(crop);
                    Assert.IsFalse(crop.enabled, "Crops start hidden.");

                    Transform checkerArt = plot.Find("CheckerArt");
                    Assert.IsNotNull(checkerArt, "Field_" + field + " Plot_" + local + " needs lightweight CheckerArt.");
                    Assert.AreEqual(0, checkerArt.GetComponentsInChildren<Collider>(true).Length, "CheckerArt is visual only.");

                    Transform overlay = plot.Find("LockOverlay");
                    Assert.IsNotNull(overlay, "Locked field square needs its LockOverlay (moss slab).");
                    Assert.IsFalse(overlay.gameObject.activeSelf, "LockOverlay starts inactive in the scene; FarmPlotView enables it while the field is locked.");
                    Assert.AreEqual(0, overlay.GetComponentsInChildren<Collider>(true).Length, "LockOverlay is visual only.");
                    if (overlay.Find("FieldLockSign") != null) signs++;
                }

                AssertCheckerAlternates(light, 4, 4, "Field_" + field);
                int lightCount = 0;
                for (int i = 0; i < light.Length; i++) if (light[i]) lightCount++;
                Assert.AreEqual(8, lightCount, "Field_" + field + " has 8 light and 8 dark checker squares.");
                Assert.AreEqual(1, signs, "Field_" + field + " carries exactly one FieldLockSign (under its anchor cell's LockOverlay).");
                Assert.IsNotNull(plots.Find("Plot_0").Find("LockOverlay").Find("FieldLockSign"), "FieldLockSign lives under Plot_0's LockOverlay.");
            }

            // ---- Fence for Field_0 (East gate, origin = Field_0 centre) ----
            GameObject fence = GameObject.Find("Fence_Field0Enclosure");
            Assert.IsNotNull(fence, "Fence_Field0Enclosure missing from Coop_Test.");
            Assert.Less(Vector3.Distance(new Vector3(-14f, 0f, -36f), fence.transform.position), 0.01f, "Fence_Field0Enclosure sits at the Field_0 centre.");
            Assert.Greater(fence.GetComponentsInChildren<Collider>(true).Length, 20, "Fence keeps its post/rail/gate colliders.");

            // No stray tax stall art remains under the economy stations.
            Assert.AreEqual(2, GameObject.Find("Economy/Stations").transform.childCount, "Economy station row keeps SeedShop + RiceBuyer only.");
        }

        private static void AssertCheckerAlternates(bool[] light, int cols, int rows, string label)
        {
            Assert.AreEqual(cols * rows, light.Length);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int i = r * cols + c;
                    if (c + 1 < cols) Assert.AreNotEqual(light[i], light[r * cols + c + 1], label + " checker alternates horizontally at row " + r + " col " + c);
                    if (r + 1 < rows) Assert.AreNotEqual(light[i], light[(r + 1) * cols + c], label + " checker alternates vertically at row " + r + " col " + c);
                }
            }
        }
        private static Material ReadMaterial(FarmPlotView view, string fieldName)
        {
            System.Reflection.FieldInfo field = typeof(FarmPlotView).GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            Assert.IsNotNull(field, "FarmPlotView." + fieldName + " field missing.");
            return field.GetValue(view) as Material;
        }
    }
}

