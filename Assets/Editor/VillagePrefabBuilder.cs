using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Village zone art (the place to sell rice) for the open home meadow:
    ///   Assets/Art/Environment/Village/Village_House_A.prefab  (thatched timber cottage 4.6 x 3.6)
    ///   .../Village_House_B.prefab  (plaster + timber house, tiled roof 5.2 x 3.8)
    ///   .../Village_House_C.prefab  (long thatched house with porch 6.0 x 3.4)
    ///   .../Village_RiceMarket.prefab (rice buyer stall: counter, thatch awning, rice-bowl sign, sacks/barrels)
    ///   .../Village_Well.prefab · Village_Signpost.prefab · Village_Lantern.prefab
    ///   Assets/Art/Characters/NPC_RiceBuyer.prefab (Character_PlayerModel + apron & coin pouch)
    /// All pieces: pivot at base centre y=0, front = +Z, BoxColliders block walking through solid
    /// parts while leaving entries/vendor area open. Materials: Assets/Materials/Village/ + reused
    /// crate / castle mats. Idempotent; Dr.animal does not edit CoopTestSceneBuilder.
    /// </summary>
    public static class VillagePrefabBuilder
    {
        public const string OutDir = "Assets/Art/Environment/Village";
        public const string MatsDir = "Assets/Materials/Village";
        public const string TexDir = OutDir + "/Textures";
        public const string ThatchTexPath = TexDir + "/Thatched_Straw.png";
        public const string GuardBuyerPrefabPath = "Assets/Art/Characters/NPC_RiceBuyer.prefab";
        public const string PlayerModelPrefabPath = "Assets/Art/Characters/Character_PlayerModel.prefab";

        private class VMats
        {
            public Material wood, woodDark, woodAccent, rope, stencil, ink, iron, ironTrim, gold, glow, navy, red;
            public Material stone, stoneDark, stoneLight, slate, moss;
            public Material plaster, thatch, thatchDark, tile, water, glass, flowY, flowW, bush;
        }
        private static VMats _v;

        // ------------------------------------------------------------------ textures

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }

        // Tileable thatched straw (128x128): horizontal straw strands, neutral warm (avg ~0.82).
        private static void WriteThatch(string path)
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float row = (y / 4) % 2; // bundle rows
                float seam = (y % 4 == 0) ? 0.72f : 1f;
                for (int x = 0; x < size; x++)
                {
                    float strand = 0.74f + 0.22f * Hash(x / 3 + (int)(row * 7), y, 5) + (Hash(x, y, 13) - 0.5f) * 0.14f;
                    float layer = 0.9f + 0.14f * Hash(0, y / 5, 23);
                    float val = Mathf.Clamp(strand * seam * layer, 0.35f, 1f);
                    px[y * size + x] = new Color(Mathf.Clamp01(val * 1.05f), val, Mathf.Clamp01(val * 0.88f));
                }
            }
            tex.SetPixels(px); tex.Apply();
            Directory.CreateDirectory(TexDir);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear; ti.maxTextureSize = 128; ti.mipmapEnabled = true; ti.anisoLevel = 2;
                ti.SaveAndReimport();
            }
        }

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic = 0f, Color? emission = null, Texture2D tex = null, float tx = 1f, float ty = 1f)
        {
            string path = MatsDir + "/" + name + ".mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
            else mat.shader = shader;
            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (tex != null) { mat.SetTexture("_BaseMap", tex); mat.SetTextureScale("_BaseMap", new Vector2(tx, ty)); }
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else { mat.DisableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.black); mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material Load(string path)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) Debug.LogWarning("[VillagePrefabBuilder] Missing material " + path);
            return m;
        }

        private static VMats EnsureMaterials()
        {
            if (_v != null) return _v;
            Directory.CreateDirectory(OutDir); Directory.CreateDirectory(MatsDir); Directory.CreateDirectory(TexDir);
            AssetDatabase.Refresh();
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Crates/M_Crate_Wood.mat") == null) CrateArtBuilder.BuildMaterials();
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Castle/M_Castle_Stone.mat") == null) CastlePrefabBuilder.BuildAll();
            if (AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Outdoor/M_Outdoor_Bush.mat") == null) OutdoorHomesteadBuilder.BuildAll();
            if (!File.Exists(ThatchTexPath)) WriteThatch(ThatchTexPath);
            Texture2D thatch = AssetDatabase.LoadAssetAtPath<Texture2D>(ThatchTexPath);
            if (thatch == null) { WriteThatch(ThatchTexPath); thatch = AssetDatabase.LoadAssetAtPath<Texture2D>(ThatchTexPath); }

            _v = new VMats
            {
                wood = Load("Assets/Materials/Crates/M_Crate_Wood.mat"),
                woodDark = Load("Assets/Materials/Crates/M_Crate_WoodDark.mat"),
                woodAccent = Load("Assets/Materials/Crates/M_Crate_WoodAccent.mat"),
                rope = Load("Assets/Materials/Crates/M_Crate_Rope.mat"),
                stencil = Load("Assets/Materials/Crates/M_Crate_Stencil.mat"),
                ink = Load("Assets/Materials/Crates/M_Crate_StencilInk.mat"),
                iron = Load("Assets/Materials/Crates/M_Crate_Iron.mat"),
                ironTrim = Load("Assets/Materials/Crates/M_Crate_IronTrim.mat"),
                gold = Load("Assets/Materials/Castle/M_Castle_Gold.mat"),
                glow = Load("Assets/Materials/Castle/M_Castle_TorchGlow.mat"),
                navy = Load("Assets/Materials/Castle/M_Castle_BannerNavy.mat"),
                red = Load("Assets/Materials/Castle/M_Castle_BannerRed.mat"),
                stone = Load("Assets/Materials/Castle/M_Castle_Stone.mat"),
                stoneDark = Load("Assets/Materials/Castle/M_Castle_StoneDark.mat"),
                stoneLight = Load("Assets/Materials/Castle/M_Castle_StoneLight.mat"),
                slate = Load("Assets/Materials/Castle/M_Castle_Slate.mat"),
                moss = Load("Assets/Materials/Castle/M_Castle_Moss.mat"),
                flowY = Load("Assets/Materials/Outdoor/M_Outdoor_FlowerYellow.mat"),
                flowW = Load("Assets/Materials/Outdoor/M_Outdoor_FlowerWhite.mat"),
                bush = Load("Assets/Materials/Outdoor/M_Outdoor_Bush.mat"),
                plaster = Mat("M_Village_Plaster", new Color(0.85f, 0.79f, 0.65f), 0.05f),
                thatch = Mat("M_Village_Thatch", new Color(0.80f, 0.66f, 0.36f), 0.06f, 0f, null, thatch, 2.4f, 1.6f),
                thatchDark = Mat("M_Village_ThatchDark", new Color(0.62f, 0.49f, 0.25f), 0.06f, 0f, null, thatch, 2.4f, 1.6f),
                tile = Mat("M_Village_RoofTile", new Color(0.46f, 0.25f, 0.20f), 0.12f),
                water = Mat("M_Village_Water", new Color(0.12f, 0.28f, 0.38f), 0.80f),
                glass = Mat("M_Village_WindowGlass", new Color(0.10f, 0.16f, 0.24f), 0.65f),
            };
            return _v;
        }

        // ------------------------------------------------------------------ helpers

        private static GameObject Part(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool shadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localEulerAngles = euler; go.transform.localScale = scale;
            Collider c = go.GetComponent<Collider>(); if (c != null) Object.DestroyImmediate(c);
            MeshRenderer mr = go.GetComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            if (!shadows) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
        private static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Material mat, Vector3 euler = default, bool sh = true) => Part(PrimitiveType.Cube, p, n, pos, size, mat, euler, sh);
        private static GameObject Cyl(Transform p, string n, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool sh = true) => Part(PrimitiveType.Cylinder, p, n, pos, scale, mat, euler, sh);
        private static GameObject Sph(Transform p, string n, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool sh = true) => Part(PrimitiveType.Sphere, p, n, pos, scale, mat, euler, sh);

        private static void Collider(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.center = Vector3.zero; bc.size = size;
        }

        private static void SavePrefab(GameObject root, string path)
        {
            bool ok;
            var asset = PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
            if (!ok || asset == null) Debug.LogError("[VillagePrefabBuilder] Failed to save " + path);
            else Debug.Log("[VillagePrefabBuilder] Built " + path);
            Object.DestroyImmediate(root);
        }

        // ------------------------------------------------------------------ houses

        private struct HouseStyle
        {
            public float w, d, wallH, roofH;
            public Material wall, roof, ridge, frame;
            public bool porch;
        }

        private static void BuildHouse(Transform t, HouseStyle s, VMats m)
        {
            float wallTop = 0.4f + s.wallH;
            // foundation + walls
            Box(t, "Foundation", new Vector3(0f, 0.2f, 0f), new Vector3(s.w + 0.34f, 0.4f, s.d + 0.34f), m.stoneDark);
            Box(t, "Walls", new Vector3(0f, 0.4f + s.wallH * 0.5f, 0f), new Vector3(s.w, s.wallH, s.d), s.wall);
            // timber frame: corner posts + top beams + mid rail
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(t, "Post_" + sx + "_" + sz, new Vector3(sx * (s.w * 0.5f - 0.06f), 0.4f + s.wallH * 0.5f, sz * (s.d * 0.5f - 0.06f)), new Vector3(0.18f, s.wallH, 0.18f), s.frame);
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Box(t, "BeamTop_" + sz, new Vector3(0f, wallTop - 0.08f, sz * (s.d * 0.5f + 0.02f)), new Vector3(s.w + 0.12f, 0.16f, 0.1f), s.frame);
                Box(t, "BeamMid_" + sz, new Vector3(0f, 0.4f + s.wallH * 0.5f, sz * (s.d * 0.5f + 0.02f)), new Vector3(s.w + 0.04f, 0.12f, 0.08f), s.frame);
            }
            for (int sx = -1; sx <= 1; sx += 2)
                Box(t, "BeamSide_" + sx, new Vector3(sx * (s.w * 0.5f + 0.02f), wallTop - 0.08f, 0f), new Vector3(0.1f, 0.16f, s.d + 0.1f), s.frame);

            // gable roof: ridge along Z (front/back show the triangular gable), eaves overhang
            float half = s.w * 0.5f + 0.45f;
            float roofLen = Mathf.Sqrt(half * half + s.roofH * s.roofH);
            float ang = Mathf.Atan2(s.roofH, half) * Mathf.Rad2Deg;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                Vector3 mid = new Vector3(sx * half * 0.5f, wallTop + s.roofH * 0.5f, 0f);
                Box(t, "RoofSlope" + sx, mid, new Vector3(roofLen + 0.1f, 0.18f, s.d + 0.9f), s.roof, new Vector3(0f, 0f, -sx * ang));
                // eave trim
                Box(t, "RoofEave" + sx, new Vector3(sx * (half - 0.02f), wallTop + 0.02f, 0f), new Vector3(0.14f, 0.16f, s.d + 0.92f), s.frame);
            }
            Box(t, "RoofRidge", new Vector3(0f, wallTop + s.roofH + 0.06f, 0f), new Vector3(0.3f, 0.2f, s.d + 0.94f), s.ridge);

            // stepped gable infill (front & back)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                for (int k = 0; k < 4; k++)
                {
                    float fr = (k + 0.5f) / 4f;
                    float w = s.w * (1f - fr) * 0.96f;
                    if (w < 0.25f) continue;
                    Box(t, "Gable_" + sz + "_" + k, new Vector3(0f, wallTop + fr * s.roofH * 0.85f, sz * (s.d * 0.5f + 0.01f)), new Vector3(w, s.roofH * 0.25f + 0.04f, 0.1f), s.wall);
                }
            }

            // chimney (stone) on the back-right roof slope
            Box(t, "Chimney", new Vector3(s.w * 0.26f, wallTop + s.roofH * 0.55f, -s.d * 0.18f), new Vector3(0.52f, s.roofH * 1.15f + 0.4f, 0.52f), m.stoneDark);
            Box(t, "ChimneyCap", new Vector3(s.w * 0.26f, wallTop + s.roofH * 0.55f + (s.roofH * 1.15f + 0.4f) * 0.5f + 0.08f, -s.d * 0.18f), new Vector3(0.64f, 0.16f, 0.64f), m.stoneLight);

            // front door (+Z), centered
            float fz = s.d * 0.5f;
            Box(t, "DoorFrame", new Vector3(0f, 0.4f + 0.98f, fz + 0.03f), new Vector3(1.04f, 1.96f, 0.08f), s.frame);
            Box(t, "DoorLeaf", new Vector3(0f, 0.4f + 0.94f, fz + 0.07f), new Vector3(0.86f, 1.82f, 0.06f), m.woodAccent);
            Box(t, "DoorBandTop", new Vector3(0f, 0.4f + 1.55f, fz + 0.105f), new Vector3(0.84f, 0.1f, 0.03f), m.iron, default, false);
            Box(t, "DoorBandBot", new Vector3(0f, 0.4f + 0.35f, fz + 0.105f), new Vector3(0.84f, 0.1f, 0.03f), m.iron, default, false);
            Sph(t, "DoorHandle", new Vector3(0.28f, 0.4f + 0.92f, fz + 0.12f), new Vector3(0.11f, 0.11f, 0.08f), m.gold, default, false);
            Box(t, "Step", new Vector3(0f, 0.07f, fz + 0.3f), new Vector3(1.3f, 0.14f, 0.5f), m.stoneLight);

            // windows on both sides of the door (frame, glass, cross muntin, shutters)
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float wx = sx * s.w * 0.31f;
                float wy = 0.4f + s.wallH * 0.55f;
                Box(t, "WinFrame" + sx, new Vector3(wx, wy, fz + 0.03f), new Vector3(0.78f, 0.86f, 0.08f), s.frame);
                Box(t, "WinGlass" + sx, new Vector3(wx, wy, fz + 0.065f), new Vector3(0.6f, 0.68f, 0.05f), m.glass);
                Box(t, "WinMuntinV" + sx, new Vector3(wx, wy, fz + 0.095f), new Vector3(0.05f, 0.68f, 0.03f), s.frame, default, false);
                Box(t, "WinMuntinH" + sx, new Vector3(wx, wy, fz + 0.095f), new Vector3(0.6f, 0.05f, 0.03f), s.frame, default, false);
                Box(t, "WinSill" + sx, new Vector3(wx, wy - 0.47f, fz + 0.09f), new Vector3(0.9f, 0.08f, 0.16f), m.woodDark);
                Box(t, "Shutter" + sx, new Vector3(wx + sx * 0.5f, wy, fz + 0.07f), new Vector3(0.2f, 0.8f, 0.05f), m.woodAccent);
            }
            // small attic window
            Box(t, "AtticWindow", new Vector3(0f, wallTop + s.roofH * 0.35f, fz + 0.08f), new Vector3(0.44f, 0.44f, 0.07f), s.frame);

            // optional porch/canopy over the door (variant C)
            if (s.porch)
            {
                for (int sx = -1; sx <= 1; sx += 2)
                    Box(t, "PorchPost" + sx, new Vector3(sx * 1.0f, 1.1f, fz + 1.0f), new Vector3(0.12f, 2.2f, 0.12f), m.woodDark);
                Box(t, "PorchBeam", new Vector3(0f, 2.24f, fz + 1.0f), new Vector3(2.4f, 0.12f, 0.12f), m.woodDark);
                Box(t, "PorchRoof", new Vector3(0f, 2.42f, fz + 0.55f), new Vector3(2.7f, 0.12f, 1.5f), s.roof, new Vector3(-14f, 0f, 0f));
            }
            // flower box under one window
            Box(t, "FlowerBox", new Vector3(-s.w * 0.31f, 0.4f + s.wallH * 0.55f - 0.58f, fz + 0.16f), new Vector3(0.8f, 0.16f, 0.2f), m.woodDark);
            for (int i = 0; i < 4; i++)
                Sph(t, "Flower" + i, new Vector3(-s.w * 0.31f - 0.27f + i * 0.18f, 0.4f + s.wallH * 0.55f - 0.46f, fz + 0.18f), new Vector3(0.15f, 0.14f, 0.15f), (i % 2 == 0) ? m.flowY : m.flowW, default, false);

            // collider: whole solid house body
            Collider(t, "Collider_House", new Vector3(0f, (0.4f + s.wallH) * 0.5f, 0f), new Vector3(s.w + 0.1f, 0.4f + s.wallH, s.d + 0.1f));
        }

        private static void BuildHouseA(VMats m)
        {
            var root = new GameObject("Village_House_A"); Transform t = root.transform;
            BuildHouse(t, new HouseStyle { w = 4.6f, d = 3.6f, wallH = 2.2f, roofH = 1.5f, wall = m.wood, roof = m.thatch, ridge = m.thatchDark, frame = m.woodDark, porch = false }, m);
            SavePrefab(root, OutDir + "/Village_House_A.prefab");
        }

        private static void BuildHouseB(VMats m)
        {
            var root = new GameObject("Village_House_B"); Transform t = root.transform;
            BuildHouse(t, new HouseStyle { w = 5.2f, d = 3.8f, wallH = 2.8f, roofH = 1.6f, wall = m.plaster, roof = m.tile, ridge = m.stoneDark, frame = m.woodDark, porch = false }, m);
            SavePrefab(root, OutDir + "/Village_House_B.prefab");
        }

        private static void BuildHouseC(VMats m)
        {
            var root = new GameObject("Village_House_C"); Transform t = root.transform;
            BuildHouse(t, new HouseStyle { w = 6.0f, d = 3.4f, wallH = 2.4f, roofH = 1.8f, wall = m.woodDark, roof = m.thatch, ridge = m.thatchDark, frame = m.woodAccent, porch = true }, m);
            SavePrefab(root, OutDir + "/Village_House_C.prefab");
        }

        // ------------------------------------------------------------------ rice market stall

        private static void BuildRiceMarket(VMats m)
        {
            var root = new GameObject("Village_RiceMarket"); Transform t = root.transform;
            // 4 posts + beams, footprint 3.2 x 2.2, front +Z (customer side)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Box(t, "Post_" + sx + "_" + sz, new Vector3(sx * 1.5f, 1.35f, sz * 0.95f), new Vector3(0.14f, 2.5f, 0.14f), m.woodDark);
            Box(t, "BeamFront", new Vector3(0f, 2.58f, 0.95f), new Vector3(3.3f, 0.14f, 0.14f), m.woodDark);
            Box(t, "BeamBack", new Vector3(0f, 2.58f, -0.95f), new Vector3(3.3f, 0.14f, 0.14f), m.woodDark);
            // thatched canopy (slanted) + navy/gold valance
            Box(t, "Canopy", new Vector3(0f, 2.86f, 0.05f), new Vector3(3.8f, 0.16f, 2.9f), m.thatch, new Vector3(-9f, 0f, 0f));
            Box(t, "CanopyRidge", new Vector3(0f, 3.08f, -1.05f), new Vector3(3.84f, 0.18f, 0.3f), m.thatchDark);
            Box(t, "Valance", new Vector3(0f, 2.62f, 1.48f), new Vector3(3.7f, 0.26f, 0.06f), m.navy);
            Box(t, "ValanceTrim", new Vector3(0f, 2.5f, 1.49f), new Vector3(3.72f, 0.06f, 0.07f), m.gold);

            // counter (front) + top + trim
            Box(t, "CounterBody", new Vector3(0f, 0.5f, 0.62f), new Vector3(2.8f, 1.0f, 0.55f), m.wood);
            Box(t, "CounterTop", new Vector3(0f, 1.06f, 0.62f), new Vector3(3.0f, 0.1f, 0.68f), m.woodDark);
            Box(t, "CounterFrontTrim", new Vector3(0f, 0.92f, 0.91f), new Vector3(2.8f, 0.14f, 0.03f), m.gold, default, false);
            Box(t, "CounterKick", new Vector3(0f, 0.12f, 0.905f), new Vector3(2.74f, 0.14f, 0.03f), m.stoneDark, default, false);

            // back shelf with sacks / baskets
            Box(t, "Shelf", new Vector3(0f, 0.85f, -0.82f), new Vector3(2.7f, 0.1f, 0.34f), m.woodDark);
            for (int i = 0; i < 3; i++)
            {
                float x = -0.9f + i * 0.9f;
                Sph(t, "ShelfSack" + i, new Vector3(x, 1.12f, -0.82f), new Vector3(0.55f, 0.46f, 0.38f), m.rope);
                Box(t, "ShelfSackTie" + i, new Vector3(x, 1.33f, -0.82f), new Vector3(0.16f, 0.08f, 0.16f), m.woodAccent, default, false);
            }

            // big hanging rice-bowl sign over the front (board + plate + bowl emblem + gold crest)
            Box(t, "SignBoard", new Vector3(0f, 2.15f, 1.06f), new Vector3(1.6f, 0.62f, 0.08f), m.wood);
            Box(t, "SignTrimTop", new Vector3(0f, 2.48f, 1.07f), new Vector3(1.68f, 0.07f, 0.1f), m.gold, default, false);
            Box(t, "SignTrimBot", new Vector3(0f, 1.82f, 1.07f), new Vector3(1.68f, 0.07f, 0.1f), m.gold, default, false);
            Box(t, "SignPlate", new Vector3(0f, 2.15f, 1.105f), new Vector3(1.34f, 0.44f, 0.02f), m.stencil);
            // rice bowl emblem: bowl (brown half disc) + white rice mound + gold band + steam grains
            Cyl(t, "SignBowl", new Vector3(0f, 2.10f, 1.125f), new Vector3(0.42f, 0.02f, 0.42f), m.woodAccent, new Vector3(90f, 0f, 0f), false);
            Box(t, "SignBowlCut", new Vector3(0f, 2.17f, 1.14f), new Vector3(0.48f, 0.16f, 0.02f), m.stencil, default, false);
            Sph(t, "SignRice", new Vector3(0f, 2.22f, 1.135f), new Vector3(0.44f, 0.24f, 0.1f), m.stencil, default, false);
            Sph(t, "SignGrain1", new Vector3(-0.12f, 2.40f, 1.13f), new Vector3(0.07f, 0.11f, 0.03f), m.gold, new Vector3(0f, 0f, 20f), false);
            Sph(t, "SignGrain2", new Vector3(0.10f, 2.43f, 1.13f), new Vector3(0.07f, 0.11f, 0.03f), m.gold, new Vector3(0f, 0f, -18f), false);
            Box(t, "SignBowlBand", new Vector3(0f, 2.07f, 1.14f), new Vector3(0.44f, 0.05f, 0.02f), m.gold, default, false);

            // goods on the counter (top y = 1.11)
            float cy = 1.11f;
            // open rice sack + scoop
            Sph(t, "Sack_Open", new Vector3(-0.98f, cy + 0.2f, 0.62f), new Vector3(0.5f, 0.42f, 0.42f), m.rope);
            Sph(t, "Sack_Rice", new Vector3(-0.98f, cy + 0.38f, 0.62f), new Vector3(0.34f, 0.16f, 0.3f), m.stencil, default, false);
            Box(t, "Scoop", new Vector3(-0.86f, cy + 0.42f, 0.62f), new Vector3(0.24f, 0.05f, 0.09f), m.woodDark, new Vector3(0f, 0f, 25f), false);
            // baskets with rice mounds
            for (int i = 0; i < 2; i++)
            {
                float x = -0.22f + i * 0.46f;
                Cyl(t, "Basket" + i, new Vector3(x, cy + 0.1f, 0.62f), new Vector3(0.34f, 0.1f, 0.34f), m.rope);
                Cyl(t, "BasketRim" + i, new Vector3(x, cy + 0.2f, 0.62f), new Vector3(0.37f, 0.02f, 0.37f), m.woodDark);
                Sph(t, "BasketRice" + i, new Vector3(x, cy + 0.21f, 0.62f), new Vector3(0.28f, 0.14f, 0.28f), m.stencil, default, false);
            }
            // tied sacks + coin box on the right
            Sph(t, "Sack_TiedA", new Vector3(0.78f, cy + 0.15f, 0.62f), new Vector3(0.4f, 0.34f, 0.34f), m.rope);
            Sph(t, "Sack_TiedB", new Vector3(1.08f, cy + 0.13f, 0.55f), new Vector3(0.34f, 0.3f, 0.3f), m.rope);
            Box(t, "CoinBox", new Vector3(1.12f, cy + 0.08f, 0.78f), new Vector3(0.22f, 0.16f, 0.18f), m.woodAccent, new Vector3(0f, 15f, 0f));
            Cyl(t, "Coin", new Vector3(1.02f, cy + 0.19f, 0.64f), new Vector3(0.1f, 0.015f, 0.1f), m.gold, default, false);

            // rice barrels standing on the ground beside the stall
            float[] bx = { -1.92f, 1.92f };
            for (int i = 0; i < 2; i++)
            {
                float x = bx[i];
                Cyl(t, "Barrel" + i, new Vector3(x, 0.38f, 0.62f), new Vector3(0.6f, 0.38f, 0.6f), m.wood);
                Cyl(t, "BarrelBandA" + i, new Vector3(x, 0.18f, 0.62f), new Vector3(0.63f, 0.04f, 0.63f), m.iron);
                Cyl(t, "BarrelBandB" + i, new Vector3(x, 0.58f, 0.62f), new Vector3(0.63f, 0.04f, 0.63f), m.iron);
                Cyl(t, "BarrelRice" + i, new Vector3(x, 0.77f, 0.62f), new Vector3(0.52f, 0.03f, 0.52f), m.stencil, default, false);
            }
            // small lantern under the canopy front
            Box(t, "LanternArm", new Vector3(1.42f, 2.45f, 0.95f), new Vector3(0.05f, 0.05f, 0.34f), m.iron, default, false);
            Box(t, "LanternBody", new Vector3(1.42f, 2.28f, 1.08f), new Vector3(0.12f, 0.16f, 0.12f), m.glow, default, false);

            // colliders: counter + the two barrels (rear stays open for the vendor NPC)
            Collider(t, "Collider_Counter", new Vector3(0f, 0.56f, 0.62f), new Vector3(3.0f, 1.12f, 0.72f));
            Collider(t, "Collider_BarrelL", new Vector3(-1.92f, 0.4f, 0.62f), new Vector3(0.64f, 0.8f, 0.64f));
            Collider(t, "Collider_BarrelR", new Vector3(1.92f, 0.4f, 0.62f), new Vector3(0.64f, 0.8f, 0.64f));

            SavePrefab(root, OutDir + "/Village_RiceMarket.prefab");
        }

        // ------------------------------------------------------------------ well

        private static void BuildWell(VMats m)
        {
            var root = new GameObject("Village_Well"); Transform t = root.transform;
            Cyl(t, "WellRim", new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.45f, 1.5f), m.stone);
            Cyl(t, "WellRimTop", new Vector3(0f, 0.9f, 0f), new Vector3(1.62f, 0.06f, 1.62f), m.stoneLight);
            Cyl(t, "WellWater", new Vector3(0f, 0.92f, 0f), new Vector3(1.18f, 0.02f, 1.18f), m.water, default, false);
            for (int i = 0; i < 8; i++)
            {
                float ang = i * Mathf.PI / 4f;
                Box(t, "WellBlock" + i, new Vector3(Mathf.Cos(ang) * 0.76f, 0.45f, Mathf.Sin(ang) * 0.76f), new Vector3(0.34f, 0.9f, 0.3f), m.stoneDark, new Vector3(0f, -ang * Mathf.Rad2Deg + 90f, 0f));
            }
            Box(t, "WellMoss", new Vector3(-0.55f, 0.06f, 0.55f), new Vector3(0.7f, 0.14f, 0.5f), m.moss, default, false);
            for (int sx = -1; sx <= 1; sx += 2)
                Box(t, "WellPost" + sx, new Vector3(sx * 0.82f, 1.2f, 0f), new Vector3(0.14f, 2.2f, 0.14f), m.woodDark);
            Cyl(t, "WellBeam", new Vector3(0f, 2.1f, 0f), new Vector3(0.12f, 0.95f, 0.12f), m.wood, new Vector3(0f, 0f, 90f));
            // mini gable roof
            Box(t, "WellRoofL", new Vector3(-0.55f, 2.55f, 0f), new Vector3(1.35f, 0.1f, 1.5f), m.thatch, new Vector3(0f, 0f, 26f));
            Box(t, "WellRoofR", new Vector3(0.55f, 2.55f, 0f), new Vector3(1.35f, 0.1f, 1.5f), m.thatch, new Vector3(0f, 0f, -26f));
            Box(t, "WellRoofRidge", new Vector3(0f, 2.86f, 0f), new Vector3(0.16f, 0.12f, 1.52f), m.thatchDark);
            // rope + bucket hanging over the water
            Cyl(t, "WellRope", new Vector3(0.05f, 1.55f, 0f), new Vector3(0.035f, 0.5f, 0.035f), m.rope, default, false);
            Cyl(t, "WellBucket", new Vector3(0.05f, 0.99f, 0f), new Vector3(0.3f, 0.14f, 0.3f), m.woodAccent);
            Cyl(t, "WellBucketBand", new Vector3(0.05f, 1.08f, 0f), new Vector3(0.32f, 0.025f, 0.32f), m.ironTrim, default, false);
            Collider(t, "Collider_Well", new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1.0f, 1.6f));
            SavePrefab(root, OutDir + "/Village_Well.prefab");
        }

        // ------------------------------------------------------------------ signpost + lantern

        private static void BuildSignpost(VMats m)
        {
            var root = new GameObject("Village_Signpost"); Transform t = root.transform;
            for (int sx = -1; sx <= 1; sx += 2)
                Box(t, "SignPost" + sx, new Vector3(sx * 0.95f, 1.05f, 0f), new Vector3(0.16f, 2.1f, 0.16f), m.woodDark);
            Box(t, "SignBoard", new Vector3(0f, 1.7f, 0.04f), new Vector3(2.3f, 0.78f, 0.1f), m.wood);
            Box(t, "SignPlate", new Vector3(0f, 1.7f, 0.1f), new Vector3(1.96f, 0.54f, 0.03f), m.stencil);
            // roof cap
            Box(t, "SignCapL", new Vector3(-0.5f, 2.2f, 0.04f), new Vector3(1.2f, 0.08f, 0.5f), m.thatch, new Vector3(0f, 0f, 24f));
            Box(t, "SignCapR", new Vector3(0.5f, 2.2f, 0.04f), new Vector3(1.2f, 0.08f, 0.5f), m.thatch, new Vector3(0f, 0f, -24f));
            // emblem: gold diamond crest + rice bowl mark
            Box(t, "CrestA", new Vector3(-0.58f, 1.7f, 0.13f), new Vector3(0.34f, 0.34f, 0.03f), m.gold, new Vector3(0f, 0f, 45f), false);
            Box(t, "CrestB", new Vector3(-0.58f, 1.7f, 0.15f), new Vector3(0.16f, 0.16f, 0.03f), m.navy, new Vector3(0f, 0f, 45f), false);
            Cyl(t, "Bowl", new Vector3(0.42f, 1.63f, 0.13f), new Vector3(0.36f, 0.02f, 0.36f), m.woodAccent, new Vector3(90f, 0f, 0f), false);
            Box(t, "BowlCut", new Vector3(0.42f, 1.69f, 0.145f), new Vector3(0.42f, 0.14f, 0.02f), m.stencil, default, false);
            Sph(t, "Rice", new Vector3(0.42f, 1.73f, 0.14f), new Vector3(0.38f, 0.2f, 0.1f), m.stencil, default, false);
            Box(t, "InkBar", new Vector3(0.02f, 1.7f, 0.13f), new Vector3(0.5f, 0.08f, 0.02f), m.ink, default, false);
            Box(t, "InkBar2", new Vector3(0.02f, 1.56f, 0.13f), new Vector3(0.34f, 0.06f, 0.02f), m.ink, default, false);
            // arrow plank pointing right (+X) toward the village / market
            Box(t, "ArrowShaft", new Vector3(0.35f, 0.98f, 0.06f), new Vector3(1.1f, 0.18f, 0.06f), m.woodAccent);
            Box(t, "ArrowTipA", new Vector3(0.98f, 1.03f, 0.06f), new Vector3(0.2f, 0.2f, 0.06f), m.woodAccent, new Vector3(0f, 0f, 45f));
            Box(t, "ArrowTipB", new Vector3(0.98f, 0.93f, 0.06f), new Vector3(0.2f, 0.2f, 0.06f), m.woodAccent, new Vector3(0f, 0f, 45f));
            Collider(t, "Collider_Sign", new Vector3(0f, 1.2f, 0f), new Vector3(2.4f, 2.4f, 0.3f));
            SavePrefab(root, OutDir + "/Village_Signpost.prefab");
        }

        private static void BuildLantern(VMats m)
        {
            var root = new GameObject("Village_Lantern"); Transform t = root.transform;
            Box(t, "LanternBase", new Vector3(0f, 0.14f, 0f), new Vector3(0.44f, 0.28f, 0.44f), m.stoneDark);
            Cyl(t, "LanternPost", new Vector3(0f, 1.2f, 0f), new Vector3(0.13f, 1.06f, 0.13f), m.woodDark);
            Box(t, "LanternArm", new Vector3(0f, 2.28f, 0.22f), new Vector3(0.06f, 0.06f, 0.46f), m.iron, default, false);
            Box(t, "LanternHook", new Vector3(0f, 2.2f, 0.42f), new Vector3(0.04f, 0.14f, 0.04f), m.iron, default, false);
            Box(t, "LanternCap", new Vector3(0f, 2.13f, 0.42f), new Vector3(0.26f, 0.06f, 0.26f), m.iron, default, false);
            Box(t, "LanternBody", new Vector3(0f, 1.97f, 0.42f), new Vector3(0.18f, 0.26f, 0.18f), m.glow, default, false);
            Box(t, "LanternFoot", new Vector3(0f, 1.82f, 0.42f), new Vector3(0.22f, 0.05f, 0.22f), m.iron, default, false);
            var lgo = new GameObject("LanternLight");
            lgo.transform.SetParent(t, false);
            lgo.transform.localPosition = new Vector3(0f, 1.97f, 0.42f);
            Light l = lgo.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.80f, 0.50f); l.intensity = 2.4f; l.range = 7.5f; l.shadows = LightShadows.None;
            Collider(t, "Collider_Post", new Vector3(0f, 1.1f, 0f), new Vector3(0.3f, 2.2f, 0.3f));
            SavePrefab(root, OutDir + "/Village_Lantern.prefab");
        }

        // ------------------------------------------------------------------ NPC rice buyer

        private static void BuildRiceBuyer(VMats m)
        {
            GameObject modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerModelPrefabPath);
            if (modelPrefab == null) { Debug.LogError("[VillagePrefabBuilder] Missing " + PlayerModelPrefabPath); return; }
            var root = new GameObject("NPC_RiceBuyer"); Transform t = root.transform;
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab);
            model.name = "Model"; model.transform.SetParent(t, false);
            model.transform.localPosition = Vector3.zero; model.transform.localRotation = Quaternion.identity; model.transform.localScale = Vector3.one;

            var gear = new GameObject("VendorGear").transform; gear.SetParent(t, false);
            // cream merchant apron + navy/gold banner tab + coin pouch + ledger
            Box(gear, "Apron", new Vector3(0f, 0.72f, 0.252f), new Vector3(0.56f, 0.76f, 0.05f), m.stencil, default, false);
            Box(gear, "ApronHem", new Vector3(0f, 0.37f, 0.256f), new Vector3(0.58f, 0.08f, 0.055f), m.navy, default, false);
            Box(gear, "ApronBib", new Vector3(0f, 0.98f, 0.262f), new Vector3(0.36f, 0.26f, 0.045f), m.stencil, default, false);
            Box(gear, "ApronCrest", new Vector3(0f, 1.02f, 0.29f), new Vector3(0.15f, 0.15f, 0.03f), m.gold, new Vector3(0f, 0f, 45f), false);
            // strap over the shoulders
            for (int s = -1; s <= 1; s += 2)
                Box(gear, "ApronStrap" + s, new Vector3(s * 0.16f, 1.14f, 0.2f), new Vector3(0.06f, 0.2f, 0.3f), m.rope, new Vector3(-30f, 0f, 0f), false);
            // coin pouch on the left hip + gold coin
            Sph(gear, "CoinPouch", new Vector3(-0.34f, 0.46f, 0.16f), new Vector3(0.24f, 0.24f, 0.2f), m.woodAccent);
            Sph(gear, "CoinPouchTie", new Vector3(-0.34f, 0.59f, 0.16f), new Vector3(0.12f, 0.08f, 0.1f), m.gold, default, false);
            Cyl(gear, "Coin", new Vector3(0.30f, 1.24f, 0.26f), new Vector3(0.2f, 0.02f, 0.2f), m.gold, new Vector3(90f, 0f, 0f), false);
            Sph(gear, "CoinHole", new Vector3(0.30f, 1.24f, 0.285f), new Vector3(0.08f, 0.08f, 0.03f), m.stencil, default, false);
            // ledger tucked at the right hip
            Box(gear, "Ledger", new Vector3(0.42f, 0.62f, 0.1f), new Vector3(0.08f, 0.3f, 0.22f), m.navy, new Vector3(0f, 0f, -12f), false);
            Box(gear, "LedgerPages", new Vector3(0.455f, 0.62f, 0.1f), new Vector3(0.03f, 0.26f, 0.18f), m.stencil, new Vector3(0f, 0f, -12f), false);
            SavePrefab(root, GuardBuyerPrefabPath);
        }

        // ------------------------------------------------------------------ menu

        [MenuItem("ChromaDemo/Art/Village/Rebuild Village Prefabs")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(OutDir); Directory.CreateDirectory(MatsDir); Directory.CreateDirectory(TexDir);
            AssetDatabase.Refresh();
            _v = null;
            VMats m = EnsureMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                BuildHouseA(m); BuildHouseB(m); BuildHouseC(m);
                BuildRiceMarket(m);
                BuildWell(m);
                BuildSignpost(m);
                BuildLantern(m);
                BuildRiceBuyer(m);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[VillagePrefabBuilder] Built village prefabs in " + OutDir);
        }
    }
}
