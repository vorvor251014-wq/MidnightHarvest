using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Outdoor walkways for Coop_Test (Midnight Harvest): stone-slab paths with a dark curb and small
    /// warm glowing studs (readable day and night, slightly above the grass, no colliders).
    ///
    ///   Assets/Art/Environment/Outdoor/Outdoor_Walkways.prefab  (root at origin, world coordinates)
    ///     Plaza_Hub                 small flagstone plaza in the yard centre (3.2, 1.4)
    ///     Path_Yard_to_CastleGate   yard hub -> north through the bush-ring opening -> between the
    ///                               two trees at z~33 -> castle gate (Castle_Front opening x -1.4..1.4, z 43.5)
    ///     Path_ShopLane_ItemShop    lane in front of the 5 ItemShop stalls (z 7.75, x -8.35..0.9)
    ///     Path_Plaza_to_FarmPath    hub -> joins the existing Prop_PathStone line near (-2.5,-2.9)
    ///     Path_Branch_SeedShop      branch off the existing stone line -> SeedShop front (-6.8,-7.9)
    ///     Path_FarmPath_to_Village  south around the farm fence, through the tree gap, to the
    ///                               village market / RiceBuyer (0,-44.5)
    /// Materials under Assets/Materials/Walkway/, meshes under Assets/Art/Environment/Walkway/Meshes.
    /// Dr.animal does not edit Coop_Test.unity: Cindy adds the prefab at (0,0,0) under "Outdoor".
    /// The matching bush-ring openings are cut in OutdoorHomesteadBuilder.BuildTreeRing (skip set).
    /// </summary>
    public static class WalkwayArtBuilder
    {
        public const string OutDir = "Assets/Art/Environment/Outdoor";
        public const string WorkDir = "Assets/Art/Environment/Walkway";
        public const string MeshDir = WorkDir + "/Meshes";
        public const string MatsDir = "Assets/Materials/Walkway";
        public const string PrefabPath = OutDir + "/Outdoor_Walkways.prefab";

        private const float BottomY = 0.004f;
        private const float SlabTopY = 0.058f;
        private const float CurbBottomY = 0.004f;
        private const float CurbHeight = 0.075f;
        private const float CurbWidth = 0.12f;

        private struct Rng
        {
            private uint _s;
            public Rng(uint seed) { _s = seed == 0u ? 1u : seed; }
            public float Next()
            {
                _s = _s * 1664525u + 1013904223u;
                return ((_s >> 8) & 0xFFFFFFu) / 16777216f;
            }
            public float Range(float a, float b) { return a + (b - a) * Next(); }
        }

        private class Buckets
        {
            public readonly List<Vector3> light = new List<Vector3>();
            public readonly List<Vector3> dark = new List<Vector3>();
            public readonly List<Vector3> curb = new List<Vector3>();
            public readonly List<Vector3> glow = new List<Vector3>();
        }

        private class WalkMats
        {
            public Material light, dark, curb, glow;
        }

        // ------------------------------------------------------------------ materials

        private static Material Mat(string name, Color baseColor, float smoothness, Color? emission = null)
        {
            string path = MatsDir + "/" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static WalkMats EnsureMaterials()
        {
            Directory.CreateDirectory(MatsDir);
            AssetDatabase.Refresh();
            return new WalkMats
            {
                light = Mat("M_Walk_StoneLight", new Color(0.50f, 0.48f, 0.44f), 0.08f),
                dark = Mat("M_Walk_StoneDark", new Color(0.34f, 0.33f, 0.31f), 0.07f),
                curb = Mat("M_Walk_Curb", new Color(0.17f, 0.17f, 0.18f), 0.06f),
                glow = Mat("M_Walk_Glow", new Color(1.0f, 0.82f, 0.45f), 0.25f, new Color(1.7f, 1.1f, 0.42f)),
            };
        }

        // ------------------------------------------------------------------ geometry

        private static void AddTri(List<Vector3> v, Vector3 a, Vector3 b, Vector3 c)
        {
            v.Add(a); v.Add(b); v.Add(c);
            v.Add(a); v.Add(c); v.Add(b);
        }

        private static void AddQuad(List<Vector3> v, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            AddTri(v, a, b, c);
            AddTri(v, a, c, d);
        }

        private static Vector3 RotY(Vector3 p, float yawDeg, Vector3 origin)
        {
            float r = yawDeg * Mathf.Deg2Rad;
            float cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            return origin + new Vector3(p.x * cs + p.z * sn, p.y, -p.x * sn + p.z * cs);
        }

        // Open box (top + 4 sides, no bottom): bottom at center.y - size.y/2.
        private static void AddOpenBox(List<Vector3> tris, Vector3 center, Vector3 size, float yawDeg)
        {
            float hx = size.x * 0.5f, hy = size.y * 0.5f, hz = size.z * 0.5f;
            Vector3 tl = RotY(new Vector3(-hx, hy, -hz), yawDeg, center);
            Vector3 tr = RotY(new Vector3(hx, hy, -hz), yawDeg, center);
            Vector3 br = RotY(new Vector3(hx, hy, hz), yawDeg, center);
            Vector3 bl = RotY(new Vector3(-hx, hy, hz), yawDeg, center);
            Vector3 dl = RotY(new Vector3(-hx, -hy, -hz), yawDeg, center);
            Vector3 dr = RotY(new Vector3(hx, -hy, -hz), yawDeg, center);
            Vector3 er = RotY(new Vector3(hx, -hy, hz), yawDeg, center);
            Vector3 el = RotY(new Vector3(-hx, -hy, hz), yawDeg, center);
            AddQuad(tris, tl, tr, br, bl); // top
            AddQuad(tris, tl, bl, el, dl); // -Z side
            AddQuad(tris, tr, dr, er, br); // +Z side
            AddQuad(tris, tl, dl, dr, tr); // -X side
            AddQuad(tris, bl, br, er, el); // +X side
        }

        // Irregular flagstone slab: a thin faceted prism (top fan + side walls), bottom hidden below ground.
        private static void AddSlab(List<Vector3> tris, Vector3 centerXZ, float rx, float rz, int sides, float yawDeg, Rng rng)
        {
            var top = new Vector3[sides];
            var bot = new Vector3[sides];
            Vector3 topCenter = new Vector3(centerXZ.x, SlabTopY, centerXZ.z);
            Vector3 botCenter = new Vector3(centerXZ.x, BottomY, centerXZ.z);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                float jr = 1f + (rng.Next() - 0.5f) * 0.20f;
                Vector3 local = new Vector3(Mathf.Cos(a) * rx * jr, 0f, Mathf.Sin(a) * rz * jr);
                top[i] = RotY(local + new Vector3(0f, SlabTopY, 0f), yawDeg, centerXZ);
                bot[i] = RotY(local + new Vector3(0f, BottomY, 0f), yawDeg, centerXZ);
            }
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                AddTri(tris, topCenter, top[i], top[j]);
                AddQuad(tris, top[i], top[j], bot[j], bot[i]);
            }
        }

        private static void AddCurb(List<Vector3> tris, Vector3 posXZ, float yawDeg, float len)
        {
            var c = new Vector3(posXZ.x, CurbBottomY + CurbHeight * 0.5f, posXZ.z);
            AddOpenBox(tris, c, new Vector3(CurbWidth, CurbHeight, len), yawDeg);
        }

        private static void AddStud(List<Vector3> tris, Vector3 posXZ, float yawDeg)
        {
            float y = CurbBottomY + CurbHeight + 0.015f;
            AddOpenBox(tris, new Vector3(posXZ.x, y, posXZ.z), new Vector3(0.11f, 0.03f, 0.11f), yawDeg + 45f);
        }

        // ------------------------------------------------------------------ path tracing

        private struct Sample { public float dist; public Vector3 pos; public Vector3 dir; }

        private static List<Sample> Resample(Vector3[] wp, float step)
        {
            var list = new List<Sample>();
            // cumulative lengths
            var cum = new float[wp.Length];
            for (int i = 1; i < wp.Length; i++) cum[i] = cum[i - 1] + Vector2.Distance(new Vector2(wp[i - 1].x, wp[i - 1].z), new Vector2(wp[i].x, wp[i].z));
            float total = cum[wp.Length - 1];
            int seg = 0;
            for (float d = 0f; d <= total + 0.001f; d += step)
            {
                while (seg < wp.Length - 2 && d > cum[seg + 1]) seg++;
                float segLen = Mathf.Max(0.0001f, cum[seg + 1] - cum[seg]);
                float t = Mathf.Clamp01((d - cum[seg]) / segLen);
                Vector3 a = wp[seg], b = wp[seg + 1];
                Vector3 pos = Vector3.Lerp(a, b, t);
                Vector2 dir2 = new Vector2(b.x - a.x, b.z - a.z).normalized;
                list.Add(new Sample { dist = d, pos = pos, dir = new Vector3(dir2.x, 0f, dir2.y) });
            }
            return list;
        }

        private static float YawOf(Vector3 dir)
        {
            return Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        }

        // One stone-slab lane. twoWide=false: single flagstone row (width = slab width).
        // twoWide=true : two staggered columns (total width ~ width), used for the castle avenue.
        private static void BuildLane(Buckets bk, Vector3[] wp, float width, bool twoWide, uint seed, float studEvery = 4.4f)
        {
            var rng = new Rng(seed);
            float slabLen = twoWide ? 0.60f : 0.56f;
            float step = slabLen + 0.05f;
            float halfWidth = twoWide ? (width * 0.5f) : (width * 0.5f);
            float curbOff = halfWidth + 0.075f;
            List<Sample> samples = Resample(wp, step);
            int idx = 0;
            foreach (Sample s in samples)
            {
                Vector3 dir = s.dir;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                float yaw = YawOf(dir);
                if (twoWide)
                {
                    float colOff = width * 0.235f;
                    for (int c = 0; c < 2; c++)
                    {
                        float side = c == 0 ? -1f : 1f;
                        Vector3 p = s.pos + right * (side * colOff + rng.Range(-0.025f, 0.025f));
                        float rx = width * 0.255f + rng.Range(-0.02f, 0.02f);
                        float rz = slabLen * 0.54f + rng.Range(-0.02f, 0.02f);
                        var tris = ((idx + c) % 2 == 0) ? bk.light : bk.dark;
                        AddSlab(tris, new Vector3(p.x, 0f, p.z), rx, rz, 8, yaw + rng.Range(-5f, 5f), rng);
                    }
                }
                else
                {
                    Vector3 p = s.pos + right * rng.Range(-0.035f, 0.035f);
                    float rx = width * 0.5f + rng.Range(-0.03f, 0.03f);
                    float rz = slabLen * 0.52f + rng.Range(-0.02f, 0.02f);
                    var tris = (idx % 2 == 0) ? bk.light : bk.dark;
                    AddSlab(tris, new Vector3(p.x, 0f, p.z), rx, rz, 8, yaw + rng.Range(-6f, 6f), rng);
                }
                idx++;
            }
            // curbs + glow studs along the lane
            float curbLen = 0.58f;
            List<Sample> curbSamples = Resample(wp, curbLen - 0.03f);
            float nextStud = 0.35f;
            foreach (Sample s in curbSamples)
            {
                Vector3 dir = s.dir;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                float yaw = YawOf(dir);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 cp = s.pos + right * (side * curbOff);
                    AddCurb(bk.curb, new Vector3(cp.x, 0f, cp.z), yaw + rng.Range(-2f, 2f), curbLen);
                    if (s.dist >= nextStud)
                    {
                        AddStud(bk.glow, new Vector3(cp.x, 0f, cp.z), yaw);
                    }
                }
                if (s.dist >= nextStud) nextStud += studEvery;
            }
        }

        // Small flagstone plaza at the yard hub.
        private static void BuildPlaza(Buckets bk, Vector3 center, float radius, uint seed)
        {
            var rng = new Rng(seed);
            Vector3 c = new Vector3(center.x, 0f, center.z);
            // inner medallion
            AddSlab(bk.light, c, radius * 0.40f, radius * 0.40f, 10, 12f, rng);
            AddOpenBox(bk.dark, new Vector3(c.x, SlabTopY + 0.011f, c.z), new Vector3(radius * 0.30f, 0.022f, radius * 0.30f), 45f);
            AddOpenBox(bk.glow, new Vector3(c.x, SlabTopY + 0.026f, c.z), new Vector3(0.16f, 0.028f, 0.16f), 45f);
            // ring of wedge slabs
            int ring = 11;
            for (int i = 0; i < ring; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / ring;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius * 0.70f);
                float yaw = -a * Mathf.Rad2Deg + 90f;
                var tris = (i % 2 == 0) ? bk.dark : bk.light;
                AddSlab(tris, p, radius * 0.25f, radius * 0.245f, 7, yaw + rng.Range(-5f, 5f), rng);
            }
            // inner + outer curb rings
            int curbN = 18;
            float curbR = radius * 0.985f;
            for (int i = 0; i < curbN; i++)
            {
                float a = i * Mathf.PI * 2f / curbN;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * curbR;
                float yaw = -a * Mathf.Rad2Deg + 90f;
                AddCurb(bk.curb, new Vector3(p.x, 0f, p.z), yaw, 2f * Mathf.PI * curbR / curbN - 0.02f);
            }
            // four glow studs on the curb ring (cardinals)
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                Vector3 p = c + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * curbR;
                AddStud(bk.glow, new Vector3(p.x, 0f, p.z), -a * Mathf.Rad2Deg + 90f);
            }
        }

        // ------------------------------------------------------------------ route layout

        // Shared with the preview map script / docs. (x, z) waypoints, y = 0.
        public static readonly Vector2[] WpPlazaToCastle =
        {
            new Vector2(3.2f, 2.8f), new Vector2(3.3f, 4.2f), new Vector2(3.4f, 5.6f), new Vector2(3.3f, 6.9f),
            new Vector2(2.3f, 7.45f), new Vector2(1.25f, 7.72f), new Vector2(0.68f, 8.8f), new Vector2(0.68f, 10.3f),
            new Vector2(0.75f, 12.2f), new Vector2(0.65f, 13.6f), new Vector2(0.15f, 14.9f), new Vector2(-0.25f, 16.2f),
            new Vector2(-0.3f, 17.6f), new Vector2(-0.05f, 19.5f), new Vector2(0.5f, 21.8f), new Vector2(0.75f, 24.0f),
            new Vector2(0.6f, 26.3f), new Vector2(0.1f, 28.6f), new Vector2(-0.8f, 30.5f), new Vector2(-1.9f, 32.2f),
            new Vector2(-2.2f, 33.6f), new Vector2(-2.15f, 35.6f), new Vector2(-1.55f, 37.8f), new Vector2(-0.8f, 39.8f),
            new Vector2(-0.25f, 41.5f), new Vector2(0.0f, 43.0f), new Vector2(0.0f, 44.8f),
        };
        public static readonly Vector2[] WpShopLane =
        {
            new Vector2(-8.35f, 7.75f), new Vector2(-4.0f, 7.75f), new Vector2(0.9f, 7.75f), new Vector2(1.25f, 7.72f),
        };
        public static readonly Vector2[] WpPlazaToFarmPath =
        {
            new Vector2(2.4f, 0.6f), new Vector2(1.75f, -0.4f), new Vector2(0.9f, -1.4f), new Vector2(-0.2f, -2.35f),
            new Vector2(-1.35f, -2.95f), new Vector2(-2.45f, -2.95f),
        };
        public static readonly Vector2[] WpBranchSeedShop =
        {
            new Vector2(-5.05f, -1.55f), new Vector2(-5.35f, -2.5f), new Vector2(-5.75f, -3.45f), new Vector2(-6.1f, -4.45f),
            new Vector2(-6.35f, -5.45f), new Vector2(-6.55f, -6.5f), new Vector2(-6.75f, -7.45f), new Vector2(-6.8f, -7.95f),
        };
        public static readonly Vector2[] WpVillage =
        {
            new Vector2(-2.6f, -3.3f), new Vector2(-2.9f, -4.6f), new Vector2(-2.9f, -6.0f), new Vector2(-2.9f, -7.6f),
            new Vector2(-2.9f, -9.2f), new Vector2(-2.9f, -10.8f), new Vector2(-3.0f, -12.2f), new Vector2(-3.25f, -13.6f),
            new Vector2(-3.42f, -15.0f), new Vector2(-3.43f, -16.4f), new Vector2(-3.42f, -17.8f), new Vector2(-3.3f, -19.2f),
            new Vector2(-3.05f, -20.8f), new Vector2(-2.8f, -22.5f), new Vector2(-2.65f, -24.2f), new Vector2(-2.55f, -26.0f),
            new Vector2(-2.5f, -27.8f), new Vector2(-2.4f, -29.6f), new Vector2(-2.3f, -31.6f), new Vector2(-2.15f, -33.8f),
            new Vector2(-2.0f, -36.0f), new Vector2(-1.75f, -38.2f), new Vector2(-1.4f, -40.2f), new Vector2(-1.2f, -41.6f),
            new Vector2(-1.15f, -42.8f), new Vector2(-0.78f, -43.5f), new Vector2(-0.35f, -44.0f), new Vector2(0.0f, -44.5f),
        };
        public static readonly Vector2[] WpVillageRoadToSEFields =
        {
            new Vector2(-2.25f, -31.9f), new Vector2(-0.4f, -32.5f), new Vector2(1.8f, -33.1f), new Vector2(4.2f, -33.7f),
            new Vector2(6.8f, -34.15f), new Vector2(9.2f, -34.75f), new Vector2(11.4f, -34.9f), new Vector2(14.0f, -34.9f),
            new Vector2(18.0f, -34.9f), new Vector2(22.0f, -34.9f), new Vector2(28.0f, -34.9f), new Vector2(34.0f, -34.9f),
            new Vector2(40.0f, -34.9f), new Vector2(46.0f, -34.9f), new Vector2(52.0f, -34.9f), new Vector2(57.4f, -34.9f),
        };
        public static readonly Vector2 PlazaCenter = new Vector2(3.2f, 1.4f);

        private static Vector3[] To3(Vector2[] v)
        {
            var r = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++) r[i] = new Vector3(v[i].x, 0f, v[i].y);
            return r;
        }

        // ------------------------------------------------------------------ prefab build

        private static Mesh SaveMesh(string name, List<Vector3> tris)
        {
            string path = MeshDir + "/" + name + ".asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh(); mesh.name = name; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();
            mesh.SetVertices(tris);
            int[] idx = new int[tris.Count];
            for (int i = 0; i < idx.Length; i++) idx[i] = i;
            mesh.SetTriangles(idx, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        private static void AddGroup(Transform root, string groupName, Buckets bk, WalkMats m)
        {
            var go = new GameObject(groupName);
            go.transform.SetParent(root, false);
            if (bk.light.Count > 0) AddMeshChild(go.transform, groupName + "_Light", bk.light, m.light);
            if (bk.dark.Count > 0) AddMeshChild(go.transform, groupName + "_Dark", bk.dark, m.dark);
            if (bk.curb.Count > 0) AddMeshChild(go.transform, groupName + "_Curb", bk.curb, m.curb);
            if (bk.glow.Count > 0) AddMeshChild(go.transform, groupName + "_Glow", bk.glow, m.glow);
        }

        private static void AddMeshChild(Transform parent, string name, List<Vector3> tris, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = SaveMesh(name, tris);
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        [MenuItem("ChromaDemo/Art/Walkway/Rebuild Outdoor Walkways Prefab")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(WorkDir);
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(MatsDir);
            Directory.CreateDirectory(OutDir);
            AssetDatabase.Refresh();
            WalkMats m = EnsureMaterials();

            var root = new GameObject("Outdoor_Walkways");
            Transform t = root.transform;

            var plaza = new Buckets();
            BuildPlaza(plaza, new Vector3(PlazaCenter.x, 0f, PlazaCenter.y), 1.35f, 0x51A2u);
            AddGroup(t, "Plaza_Hub", plaza, m);

            var castle = new Buckets();
            BuildLane(castle, To3(WpPlazaToCastle), 1.80f, true, 0xCA571Eu);
            AddGroup(t, "Path_Yard_to_CastleGate", castle, m);

            var shopLane = new Buckets();
            BuildLane(shopLane, To3(WpShopLane), 0.64f, false, 0x5409u, 3.6f);
            AddGroup(t, "Path_ShopLane_ItemShop", shopLane, m);

            var connector = new Buckets();
            BuildLane(connector, To3(WpPlazaToFarmPath), 0.72f, false, 0xC016u, 4.0f);
            AddGroup(t, "Path_Plaza_to_FarmPath", connector, m);

            var seed = new Buckets();
            BuildLane(seed, To3(WpBranchSeedShop), 0.68f, false, 0x5EEDu, 3.8f);
            AddGroup(t, "Path_Branch_SeedShop", seed, m);

            var village = new Buckets();
            BuildLane(village, To3(WpVillage), 0.72f, false, 0x7114u, 4.4f);
            AddGroup(t, "Path_FarmPath_to_Village", village, m);

            // NOTE: final layout is A (Field_0 at -14,-36 + Field_1..10 at x=+-64): there are no
            // south-east fields, so the old "Path_VillageRoad_to_SEFields" branch is intentionally
            // NOT built here anymore (WpVillageRoadToSEFields is kept only as reference data).

            bool ok;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out ok);
            Object.DestroyImmediate(root);
            if (!ok) { Debug.LogError("[WalkwayArtBuilder] Failed to save " + PrefabPath); return; }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[WalkwayArtBuilder] Built " + PrefabPath);
        }

        // ------------------------------------------------------------------ preview (in-memory on Coop_Test, reloaded clean)

        private static void Shoot(Camera cam, string file, int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var prevA = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prevA;
            cam.targetTexture = null;
            File.WriteAllBytes("Screenshots/" + file, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            Object.DestroyImmediate(rt);
        }

        private static Camera MakeCam(string name, Vector3 pos, Vector3 target, float fov)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            go.transform.LookAt(target);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            return cam;
        }

        private static void ApplyLighting(bool day)
        {
            Material skyDay = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Environment/Outdoor/M_OutdoorSky_Day.mat");
            Material skyNight = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Environment/Outdoor/M_OutdoorSky_Night.mat");
            RenderSettings.skybox = day ? skyDay : skyNight;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            if (day)
            {
                RenderSettings.ambientLight = new Color(0.42f, 0.36f, 0.28f);
                RenderSettings.fogColor = new Color(0.32f, 0.27f, 0.20f);
                RenderSettings.fogDensity = 0.008f;
            }
            else
            {
                RenderSettings.ambientLight = new Color(0.10f, 0.105f, 0.14f);
                RenderSettings.fogColor = new Color(0.015f, 0.017f, 0.025f);
                RenderSettings.fogDensity = 0.015f;
            }
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (l.name == "Sun") { l.enabled = day; l.intensity = day ? 1.35f : 0f; }
                else if (l.name == "Moon") { l.enabled = !day; l.intensity = day ? 0f : 0.32f; }
                else if (l.name == "Stars") { }
                else if (l.type != LightType.Directional) { if (!day) l.intensity = Mathf.Max(l.intensity, 1.1f); }
            }
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (t.name == "Stars") t.gameObject.SetActive(!day);
            }
        }

        [MenuItem("ChromaDemo/Art/Walkway/Capture Walkway Preview Views")]
        public static void CapturePreviewViews()
        {
            const string ScenePath = "Assets/Scenes/Coop_Test.unity";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null) { Debug.LogError("[WalkwayArtBuilder] Missing " + PrefabPath); return; }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            try
            {
                // Instantiate the walkway prefab only if the scene does not already contain it.
                bool alreadyInScene = false;
                foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (t.name.StartsWith("Outdoor_Walkways")) { alreadyInScene = true; break; }
                }
                if (!alreadyInScene)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                    inst.transform.position = Vector3.zero;
                }

                var cams = new (string file, Vector3 pos, Vector3 target, float fov)[]
                {
                    ("Walkway_01_Yard", new Vector3(9.0f, 4.4f, -2.8f), new Vector3(0.8f, 1.0f, 7.5f), 56f),
                    ("Walkway_02_ShopLane", new Vector3(2.2f, 2.3f, 4.2f), new Vector3(-4.4f, 1.1f, 8.1f), 55f),
                    ("Walkway_03_CastleAvenue", new Vector3(4.6f, 3.2f, 11.0f), new Vector3(-1.2f, 1.0f, 30.0f), 56f),
                    ("Walkway_04_Gate", new Vector3(2.8f, 2.1f, 34.0f), new Vector3(0f, 1.7f, 44.2f), 50f),
                    ("Walkway_05_VillageRoad", new Vector3(-0.6f, 3.2f, -17.5f), new Vector3(-2.0f, 0.8f, -36.0f), 55f),
                    ("Walkway_06_SeedShop", new Vector3(-2.6f, 2.0f, -4.6f), new Vector3(-6.6f, 1.15f, -8.4f), 50f),
                };
                ApplyLighting(true);
                foreach (var c in cams)
                {
                    Camera cam = MakeCam("Day_" + c.file, c.pos, c.target, c.fov);
                    Shoot(cam, c.file + "_Day.png", 1280, 720);
                    Object.DestroyImmediate(cam.gameObject);
                }
                ApplyLighting(false);
                foreach (var c in cams)
                {
                    if (c.file == "Walkway_05_VillageRoad" || c.file == "Walkway_06_SeedShop") continue;
                    Camera cam = MakeCam("Night_" + c.file, c.pos, c.target, c.fov);
                    Shoot(cam, c.file + "_Night.png", 1280, 720);
                    Object.DestroyImmediate(cam.gameObject);
                }
                // (Field_0 fence + fields previews now live in the real scene; see Final_*.png captures.)
            }
            finally
            {
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
        }
    }
}
