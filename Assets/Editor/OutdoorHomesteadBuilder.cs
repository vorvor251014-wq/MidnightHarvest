using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Outdoor home/farm zone art for Coop_Test (Midnight Harvest): the yard becomes an open-air
    /// farm clearing instead of a walled room (closed rooms stay in the dungeon only).
    ///
    /// Prefabs (Assets/Art/Environment/Outdoor/):
    ///  - Outdoor_Ground.prefab    big grass ground (120x120 m, top y=0.005 so it sits just over the
    ///                             existing 21x21 Floor box without z-fighting; no collider), grass
    ///                             colour patches, rolling near/far hills for the horizon.
    ///  - Outdoor_TreeRing.prefab  bush hedge ring around the old 20x20 yard boundary + forest trees
    ///                             (nested Forest_* prefabs, two rings), rocks, grass patches, stumps.
    ///  - Outdoor_Boundary.prefab  4 invisible BoxColliders at the old wall positions (inner face
    ///                             +-10.0, same size as the Phase1 walls) so movement stays identical.
    ///  - Outdoor_Lighting.prefab  Sun + Moon directional lights, star dome (night only), skybox
    ///                             materials (Sky_Day / Sky_Night) and OutdoorSkyController which
    ///                             blends skybox / sun / moon / stars / lantern lights with the
    ///                             DayNightCycle phase.
    ///
    /// Materials: Assets/Materials/Outdoor/M_Outdoor_*.mat (+ M_OutdoorSky_Day/Night.mat).
    /// Preview scene: Assets/Scenes/Art/Outdoor_Preview.unity (assembled from the loaded Coop_Test
    /// art roots + the outdoor prefabs, without the old walls/ceiling); screenshots via
    /// CapturePreviewViews -> Screenshots/Outdoor_{Day,Night}_*.png.
    /// Dr.animal does not touch Coop_Test.unity / CoopTestSceneBuilder.cs; placement spec goes to Cindy.
    /// </summary>
    public static class OutdoorHomesteadBuilder
    {
        public const string OutDir = "Assets/Art/Environment/Outdoor";
        public const string MatsDir = "Assets/Materials/Outdoor";
        public const string ForestPrefabsDir = "Assets/Art/Environment/Forest/Prefabs";
        public const string PreviewScenePath = "Assets/Scenes/Art/Outdoor_Preview.unity";
        public const string GroundPrefabPath = OutDir + "/Outdoor_Ground.prefab";
        public const string TreeRingPrefabPath = OutDir + "/Outdoor_TreeRing.prefab";
        public const string ForestBeltPrefabPath = OutDir + "/Outdoor_ForestBelt.prefab";
        public const string BoundaryPrefabPath = OutDir + "/Outdoor_Boundary.prefab";
        public const string LightingPrefabPath = OutDir + "/Outdoor_Lighting.prefab";
        public const string SkyDayMatPath = OutDir + "/M_OutdoorSky_Day.mat";
        public const string SkyNightMatPath = OutDir + "/M_OutdoorSky_Night.mat";
        public const string TexturesDir = OutDir + "/Textures";
        public const string GrassDetailTexturePath = TexturesDir + "/Grass_Detail.png";
        private const string ShotDir = "Screenshots";
        private const float PreviewBaseX = 2400f;
        private static readonly Dictionary<Light, float> LanternBaseIntensity = new Dictionary<Light, float>();

        // DayNightAtmosphere presets (same values the scene uses) for the preview lighting.
        private static readonly Color DayAmbient = new Color(0.42f, 0.36f, 0.28f);
        private static readonly Color DayFog = new Color(0.32f, 0.27f, 0.20f);
        private const float DayFogDensity = 0.008f;
        private static readonly Color NightAmbient = new Color(0.10f, 0.105f, 0.14f);
        private static readonly Color NightFog = new Color(0.015f, 0.017f, 0.025f);
        private const float NightFogDensity = 0.015f;

        private struct M
        {
            public Material grass, grassDark, grassLight, bush, hill, hillFar, star, dirt, flowerYellow, flowerWhite;
        }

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

        // ------------------------------------------------------------------ menu entries

        [MenuItem("ChromaDemo/Art/Outdoor/Rebuild Outdoor Prefabs")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(MatsDir);
            AssetDatabase.Refresh();

            M mats = CreateMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                BuildGround(mats);
                BuildBoundary();
                BuildTreeRing(mats);
                BuildForestBelt(mats);
                BuildLighting(mats);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[OutdoorHomesteadBuilder] Built outdoor prefabs in " + OutDir);
        }

        [MenuItem("ChromaDemo/Art/Outdoor/Rebuild Outdoor Tree Ring Only (Walkway Openings)")]
        public static void BuildTreeRingOnly()
        {
            Directory.CreateDirectory(OutDir);
            AssetDatabase.Refresh();
            M mats = CreateMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                BuildTreeRing(mats);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[OutdoorHomesteadBuilder] Rebuilt Outdoor_TreeRing (bush openings for walkways)");
        }

        [MenuItem("ChromaDemo/Art/Outdoor/Rebuild Outdoor Preview Scene")]
        public static void BuildPreviewScene()
        {
            Scene prev = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);
            try
            {
                AssemblePreview(scene, 0f);
                EditorSceneManager.SaveScene(scene, PreviewScenePath);
                Debug.Log("[OutdoorHomesteadBuilder] Built " + PreviewScenePath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("ChromaDemo/Art/Outdoor/Capture Outdoor Preview Views")]
        public static void CapturePreviewViews()
        {
            Directory.CreateDirectory(ShotDir);
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                LanternBaseIntensity.Clear();
                AssemblePreview(temp, PreviewBaseX);
                ApplyPreviewLighting(temp, true);
                RenderShots(temp, LightCams(), "Day");
                ApplyPreviewLighting(temp, false);
                RenderShots(temp, NightCams(), "Night");
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
        }

        // ------------------------------------------------------------------ materials

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic = 0f, Color? emission = null)
        {
            string path = MatsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }

            mat.SetColor("_BaseColor", baseColor);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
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

        private static Material SkyMat(string path, Color skyTint, Color groundColor, float exposure, float atmosphere, float sunSize, float sunConvergence)
        {
            Shader shader = Shader.Find("Skybox/Procedural");
            if (shader == null)
            {
                Debug.LogWarning("[OutdoorHomesteadBuilder] Skybox/Procedural shader not found.");
                shader = Shader.Find("Skybox/Procedural");
            }
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                if (shader == null) return null;
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }
            if (shader == null) return mat;

            if (mat.HasProperty("_SkyTint")) mat.SetColor("_SkyTint", skyTint);
            if (mat.HasProperty("_GroundColor")) mat.SetColor("_GroundColor", groundColor);
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", exposure);
            if (mat.HasProperty("_AtmosphereThickness")) mat.SetFloat("_AtmosphereThickness", atmosphere);
            if (mat.HasProperty("_SunSize")) mat.SetFloat("_SunSize", sunSize);
            if (mat.HasProperty("_SunSizeConvergence")) mat.SetFloat("_SunSizeConvergence", sunConvergence);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static float Hash(int x, int y, int seed)
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFFu) / 16777216f;
        }

        private static float ValueNoise(float x, float y, int period, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int p = Mathf.Max(1, period);
            int x0 = ((xi % p) + p) % p, x1 = (x0 + 1) % p;
            int y0 = ((yi % p) + p) % p, y1 = (y0 + 1) % p;
            float a = Hash(x0, y0, seed), b = Hash(x1, y0, seed), c = Hash(x0, y1, seed), d = Hash(x1, y1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>
        /// Tileable neutral grass detail map (256x256, average ~0.82) — layered periodic value noise
        /// plus blade speckles, slightly warm-green. Multiplied by the grass materials' _BaseColor,
        /// so the same map works for the base / dark / light meadow tones.
        /// </summary>
        private static Texture2D BuildGrassDetailTexture()
        {
            Directory.CreateDirectory(TexturesDir);
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float n1 = ValueNoise(u * 4f, v * 4f, 4, 11);
                    float n2 = ValueNoise(u * 9f, v * 9f, 9, 23);
                    float n3 = ValueNoise(u * 22f, v * 22f, 22, 37);
                    float grain = Hash(x, y, 77);
                    float val = 0.80f + (n1 - 0.5f) * 0.20f + (n2 - 0.5f) * 0.14f + (n3 - 0.5f) * 0.10f + (grain - 0.5f) * 0.10f;
                    float sp = Hash(x / 2, y, 131);
                    if (sp > 0.94f) val += 0.10f;
                    else if (sp < 0.05f) val -= 0.10f;
                    val = Mathf.Clamp(val, 0.55f, 1.0f);
                    px[y * size + x] = new Color(Mathf.Clamp01(val * 1.02f), val, Mathf.Clamp01(val * 0.93f));
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(GrassDetailTexturePath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(GrassDetailTexturePath);
            TextureImporter ti = AssetImporter.GetAtPath(GrassDetailTexturePath) as TextureImporter;
            if (ti != null)
            {
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Bilinear;
                ti.maxTextureSize = 256;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 2;
                ti.alphaIsTransparency = false;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(GrassDetailTexturePath);
        }

        private static void ApplyGrassTexture(Material mat, Texture2D tex, float tiling)
        {
            if (mat == null || tex == null) return;
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            EditorUtility.SetDirty(mat);
        }

        private static M CreateMaterials()
        {
            // Day sky tuned for a calm blue horizon (less yellow/green glare than the first pass).
            SkyMat(SkyDayMatPath,
                new Color(0.44f, 0.55f, 0.78f), new Color(0.22f, 0.25f, 0.26f),
                0.85f, 0.72f, 0.045f, 4f);
            SkyMat(SkyNightMatPath,
                new Color(0.055f, 0.075f, 0.16f), new Color(0.04f, 0.05f, 0.075f),
                0.55f, 0.55f, 0.008f, 8f);

            Texture2D grassTex = BuildGrassDetailTexture();
            Material grass = Mat("M_Outdoor_Grass", new Color(0.38f, 0.52f, 0.24f), 0.04f);
            Material grassDark = Mat("M_Outdoor_GrassDark", new Color(0.30f, 0.43f, 0.21f), 0.04f);
            Material grassLight = Mat("M_Outdoor_GrassLight", new Color(0.49f, 0.59f, 0.29f), 0.04f);
            ApplyGrassTexture(grass, grassTex, 26f);   // 200 m plane -> ~7.7 m per tile
            ApplyGrassTexture(grassDark, grassTex, 5f);
            ApplyGrassTexture(grassLight, grassTex, 5f);

            return new M
            {
                grass = grass,
                grassDark = grassDark,
                grassLight = grassLight,
                bush = Mat("M_Outdoor_Bush", new Color(0.19f, 0.31f, 0.15f), 0.05f),
                hill = Mat("M_Outdoor_Hill", new Color(0.23f, 0.34f, 0.19f), 0.03f),
                hillFar = Mat("M_Outdoor_HillFar", new Color(0.33f, 0.42f, 0.34f), 0.03f),
                star = Mat("M_Outdoor_Star", new Color(0.02f, 0.02f, 0.03f), 0f, 0f, new Color(2.8f, 2.7f, 2.3f)),
                dirt = Mat("M_Outdoor_Dirt", new Color(0.38f, 0.30f, 0.20f), 0.03f),
                flowerYellow = Mat("M_Outdoor_FlowerYellow", new Color(0.96f, 0.82f, 0.30f), 0.1f),
                flowerWhite = Mat("M_Outdoor_FlowerWhite", new Color(0.95f, 0.93f, 0.86f), 0.1f),
            };
        }

        // ------------------------------------------------------------------ helpers

        private static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, bool noShadows = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            if (noShadows)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            return go;
        }

        private static GameObject SavePrefab(GameObject root, string path)
        {
            bool ok;
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
            if (!ok || asset == null) Debug.LogError("[OutdoorHomesteadBuilder] Failed to save " + path);
            else Debug.Log("[OutdoorHomesteadBuilder] Built " + path);
            Object.DestroyImmediate(root);
            return asset;
        }

        // ------------------------------------------------------------------ Outdoor_Ground

        private static void BuildGround(M M)
        {
            var root = new GameObject("Outdoor_Ground");
            Transform t = root.transform;

            // 200 x 200 m meadow, top face at y = 0.006 (just above the 160 x 160 Floor box top at y = 0,
            // covers the whole floor and a fringe beyond it so the world never ends at the floor edge).
            Prim(PrimitiveType.Plane, "Grass_Base", t, new Vector3(0f, 0.006f, 0f), new Vector3(20f, 1f, 20f), M.grass);

            // Soft colour variation patches across the 160 x 160 field (outside the core 20 x 20 yard):
            // dark / light grass tones plus a few worn dirt spots.
            var rng = new Rng(20261218u);
            Transform patches = new GameObject("Grass_Patches").transform;
            patches.SetParent(t, false);
            const int patchCount = 46;
            for (int i = 0; i < patchCount; i++)
            {
                float ang = i * Mathf.PI * 2f / patchCount + rng.Range(-0.12f, 0.12f);
                float r = rng.Range(14.5f, 78f);
                bool dirt = (i % 5 == 0);
                float d = dirt ? rng.Range(2.2f, 4.2f) : rng.Range(3.2f, 8.0f);
                float x = Mathf.Cos(ang) * r;
                float z = Mathf.Sin(ang) * r;
                float thick = 0.004f;
                Prim(PrimitiveType.Cylinder, (dirt ? "Dirt_" : "Patch_") + i.ToString("00"), patches,
                    new Vector3(x, 0.0065f + thick * 0.5f, z), new Vector3(d, thick * 0.5f, d),
                    dirt ? M.dirt : ((i % 2 == 0) ? M.grassDark : M.grassLight), new Vector3(0f, rng.Range(0f, 360f), 0f), true);
            }

            // Rolling hills beyond the 160 x 160 floor edge: near ring 92..118 m, far ring 128..160 m.
            Transform hillsNear = new GameObject("Hills_Near").transform;
            hillsNear.SetParent(t, false);
            const int nearCount = 12;
            for (int i = 0; i < nearCount; i++)
            {
                float ang = i * Mathf.PI * 2f / nearCount + rng.Range(-0.12f, 0.12f);
                float r = rng.Range(92f, 118f);
                float w = rng.Range(30f, 44f);
                float h = rng.Range(7f, 11.5f);
                float d = rng.Range(22f, 32f);
                Prim(PrimitiveType.Sphere, "Hill_Near_" + i.ToString("00"), hillsNear,
                    new Vector3(Mathf.Cos(ang) * r, -1.5f, Mathf.Sin(ang) * r), new Vector3(w, h, d), M.hill,
                    new Vector3(0f, rng.Range(0f, 360f), 0f), true);
            }

            Transform hillsFar = new GameObject("Hills_Far").transform;
            hillsFar.SetParent(t, false);
            const int farCount = 14;
            for (int i = 0; i < farCount; i++)
            {
                float ang = i * Mathf.PI * 2f / farCount + rng.Range(-0.15f, 0.15f);
                float r = rng.Range(128f, 160f);
                float w = rng.Range(58f, 82f);
                float h = rng.Range(19f, 28f);
                float d = rng.Range(44f, 62f);
                Prim(PrimitiveType.Sphere, "Hill_Far_" + i.ToString("00"), hillsFar,
                    new Vector3(Mathf.Cos(ang) * r, -3f, Mathf.Sin(ang) * r), new Vector3(w, h, d), M.hillFar,
                    new Vector3(0f, rng.Range(0f, 360f), 0f), true);
            }

            SavePrefab(root, GroundPrefabPath);
        }

        // ------------------------------------------------------------------ Outdoor_Boundary

        private static void BuildBoundary()
        {
            var root = new GameObject("Outdoor_Boundary");
            Transform t = root.transform;
            // Invisible safety rim just inside the 160 x 160 Floor edge (inner face at +-79.2 m),
            // hidden behind the forest belt, so nobody can walk off the floor into the void.
            AddBoundary(t, "Boundary_N", new Vector3(0f, 2f, 79.45f), new Vector3(162f, 4f, 0.5f));
            AddBoundary(t, "Boundary_S", new Vector3(0f, 2f, -79.45f), new Vector3(162f, 4f, 0.5f));
            AddBoundary(t, "Boundary_E", new Vector3(79.45f, 2f, 0f), new Vector3(0.5f, 4f, 162f));
            AddBoundary(t, "Boundary_W", new Vector3(-79.45f, 2f, 0f), new Vector3(0.5f, 4f, 162f));
            SavePrefab(root, BoundaryPrefabPath);
        }

        private static void AddBoundary(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = size;
        }

        // ------------------------------------------------------------------ Outdoor_TreeRing

        private static GameObject PlaceForest(Transform parent, string prefabFile, string name, float x, float z, float yaw, float scale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ForestPrefabsDir + "/" + prefabFile + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning("[OutdoorHomesteadBuilder] Missing forest prefab " + prefabFile);
                return null;
            }
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, 0f, z);
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            return go;
        }

        private static void BuildTreeRing(M M)
        {
            var root = new GameObject("Outdoor_TreeRing");
            Transform t = root.transform;
            var rng = new Rng(0xC0FFEEu);

            // Bush hedge ring just outside the old wall line (square perimeter ~11.9 m).
            // Walkway openings (see WalkwayArtBuilder): the hedge opens for the castle avenue in the
            // north (Bush_10, Bush_11, Bush_12) and for the village road in the south-south-west
            // (Bush_32, Bush_33, Bush_34). The rng draws are still consumed for the skipped bushes,
            // so every tree / rock / grass patch / stump keeps its exact previous position.
            Transform bushes = new GameObject("Bushes").transform;
            bushes.SetParent(t, false);
            const int bushCount = 46;
            for (int i = 0; i < bushCount; i++)
            {
                float ang = i * Mathf.PI * 2f / bushCount + rng.Range(-0.03f, 0.03f);
                float cs = Mathf.Abs(Mathf.Cos(ang));
                float sn = Mathf.Abs(Mathf.Sin(ang));
                float squareR = 11.9f / Mathf.Max(cs, sn);
                float x = Mathf.Cos(ang) * squareR + rng.Range(-0.3f, 0.3f);
                float z = Mathf.Sin(ang) * squareR + rng.Range(-0.3f, 0.3f);
                float d = rng.Range(1.5f, 2.5f);
                float rot = rng.Range(0f, 360f);
                if (i == 10 || i == 11 || i == 12 || i == 32 || i == 33 || i == 34) continue;
                // Sphere primitive is 1 m diameter at scale 1; squash to a low round bush.
                Prim(PrimitiveType.Sphere, "Bush_" + i.ToString("00"), bushes,
                    new Vector3(x, d * 0.30f, z), new Vector3(d * 1.25f, d * 0.9f, d * 1.25f), M.bush,
                    new Vector3(0f, rot, 0f));
            }

            Transform trees = new GameObject("Trees").transform;
            trees.SetParent(t, false);
            string[] treeKinds = { "Forest_Tree_FirTall", "Forest_Tree_FirTall", "Forest_Tree_FirTall", "Forest_Tree_Leaf", "Forest_Tree_Leaf" };
            // Inner ring (14.5..18 m): 22 trees.
            const int innerTrees = 22;
            for (int i = 0; i < innerTrees; i++)
            {
                float ang = i * Mathf.PI * 2f / innerTrees + rng.Range(-0.10f, 0.10f);
                float r = rng.Range(14.5f, 18f);
                string kind = treeKinds[(int)(rng.Next() * treeKinds.Length) % treeKinds.Length];
                PlaceForest(trees, kind, "Tree_In_" + i.ToString("00"), Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, rng.Range(0f, 360f), rng.Range(0.95f, 1.3f));
            }
            // Second ring (20..36 m): 34 bigger trees framing the yard.
            const int outerTrees = 34;
            for (int i = 0; i < outerTrees; i++)
            {
                float ang = i * Mathf.PI * 2f / outerTrees + rng.Range(-0.12f, 0.12f);
                float r = rng.Range(20f, 36f);
                string kind = treeKinds[(int)(rng.Next() * treeKinds.Length) % treeKinds.Length];
                PlaceForest(trees, kind, "Tree_Out_" + i.ToString("00"), Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, rng.Range(0f, 360f), rng.Range(1.15f, 1.6f));
            }

            Transform rocks = new GameObject("Rocks").transform;
            rocks.SetParent(t, false);
            const int rockCount = 14;
            for (int i = 0; i < rockCount; i++)
            {
                float ang = i * Mathf.PI * 2f / rockCount + rng.Range(-0.2f, 0.2f);
                float r = rng.Range(12.6f, 48f);
                string kind = (i % 3 == 0) ? "Forest_Stone_Large" : "Forest_Stone_Medium";
                PlaceForest(rocks, kind, "Rock_" + i.ToString("00"), Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, rng.Range(0f, 360f), rng.Range(0.9f, 1.35f));
            }

            Transform grass = new GameObject("GrassPatches").transform;
            grass.SetParent(t, false);
            const int grassCount = 38;
            for (int i = 0; i < grassCount; i++)
            {
                float ang = i * Mathf.PI * 2f / grassCount + rng.Range(-0.15f, 0.15f);
                float r = rng.Range(12.2f, 56f);
                string kind = (i % 2 == 0) ? "Forest_GrassPatch_A" : "Forest_GrassPatch_B";
                PlaceForest(grass, kind, "Grass_" + i.ToString("00"), Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, rng.Range(0f, 360f), rng.Range(1.0f, 1.9f));
            }

            // Small wildflower dots scattered in the meadow (decor only, no shadows).
            Transform flowers = new GameObject("Flowers").transform;
            flowers.SetParent(t, false);
            const int flowerCount = 40;
            for (int i = 0; i < flowerCount; i++)
            {
                float ang = rng.Range(0f, Mathf.PI * 2f);
                float r = rng.Range(12.6f, 52f);
                float s = rng.Range(0.16f, 0.28f);
                Prim(PrimitiveType.Sphere, "Flower_" + i.ToString("00"), flowers,
                    new Vector3(Mathf.Cos(ang) * r, s * 0.32f, Mathf.Sin(ang) * r), new Vector3(s, s * 0.8f, s),
                    (i % 2 == 0) ? M.flowerYellow : M.flowerWhite, default, true);
            }

            Transform stumps = new GameObject("Stumps").transform;
            stumps.SetParent(t, false);
            const int stumpCount = 4;
            for (int i = 0; i < stumpCount; i++)
            {
                float ang = i * Mathf.PI * 2f / stumpCount + rng.Range(-0.4f, 0.4f) + 0.5f;
                float r = rng.Range(13f, 18f);
                PlaceForest(stumps, "Forest_TreeStump", "Stump_" + i.ToString("00"), Mathf.Cos(ang) * r, Mathf.Sin(ang) * r, rng.Range(0f, 360f), rng.Range(1.0f, 1.4f));
            }

            SavePrefab(root, TreeRingPrefabPath);
        }

        // ------------------------------------------------------------------ Outdoor_ForestBelt

        private static Vector2 OnSquare(float dist, float half)
        {
            float s = half;
            float side = 4f * s;
            dist = ((dist % side) + side) % side;
            if (dist < 2f * s) return new Vector2(-s + dist, s);
            if (dist < 4f * s) return new Vector2(s, s - (dist - 2f * s));
            if (dist < 6f * s) return new Vector2(s - (dist - 4f * s), -s);
            return new Vector2(-s, -s + (dist - 6f * s));
        }

        private static void PlaceAlongSquare(Transform parent, string[] kinds, ref Rng rng, float half, int count, float sMin, float sMax, float jitter, string prefix)
        {
            float per = 4f * half;
            for (int i = 0; i < count; i++)
            {
                float d = per * (i + rng.Range(0.15f, 0.85f)) / count;
                Vector2 p = OnSquare(d, half);
                float x = p.x + rng.Range(-jitter, jitter);
                float z = p.y + rng.Range(-jitter, jitter);
                string kind = kinds[(int)(rng.Next() * kinds.Length) % kinds.Length];
                PlaceForest(parent, kind, prefix + i.ToString("00"), x, z, rng.Range(0f, 360f), rng.Range(sMin, sMax));
            }
        }

        /// <summary>
        /// Dense tree belt + bushes around the 160 x 160 m ground edge (square half 78/82/88 m):
        /// hides the floor edge and gives a wooded skyline behind the yard's inner tree ring.
        /// </summary>
        private static void BuildForestBelt(M M)
        {
            var root = new GameObject("Outdoor_ForestBelt");
            Transform t = root.transform;
            var rng = new Rng(0xBE17u);
            string[] kinds = { "Forest_Tree_FirTall", "Forest_Tree_FirTall", "Forest_Tree_FirTall", "Forest_Tree_Leaf", "Forest_Tree_Leaf" };

            Transform trees = new GameObject("BeltTrees").transform;
            trees.SetParent(t, false);
            PlaceAlongSquare(trees, kinds, ref rng, 78f, 64, 1.35f, 1.85f, 2.0f, "Belt_In_");
            PlaceAlongSquare(trees, kinds, ref rng, 88f, 48, 1.6f, 2.1f, 2.6f, "Belt_Out_");

            Transform bushes = new GameObject("BeltBushes").transform;
            bushes.SetParent(t, false);
            const int bushCount = 46;
            float per = 4f * 82f;
            for (int i = 0; i < bushCount; i++)
            {
                float d = per * (i + rng.Range(0.15f, 0.85f)) / bushCount;
                Vector2 p = OnSquare(d, 82f);
                float dia = rng.Range(2.4f, 3.6f);
                Prim(PrimitiveType.Sphere, "Bush_" + i.ToString("00"), bushes,
                    new Vector3(p.x, dia * 0.30f, p.y), new Vector3(dia * 1.25f, dia * 0.9f, dia * 1.25f), M.bush,
                    new Vector3(0f, rng.Range(0f, 360f), 0f));
            }

            SavePrefab(root, ForestBeltPrefabPath);
        }

        // ------------------------------------------------------------------ Outdoor_Lighting

        private static Light AddDirectional(Transform parent, string name, Vector3 euler, Color color, float intensity, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(euler);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows;
            if (shadows != LightShadows.None)
            {
                light.shadowStrength = 0.82f;
                light.shadowNearPlane = 0.2f;
            }
            light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        private static void BuildLighting(M M)
        {
            var root = new GameObject("Outdoor_Lighting");
            Transform t = root.transform;

            Light sun = AddDirectional(t, "Sun", new Vector3(42f, -35f, 0f), new Color(1f, 0.94f, 0.82f), 1.35f, LightShadows.Soft);
            Light moon = AddDirectional(t, "Moon", new Vector3(48f, 145f, 0f), new Color(0.58f, 0.68f, 0.92f), 0f, LightShadows.None);

            Transform starsGo = new GameObject("Stars").transform;
            starsGo.SetParent(t, false);
            var rng = new Rng(0x57A25u);
            const int starCount = 130;
            for (int i = 0; i < starCount; i++)
            {
                float y = rng.Range(0.12f, 1f);
                float az = rng.Range(0f, Mathf.PI * 2f);
                float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float radius = rng.Range(72f, 86f);
                Vector3 pos = new Vector3(Mathf.Cos(az) * ring * radius, y * radius, Mathf.Sin(az) * ring * radius);
                float s = rng.Range(0.16f, 0.36f);
                Prim(PrimitiveType.Sphere, "Star_" + i.ToString("000"), starsGo, pos, new Vector3(s, s, s), M.star, default, true);
            }
            starsGo.gameObject.SetActive(false);

            Material skyDay = AssetDatabase.LoadAssetAtPath<Material>(SkyDayMatPath);
            Material skyNight = AssetDatabase.LoadAssetAtPath<Material>(SkyNightMatPath);

            OutdoorSkyController controller = root.AddComponent<OutdoorSkyController>();
            var so = new SerializedObject(controller);
            so.FindProperty("sun").objectReferenceValue = sun;
            so.FindProperty("moon").objectReferenceValue = moon;
            so.FindProperty("stars").objectReferenceValue = starsGo.gameObject;
            so.FindProperty("skyDay").objectReferenceValue = skyDay;
            so.FindProperty("skyNight").objectReferenceValue = skyNight;
            SerializedProperty lanterns = so.FindProperty("nightLights");
            lanterns.arraySize = 0;
            so.FindProperty("transitionSeconds").floatValue = 2f;
            so.FindProperty("daySunIntensity").floatValue = 1.35f;
            so.FindProperty("nightMoonIntensity").floatValue = 0.32f;
            so.FindProperty("nightLightScale").floatValue = 1f;
            so.FindProperty("dayLightScale").floatValue = 0.3f;
            so.ApplyModifiedPropertiesWithoutUndo();

            SavePrefab(root, LightingPrefabPath);
        }

        // ------------------------------------------------------------------ preview assembly + shots

        private static readonly string[] CloneSceneRoots =
        {
            "Barn_01", "Fence_FarmEnclosure", "HomesteadProps", "ForestProps", "Farm", "Economy", "ItemShop", "CraftingTable", "Villagers",
        };

        private static void AssemblePreview(Scene scene, float offsetX)
        {
            // 1) Cloned art roots from Coop_Test (opened additively for reading if needed, then closed)
            //    — no Environment walls/ceiling.
            Scene coop = SceneManager.GetSceneByPath("Assets/Scenes/Coop_Test.unity");
            bool openedHere = false;
            if (!coop.IsValid() || !coop.isLoaded)
            {
                coop = EditorSceneManager.OpenScene("Assets/Scenes/Coop_Test.unity", OpenSceneMode.Additive);
                openedHere = true;
            }
            bool clonedScene = false;
            try
            {
                var wanted = new HashSet<string>(CloneSceneRoots);
                foreach (GameObject root in coop.GetRootGameObjects())
                {
                    if (!wanted.Contains(root.name)) continue;
                    GameObject clone = Object.Instantiate(root);
                    clone.name = root.name;
                    SceneManager.MoveGameObjectToScene(clone, scene);
                    clone.transform.position = root.transform.position + new Vector3(offsetX, 0f, 0f);
                    clonedScene = true;
                }
            }
            finally
            {
                if (openedHere && coop.IsValid() && coop.isLoaded)
                {
                    EditorSceneManager.CloseScene(coop, true);
                }
            }

            // 2) Outdoor prefabs.
            foreach (string path in new[] { GroundPrefabPath, BoundaryPrefabPath, TreeRingPrefabPath, ForestBeltPrefabPath, LightingPrefabPath })
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    Debug.LogWarning("[OutdoorHomesteadBuilder] Preview: missing " + path);
                    continue;
                }
                GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.transform.position = new Vector3(offsetX, 0f, 0f);
            }

            if (!clonedScene)
            {
                Debug.LogWarning("[OutdoorHomesteadBuilder] Preview assembled without Coop_Test art roots (scene not loaded).");
            }
        }

        private static void ApplyPreviewLighting(Scene scene, bool day)
        {
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>(day ? SkyDayMatPath : SkyNightMatPath);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = day ? DayAmbient : NightAmbient;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = day ? DayFog : NightFog;
            RenderSettings.fogDensity = day ? DayFogDensity : NightFogDensity;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = day ? 0.3f : 0.1f;

            foreach (GameObject go in scene.GetRootGameObjects())
            {
                foreach (Light l in go.GetComponentsInChildren<Light>(true))
                {
                    if (l.name == "Sun")
                    {
                        l.intensity = day ? 1.35f : 0f;
                        l.enabled = day;
                    }
                    else if (l.name == "Moon")
                    {
                        l.intensity = day ? 0f : 0.32f;
                        l.enabled = !day;
                    }
                    else if (l.name == "Stars")
                    {
                        l.gameObject.SetActive(!day);
                    }
                    else
                    {
                        // Lantern point lights: full at night, dimmed in daylight.
                        float baseIntensity;
                        if (!LanternBaseIntensity.TryGetValue(l, out baseIntensity))
                        {
                            baseIntensity = l.intensity;
                            LanternBaseIntensity[l] = baseIntensity;
                        }
                        l.intensity = baseIntensity * (day ? 0.3f : 1f);
                    }
                }
                foreach (Transform tr in go.GetComponentsInChildren<Transform>(true))
                {
                    if (tr.name == "Stars") tr.gameObject.SetActive(!day);
                }
            }
        }

        private struct Cam
        {
            public string name, file;
            public Vector3 pos, target;
            public float fov;
        }

        private static Cam[] LightCams()
        {
            return new[]
            {
                new Cam { name = "Cam_Day_01", file = "Outdoor_Day_01_Yard.png", pos = new Vector3(2.2f, 1.65f, -1.5f), target = new Vector3(-5.8f, 1.3f, 2.8f), fov = 72f },
                new Cam { name = "Cam_Day_02", file = "Outdoor_Day_02_Farm.png", pos = new Vector3(6.2f, 1.7f, -0.5f), target = new Vector3(1.0f, 0.8f, -6.5f), fov = 68f },
                new Cam { name = "Cam_Day_03", file = "Outdoor_Day_03_Stations.png", pos = new Vector3(0f, 1.7f, -3.0f), target = new Vector3(-4.2f, 1.0f, -8.6f), fov = 68f },
                new Cam { name = "Cam_Day_04", file = "Outdoor_Day_04_BarnSky.png", pos = new Vector3(-0.5f, 1.7f, -1.2f), target = new Vector3(-5.6f, 1.7f, 3.8f), fov = 68f },
                new Cam { name = "Cam_Day_05", file = "Outdoor_Day_05_Skyline.png", pos = new Vector3(-2f, 1.7f, -2f), target = new Vector3(14f, 3.2f, 14f), fov = 70f },
            };
        }

        private static Cam[] NightCams()
        {
            return new[]
            {
                new Cam { name = "Cam_Night_01", file = "Outdoor_Night_01_Yard.png", pos = new Vector3(2.2f, 1.65f, -1.5f), target = new Vector3(-5.8f, 1.3f, 2.8f), fov = 72f },
                new Cam { name = "Cam_Night_02", file = "Outdoor_Night_02_Farm.png", pos = new Vector3(6.2f, 1.7f, -0.5f), target = new Vector3(1.0f, 0.8f, -6.5f), fov = 68f },
                new Cam { name = "Cam_Night_03", file = "Outdoor_Night_03_Stations.png", pos = new Vector3(0f, 1.7f, -3.0f), target = new Vector3(-4.2f, 1.0f, -8.6f), fov = 68f },
                new Cam { name = "Cam_Night_04", file = "Outdoor_Night_04_Skyline.png", pos = new Vector3(-2f, 1.7f, -2f), target = new Vector3(14f, 3.2f, 14f), fov = 70f },
            };
        }

        private static void RenderShots(Scene scene, Cam[] cams, string _)
        {
            const int w = 1280, h = 720;
            foreach (Cam shot in cams)
            {
                var camGo = new GameObject(shot.name);
                SceneManager.MoveGameObjectToScene(camGo, scene);
                camGo.transform.position = new Vector3(shot.pos.x + PreviewBaseX, shot.pos.y, shot.pos.z);
                camGo.transform.LookAt(new Vector3(shot.target.x + PreviewBaseX, shot.target.y, shot.target.z));
                Camera cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = shot.fov;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 400f;
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.allowHDR = false;
                cam.allowMSAA = false;

                RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                RenderTexture prevActive = RenderTexture.active;
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = prevActive;
                cam.targetTexture = null;
                File.WriteAllBytes(ShotDir + "/" + shot.file, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(camGo);
                Debug.Log("[OutdoorHomesteadBuilder] Captured " + ShotDir + "/" + shot.file);
            }
        }
    }
}
