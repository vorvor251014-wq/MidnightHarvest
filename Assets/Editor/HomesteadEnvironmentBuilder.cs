using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    // Dr.animal art pass for the Coop_Test home / farm zone (after Mode A was cancelled).
    // 1) BuildAll() creates the primitive yard prop prefabs under Assets/Art/Environment/Props/:
    //    Prop_HayBale, Prop_Barrel, Prop_Crate, Prop_LanternPost, Prop_WaterTrough, Prop_Scarecrow,
    //    Prop_SignPost, Prop_FlowerPot, Prop_PathStone_A/B/C (+ materials under Materials/Props/).
    // 2) BuildPreviewScene() writes Assets/Scenes/Art/Homestead_Preview.unity: a replica of the
    //    20x20 m Coop_Test room shell (ceiling underside 4.0 m), the lowered Barn_01 at
    //    (-5.2, 0, 3.4), Fence_FarmEnclosure at origin, greybox preview plots at the FarmAreaBuilder
    //    positions and the props at their recommended Coop_Test placement.
    // 3) CapturePreviewViews() renders 4 cameras to Screenshots/Homestead_0*.png.
    // Preview content is offset by BaseX (2200) so additive renders never show objects from
    // whichever scene the editor has open. Only Assets/Art/** and Assets/Scenes/Art/** are written.
    public static class HomesteadEnvironmentBuilder
    {
        public const string PropsDir = "Assets/Art/Environment/Props";
        private const string PropMatDir = "Assets/Art/Environment/Materials/Props/";
        private const string PreviewMatDir = "Assets/Art/Environment/Materials/Preview/";
        public const string PreviewScenePath = "Assets/Scenes/Art/Homestead_Preview.unity";
        private const string ShotDir = "Screenshots";
        private const float BaseX = 2200f;

        // Proposed Coop_Test placement (for Cindy's CoopTestSceneBuilder)
        public static readonly Vector3 BarnPosition = new Vector3(-5.2f, 0f, 3.6f);
        public const float BarnYaw = 0f;

        private sealed class Mats
        {
            public Material wood, woodTrim, metal, lantern, hay, hayDark, water, stone, stoneDark, dirt, cloth, leaf, flower, pot, plank, earthLane;
            public Material roomFloor, roomWall, roomCeiling, previewSoil, previewCrop;
        }

        private static Mats CreateMaterials()
        {
            Directory.CreateDirectory(PropMatDir);
            Directory.CreateDirectory(PreviewMatDir);
            AssetDatabase.Refresh();
            var m = new Mats
            {
                wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Environment/Materials/M_Barn_WoodDoor.mat"),
                woodTrim = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Environment/Materials/M_Barn_WoodTrim.mat"),
                metal = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Environment/Materials/M_Barn_Metal.mat"),
                lantern = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Environment/Materials/M_Barn_Lantern.mat"),
                hay = Mat("M_Prop_Hay", new Color(0.72f, 0.58f, 0.22f), 0.05f, 0f, null),
                hayDark = Mat("M_Prop_HayDark", new Color(0.52f, 0.40f, 0.14f), 0.04f, 0f, null),
                water = Mat("M_Prop_Water", new Color(0.08f, 0.20f, 0.27f), 0.85f, 0f, null),
                stone = Mat("M_Prop_Stone", new Color(0.42f, 0.41f, 0.38f), 0.08f, 0f, null),
                stoneDark = Mat("M_Prop_StoneDark", new Color(0.28f, 0.28f, 0.27f), 0.06f, 0f, null),
                dirt = Mat("M_Prop_Dirt", new Color(0.25f, 0.18f, 0.12f), 0.03f, 0f, null),
                cloth = Mat("M_Prop_Cloth", new Color(0.48f, 0.13f, 0.12f), 0.03f, 0f, null),
                leaf = Mat("M_Prop_Leaf", new Color(0.22f, 0.44f, 0.20f), 0.06f, 0f, null),
                flower = Mat("M_Prop_Flower", new Color(0.85f, 0.42f, 0.30f), 0.05f, 0f, null),
                pot = Mat("M_Prop_Pot", new Color(0.55f, 0.30f, 0.20f), 0.05f, 0f, null),
                plank = Mat("M_Prop_Plank", new Color(0.46f, 0.31f, 0.17f), 0.05f, 0f, null),
                earthLane = Mat("M_Prop_EarthLane", new Color(0.31f, 0.24f, 0.16f), 0.03f, 0f, null),
                roomFloor = Mat("M_Prop_RoomFloor", new Color(0.22f, 0.23f, 0.26f), 0.05f, 0f, null),
                roomWall = Mat("M_Prop_RoomWall", new Color(0.27f, 0.26f, 0.25f), 0.05f, 0f, null),
                roomCeiling = Mat("M_Prop_RoomCeiling", new Color(0.15f, 0.15f, 0.17f), 0.05f, 0f, null),
                previewSoil = LoadOrCreate(PreviewMatDir + "M_Preview_Soil.mat", new Color(0.34f, 0.24f, 0.15f)),
                previewCrop = LoadOrCreate(PreviewMatDir + "M_Preview_Crop.mat", new Color(0.35f, 0.62f, 0.25f)),
            };
            if (m.wood == null || m.woodTrim == null || m.metal == null || m.lantern == null)
            {
                Debug.LogError("[HomesteadEnvironmentBuilder] Missing Barn materials under Assets/Art/Environment/Materials");
            }

            // Prefer the warm Home palette for the preview room replica once it exists.
            Material homeFloor = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Home/M_HomeFloor.mat");
            if (homeFloor != null) m.roomFloor = homeFloor;
            Material homeWall = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Home/M_HomeWall.mat");
            if (homeWall != null) m.roomWall = homeWall;
            Material homeCeiling = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Home/M_HomeCeiling.mat");
            if (homeCeiling != null) m.roomCeiling = homeCeiling;

            return m;
        }

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic, Color? emission)
        {
            string path = PropMatDir + name + ".mat";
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
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material LoadOrCreate(string path, Color c)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ------------------------------------------------------------------ menu entries

        [MenuItem("ChromaDemo/Art/Homestead/Rebuild Yard Prop Prefabs")]
        public static void BuildAll()
        {
            Mats m = CreateMaterials();
            Directory.CreateDirectory(PropsDir);
            AssetDatabase.Refresh();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                Save(BuildHayBale(m), "Prop_HayBale");
                Save(BuildBarrel(m), "Prop_Barrel");
                Save(BuildCrate(m), "Prop_Crate");
                Save(BuildLanternPost(m), "Prop_LanternPost");
                Save(BuildWaterTrough(m), "Prop_WaterTrough");
                Save(BuildScarecrow(m), "Prop_Scarecrow");
                Save(BuildSignPost(m), "Prop_SignPost");
                Save(BuildFlowerPot(m), "Prop_FlowerPot");
                Save(BuildPathStone("Prop_PathStone_A", PrimitiveType.Cylinder, 0.72f, 0.035f, 0f, m.stone), "Prop_PathStone_A");
                Save(BuildPathStone("Prop_PathStone_B", PrimitiveType.Cube, 0.62f, 0.035f, 0.56f, m.stoneDark), "Prop_PathStone_B");
                Save(BuildPathStone("Prop_PathStone_C", PrimitiveType.Cylinder, 0.56f, 0.035f, 0f, m.stoneDark), "Prop_PathStone_C");
                Save(BuildDirtPatch(m), "Prop_FarmDirtPatch");
                Save(BuildBarnPorch(m), "Prop_BarnPorch");
                Save(BuildYardLane(m), "Prop_YardLane");
                Save(BuildBench(m), "Prop_Bench");
                Save(BuildHandCart(m), "Prop_HandCart");
                Save(BuildPottedTree(m), "Prop_PottedTree");
                Save(BuildWoodStack(m), "Prop_WoodStack");
                Save(BuildWallWainscot(m), "Prop_WallWainscot_4m");
                Save(BuildFarmSignArrow(m), "Prop_FarmSignArrow");
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[HomesteadEnvironmentBuilder] Built yard props in " + PropsDir);
        }

        [MenuItem("ChromaDemo/Art/Homestead/Rebuild Homestead Preview Scene")]
        public static void BuildPreviewScene()
        {
            Mats m = CreateMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);
            try
            {
                ConfigurePreviewAmbient();
                AddPreviewContent(scene, m);
                EditorSceneManager.SaveScene(scene, PreviewScenePath);
                Debug.Log("[HomesteadEnvironmentBuilder] Built " + PreviewScenePath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("ChromaDemo/Art/Homestead/Capture Homestead Preview Views")]
        public static void CapturePreviewViews()
        {
            Directory.CreateDirectory(ShotDir);
            Mats m = CreateMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                ConfigurePreviewAmbient();
                AddPreviewContent(temp, m);
                const int w = 1280, h = 720;
                for (int i = 0; i < Shots.Length; i++)
                {
                    Camera cam = null;
                    foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (c.name == Shots[i].camera) { cam = c; break; }
                    }

                    if (cam == null) { Debug.LogError("[HomesteadEnvironmentBuilder] No camera " + Shots[i].camera); continue; }
                    RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                    RenderTexture prevActive = RenderTexture.active;
                    RenderTexture prevTarget = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prevActive;
                    cam.targetTexture = prevTarget;
                    File.WriteAllBytes(ShotDir + "/" + Shots[i].file, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Debug.Log("[HomesteadEnvironmentBuilder] Captured " + ShotDir + "/" + Shots[i].file);
                }
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
        }

        // ------------------------------------------------------------------ preview

        private struct Shot
        {
            public string camera, file;
            public Vector3 pos, target;
            public float fov;
        }

        private static readonly Shot[] Shots =
        {
            new Shot { camera = "Preview_Camera_Homestead_Overview", file = "Homestead_01_Overview.png", pos = new Vector3(6.4f, 3.55f, 2.6f), target = new Vector3(-2.4f, 0.5f, -2.6f), fov = 72f },
            new Shot { camera = "Preview_Camera_Homestead_BarnFront", file = "Homestead_02_BarnFront.png", pos = new Vector3(-5.2f, 1.65f, -3.0f), target = new Vector3(-5.2f, 1.2f, 0.4f), fov = 62f },
            new Shot { camera = "Preview_Camera_Homestead_FarmGate", file = "Homestead_03_FarmGate.png", pos = new Vector3(2.5f, 1.62f, -1.9f), target = new Vector3(2.5f, 0.55f, -6.4f), fov = 62f },
            new Shot { camera = "Preview_Camera_Homestead_YardFromWest", file = "Homestead_04_YardFromWest.png", pos = new Vector3(-8.6f, 3.6f, -3.4f), target = new Vector3(1.6f, 0.4f, -1.4f), fov = 72f },
            new Shot { camera = "Preview_Camera_Homestead_NorthEast", file = "Homestead_05_NorthEast.png", pos = new Vector3(0.6f, 3.55f, 1.2f), target = new Vector3(8.4f, 0.8f, 8.3f), fov = 70f },
            new Shot { camera = "Preview_Camera_Homestead_SouthEast", file = "Homestead_06_SouthEast.png", pos = new Vector3(7.4f, 3.6f, -5.2f), target = new Vector3(9.35f, 0.1f, -9.0f), fov = 60f },
        };

        // prop placements inside the room (x, y, z, yaw degrees)
        private struct Placement
        {
            public string prop;
            public float x, y, z, yaw;
        }

        private static readonly Placement[] Placings =
        {
            // dirt patch under / around the farm enclosure (flat, no collider)
            new Placement { prop = "Prop_FarmDirtPatch", x = 4.00f, y = 0.004f, z = -7.55f, yaw = 0f },
            // path stones: barn front door (-5.2, 0.6) -> farm gate (2.5, -5.8)
            new Placement { prop = "Prop_PathStone_A", x = -5.15f, y = 0f, z = 0.02f, yaw = 10f },
            new Placement { prop = "Prop_PathStone_B", x = -4.95f, y = 0f, z = -0.85f, yaw = 15f },
            new Placement { prop = "Prop_PathStone_A", x = -4.45f, y = 0f, z = -1.65f, yaw = 40f },
            new Placement { prop = "Prop_PathStone_C", x = -3.65f, y = 0f, z = -2.25f, yaw = 0f },
            new Placement { prop = "Prop_PathStone_B", x = -2.70f, y = 0f, z = -2.80f, yaw = -20f },
            new Placement { prop = "Prop_PathStone_A", x = -1.70f, y = 0f, z = -3.25f, yaw = 15f },
            new Placement { prop = "Prop_PathStone_C", x = -0.65f, y = 0f, z = -3.65f, yaw = 0f },
            new Placement { prop = "Prop_PathStone_B", x = 0.40f, y = 0f, z = -4.05f, yaw = 25f },
            new Placement { prop = "Prop_PathStone_A", x = 1.35f, y = 0f, z = -4.55f, yaw = 0f },
            new Placement { prop = "Prop_PathStone_C", x = 1.40f, y = 0f, z = -5.15f, yaw = 0f },
            new Placement { prop = "Prop_PathStone_B", x = 1.50f, y = 0f, z = -5.85f, yaw = 0f },
            // barn front wall (barn at z = 3.6: wall z = 0.6, foundation ledge z = 0.4)
            new Placement { prop = "Prop_HayBale", x = -8.30f, y = 0f, z = 6.90f, yaw = 0f },
            new Placement { prop = "Prop_Crate", x = -2.95f, y = 0f, z = 0.02f, yaw = 8f },
            new Placement { prop = "Prop_Crate", x = -2.95f, y = 0.75f, z = 0.02f, yaw = -11f },
            new Placement { prop = "Prop_Barrel", x = -1.95f, y = 0f, z = 0.07f, yaw = 0f },
            new Placement { prop = "Prop_Barrel", x = -0.80f, y = 0f, z = 0.06f, yaw = 20f },
            new Placement { prop = "Prop_FlowerPot", x = -6.62f, y = 0f, z = -0.68f, yaw = 0f },
            new Placement { prop = "Prop_FlowerPot", x = -3.80f, y = 0f, z = 0.17f, yaw = 0f },
            // barn east side (foundation ledge to x = -1.0): hay bales + trough
            new Placement { prop = "Prop_HayBale", x = -0.70f, y = 0f, z = 1.05f, yaw = 90f },
            new Placement { prop = "Prop_HayBale", x = -0.70f, y = 0f, z = 2.00f, yaw = 90f },
            new Placement { prop = "Prop_HayBale", x = -0.70f, y = 0.5f, z = 1.52f, yaw = 90f },
            new Placement { prop = "Prop_WaterTrough", x = -0.72f, y = 0f, z = 3.30f, yaw = 90f },
            // yard between barn, gate and farm
            new Placement { prop = "Prop_LanternPost", x = -4.35f, y = 0f, z = -2.95f, yaw = 0f },
            new Placement { prop = "Prop_LanternPost", x = 0.45f, y = 0f, z = -5.25f, yaw = 0f },
            new Placement { prop = "Prop_SignPost", x = 3.72f, y = 0f, z = -5.05f, yaw = 90f },
            new Placement { prop = "Prop_Scarecrow", x = -1.35f, y = 0f, z = -7.00f, yaw = 90f },
            // zone art pass round 2: wooden porch in front of the barn door, packed-earth lane barn -> gate
            new Placement { prop = "Prop_BarnPorch", x = -5.20f, y = 0.001f, z = -0.30f, yaw = 0f },
            new Placement { prop = "Prop_YardLane", x = 0f, y = 0f, z = 0f, yaw = 0f },
            // extra decor: bench, hand cart, potted trees, firewood stack, wall wainscot panels
            new Placement { prop = "Prop_Bench", x = 6.40f, y = 0f, z = -5.40f, yaw = 180f },
            new Placement { prop = "Prop_HandCart", x = 1.05f, y = 0f, z = 5.00f, yaw = 8f },
            new Placement { prop = "Prop_PottedTree", x = -0.15f, y = 0f, z = -5.15f, yaw = 0f },
            new Placement { prop = "Prop_PottedTree", x = 4.15f, y = 0f, z = -5.15f, yaw = 45f },
            new Placement { prop = "Prop_PottedTree", x = 9.20f, y = 0f, z = 1.90f, yaw = 0f },
            new Placement { prop = "Prop_WoodStack", x = -8.90f, y = 0f, z = -2.60f, yaw = 0f },
            new Placement { prop = "Prop_WallWainscot_4m", x = -6.50f, y = 0f, z = 9.95f, yaw = 0f },
            new Placement { prop = "Prop_WallWainscot_4m", x = -2.50f, y = 0f, z = 9.95f, yaw = 0f },
            new Placement { prop = "Prop_WallWainscot_4m", x = 9.95f, y = 0f, z = 3.00f, yaw = 90f },
            // wayfinding for the real farm entrance (west opening): glowing arrow signs pointing west
            new Placement { prop = "Prop_FarmSignArrow", x = 3.05f, y = 0f, z = -5.35f, yaw = 0f },
            new Placement { prop = "Prop_FarmSignArrow", x = -1.45f, y = 0f, z = -6.20f, yaw = 0f },
        };

        // Supercyan Free Forest Sample integration (prefabs built by ForestAssetIntegrator under Forest/Prefabs)
        private const string ForestPrefabsDir = "Assets/Art/Environment/Forest/Prefabs";

        private static readonly Placement[] ForestPlacings =
        {
            // trees (wall corners, canopies kept clear of walls/ceiling)
            new Placement { prop = "Forest_Tree_FirTall", x = -8.70f, y = 0f, z = 8.65f, yaw = 20f },
            new Placement { prop = "Forest_Tree_Leaf", x = 8.85f, y = 0f, z = 8.45f, yaw = 0f },
            new Placement { prop = "Forest_Tree_FirTall", x = -8.85f, y = 0f, z = -8.60f, yaw = 70f },
            new Placement { prop = "Forest_Tree_Leaf", x = 5.80f, y = 0f, z = 8.55f, yaw = 250f },
            // stumps
            new Placement { prop = "Forest_TreeStump", x = 9.25f, y = 0f, z = -8.85f, yaw = 0f },
            new Placement { prop = "Forest_TreeStump", x = 7.05f, y = 0f, z = 0.95f, yaw = 35f },
            // stones
            new Placement { prop = "Forest_Stone_Large", x = 8.95f, y = 0f, z = 6.55f, yaw = 15f },
            new Placement { prop = "Forest_Stone_Medium", x = -9.50f, y = 0f, z = -1.15f, yaw = 0f },
            new Placement { prop = "Forest_Stone_Medium", x = 2.35f, y = 0f, z = 9.45f, yaw = 60f },
            new Placement { prop = "Forest_Stone_Medium", x = 9.35f, y = 0f, z = -4.60f, yaw = 130f },
            // road sign
            new Placement { prop = "Forest_RoadSign", x = 8.85f, y = 0f, z = 4.75f, yaw = 200f },
            // grass patches (no collider)
            new Placement { prop = "Forest_GrassPatch_A", x = -9.55f, y = 0f, z = 8.20f, yaw = 0f },
            new Placement { prop = "Forest_GrassPatch_B", x = -7.90f, y = 0f, z = 9.40f, yaw = 40f },
            new Placement { prop = "Forest_GrassPatch_A", x = 9.55f, y = 0f, z = 7.60f, yaw = 15f },
            new Placement { prop = "Forest_GrassPatch_B", x = 0.90f, y = 0f, z = 9.50f, yaw = 80f },
            new Placement { prop = "Forest_GrassPatch_A", x = 4.20f, y = 0f, z = 9.45f, yaw = 20f },
            new Placement { prop = "Forest_GrassPatch_B", x = 6.60f, y = 0f, z = 9.30f, yaw = 130f },
            new Placement { prop = "Forest_GrassPatch_A", x = 9.50f, y = 0f, z = -7.60f, yaw = 60f },
            new Placement { prop = "Forest_GrassPatch_B", x = 9.30f, y = 0f, z = -6.20f, yaw = 0f },
            new Placement { prop = "Forest_GrassPatch_A", x = 8.95f, y = 0f, z = -9.55f, yaw = 30f },
            new Placement { prop = "Forest_GrassPatch_B", x = -9.50f, y = 0f, z = -7.30f, yaw = 110f },
            new Placement { prop = "Forest_GrassPatch_A", x = -9.35f, y = 0f, z = -5.60f, yaw = 45f },
            // mushrooms (no collider)
            new Placement { prop = "Forest_Mushroom_RedSmall", x = 9.50f, y = 0f, z = -7.90f, yaw = 0f },
            new Placement { prop = "Forest_Mushroom_BlueBig", x = 8.78f, y = 0f, z = -9.45f, yaw = 0f },
            new Placement { prop = "Forest_Mushroom_RedSmall", x = -9.55f, y = 0f, z = -3.90f, yaw = 0f },
            new Placement { prop = "Forest_Mushroom_RedSmall", x = -9.40f, y = 0f, z = 7.75f, yaw = 0f },
            new Placement { prop = "Forest_Mushroom_BlueBig", x = 8.70f, y = 0f, z = 9.50f, yaw = 0f },
            new Placement { prop = "Forest_Mushroom_RedSmall", x = 3.40f, y = 0f, z = 9.60f, yaw = 0f },
        };

        private static void ConfigurePreviewAmbient()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.105f, 0.14f);
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.15f;
        }

        private static void AddPreviewContent(Scene scene, Mats m)
        {
            Vector3 o = new Vector3(BaseX, 0f, 0f);

            // 20 x 20 m room shell replica (ceiling underside 4.0)
            Box("Preview_Room_Floor", null, o + new Vector3(0f, -0.25f, 0f), new Vector3(21f, 0.5f, 21f), m.roomFloor);
            Box("Preview_Room_Ceiling", null, o + new Vector3(0f, 4.15f, 0f), new Vector3(21f, 0.3f, 21f), m.roomCeiling);
            Box("Preview_Room_Wall_N", null, o + new Vector3(0f, 2f, 10.25f), new Vector3(21f, 4.5f, 0.5f), m.roomWall);
            Box("Preview_Room_Wall_S", null, o + new Vector3(0f, 2f, -10.25f), new Vector3(21f, 4.5f, 0.5f), m.roomWall);
            Box("Preview_Room_Wall_E", null, o + new Vector3(10.25f, 2f, 0f), new Vector3(0.5f, 4.5f, 21f), m.roomWall);
            Box("Preview_Room_Wall_W", null, o + new Vector3(-10.25f, 2f, 0f), new Vector3(0.5f, 4.5f, 21f), m.roomWall);

            // room lights matching Coop_Test's Lighting/*
            MakePointLight("Preview_Light_CeilingWarm", o + new Vector3(0f, 3.45f, 0f), new Color(1f, 0.72f, 0.45f), 26f, 20f);
            MakePointLight("Preview_Light_AccentCyan", o + new Vector3(6.2f, 3.2f, -6f), new Color(0.42f, 0.75f, 1f), 10f, 11f);
            MakePointLight("Preview_Light_AccentEmber", o + new Vector3(3.2f, 3.2f, 4.2f), new Color(1f, 0.46f, 0.3f), 8f, 9f);

            // fence enclosure + lowered barn
            Inst("Assets/Art/Environment/Fence_FarmEnclosure.prefab", scene, "Fence_FarmEnclosure", o, Vector3.zero);
            Inst(BarnPrefabBuilder.PrefabPath, scene, "Barn_01", o + BarnPosition, new Vector3(0f, BarnYaw, 0f));

            // greybox reference plots at FarmAreaBuilder positions
            for (int i = 0; i < FarmAreaBuilder.PlotRows * FarmAreaBuilder.PlotColumns; i++)
            {
                Vector3 p = FarmAreaBuilder.PlotPosition(i);
                Box("Preview_Plot_" + i + "_Soil", null, o + p + new Vector3(0f, FarmAreaBuilder.SoilHeight * 0.5f, 0f),
                    new Vector3(FarmAreaBuilder.PlotSize, FarmAreaBuilder.SoilHeight, FarmAreaBuilder.PlotSize), m.previewSoil);
                Box("Preview_Plot_" + i + "_Crop", null, o + p + new Vector3(0f, FarmAreaBuilder.SoilHeight + 0.15f, 0f),
                    new Vector3(FarmAreaBuilder.CropWidth, 0.3f, FarmAreaBuilder.CropWidth), m.previewCrop);
            }

            // yard props
            for (int i = 0; i < Placings.Length; i++)
            {
                Placement pl = Placings[i];
                Inst(PropsDir + "/" + pl.prop + ".prefab", scene, "Preview_" + pl.prop + "_" + (i + 1),
                    o + new Vector3(pl.x, pl.y, pl.z), new Vector3(0f, pl.yaw, 0f));
            }

            // Supercyan forest pack prefabs (if the integration has been built)
            for (int i = 0; i < ForestPlacings.Length; i++)
            {
                Placement pl = ForestPlacings[i];
                Inst(ForestPrefabsDir + "/" + pl.prop + ".prefab", scene, "Preview_" + pl.prop + "_" + (i + 1),
                    o + new Vector3(pl.x, pl.y, pl.z), new Vector3(0f, pl.yaw, 0f));
            }

            // cameras
            for (int i = 0; i < Shots.Length; i++)
            {
                var camGo = new GameObject(Shots[i].camera);
                camGo.transform.position = o + Shots[i].pos;
                camGo.transform.LookAt(o + Shots[i].target);
                Camera cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = Shots[i].fov;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 80f;
                cam.depth = -20f - i;
            }
        }

        private static void MakePointLight(string name, Vector3 pos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static void Inst(string path, Scene scene, string name, Vector3 pos, Vector3 euler)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("[HomesteadEnvironmentBuilder] Missing prefab " + path);
                return;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = name;
            go.transform.position = pos;
            go.transform.eulerAngles = euler;
        }

        // ------------------------------------------------------------------ helpers

        private static void Save(GameObject root, string name)
        {
            PrefabUtility.SaveAsPrefabAsset(root, PropsDir + "/" + name + ".prefab");
            Object.DestroyImmediate(root);
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat,
            bool collider = false, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Cyl(string name, Transform parent, Vector3 pos, float diameter, float height, Material mat,
            Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static BoxCollider Blocker(GameObject root, Vector3 center, Vector3 size)
        {
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return box;
        }

        // ------------------------------------------------------------------ props

        private static GameObject BuildHayBale(Mats m)
        {
            var root = new GameObject("Prop_HayBale");
            Blocker(root, new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.5f, 0.55f));
            Box("Body", root.transform, new Vector3(0f, 0.25f, 0f), new Vector3(0.9f, 0.5f, 0.55f), m.hay);
            Box("Strap_L", root.transform, new Vector3(-0.25f, 0.25f, 0f), new Vector3(0.045f, 0.51f, 0.56f), m.hayDark);
            Box("Strap_R", root.transform, new Vector3(0.25f, 0.25f, 0f), new Vector3(0.045f, 0.51f, 0.56f), m.hayDark);
            Box("Crown", root.transform, new Vector3(0f, 0.505f, 0f), new Vector3(0.5f, 0.03f, 0.5f), m.hayDark);
            return root;
        }

        private static GameObject BuildBarrel(Mats m)
        {
            var root = new GameObject("Prop_Barrel");
            Blocker(root, new Vector3(0f, 0.425f, 0f), new Vector3(0.62f, 0.85f, 0.62f));
            Cyl("Body", root.transform, new Vector3(0f, 0.425f, 0f), 0.62f, 0.85f, m.wood);
            Cyl("Band_Low", root.transform, new Vector3(0f, 0.16f, 0f), 0.65f, 0.07f, m.metal);
            Cyl("Band_High", root.transform, new Vector3(0f, 0.69f, 0f), 0.65f, 0.07f, m.metal);
            Cyl("Lid", root.transform, new Vector3(0f, 0.855f, 0f), 0.52f, 0.03f, m.woodTrim);
            return root;
        }

        private static GameObject BuildCrate(Mats m)
        {
            var root = new GameObject("Prop_Crate");
            Blocker(root, new Vector3(0f, 0.375f, 0f), new Vector3(0.75f, 0.75f, 0.75f));
            Box("Body", root.transform, new Vector3(0f, 0.375f, 0f), new Vector3(0.74f, 0.74f, 0.74f), m.wood);
            for (int i = 0; i < 4; i++)
            {
                float x = (i == 0 || i == 3) ? -0.36f : 0.36f;
                float z = (i < 2) ? -0.36f : 0.36f;
                Box("Post_" + (i + 1), root.transform, new Vector3(x, 0.375f, z), new Vector3(0.07f, 0.77f, 0.07f), m.woodTrim);
            }

            Box("Rim_Top_F", root.transform, new Vector3(0f, 0.71f, -0.36f), new Vector3(0.79f, 0.07f, 0.07f), m.woodTrim);
            Box("Rim_Top_B", root.transform, new Vector3(0f, 0.71f, 0.36f), new Vector3(0.79f, 0.07f, 0.07f), m.woodTrim);
            Box("Rim_Top_L", root.transform, new Vector3(-0.36f, 0.71f, 0f), new Vector3(0.07f, 0.07f, 0.79f), m.woodTrim);
            Box("Rim_Top_R", root.transform, new Vector3(0.36f, 0.71f, 0f), new Vector3(0.07f, 0.07f, 0.79f), m.woodTrim);
            return root;
        }

        private static GameObject BuildLanternPost(Mats m)
        {
            var root = new GameObject("Prop_LanternPost");
            Blocker(root, new Vector3(0f, 1.1f, 0f), new Vector3(0.16f, 2.2f, 0.16f));
            Box("Pole", root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.11f, 2.2f, 0.11f), m.woodTrim);
            Box("Foot", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.3f, 0.16f, 0.3f), m.stoneDark);
            Box("Arm", root.transform, new Vector3(0f, 2.1f, 0.22f), new Vector3(0.06f, 0.06f, 0.48f), m.metal);
            Box("Hook", root.transform, new Vector3(0f, 2.02f, 0.42f), new Vector3(0.03f, 0.14f, 0.03f), m.metal);
            Box("Lantern_Cap", root.transform, new Vector3(0f, 1.90f, 0.42f), new Vector3(0.2f, 0.05f, 0.2f), m.metal);
            Box("Lantern_Body", root.transform, new Vector3(0f, 1.78f, 0.42f), new Vector3(0.14f, 0.2f, 0.14f), m.lantern);
            Box("Lantern_Base", root.transform, new Vector3(0f, 1.67f, 0.42f), new Vector3(0.18f, 0.04f, 0.18f), m.metal);

            GameObject lightGo = new GameObject("Light");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.8f, 0.42f);
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.78f, 0.5f);
            l.intensity = 2.2f;
            l.range = 5f;
            l.shadows = LightShadows.None;
            return root;
        }

        private static GameObject BuildWaterTrough(Mats m)
        {
            var root = new GameObject("Prop_WaterTrough");
            Blocker(root, new Vector3(0f, 0.25f, 0f), new Vector3(1.4f, 0.5f, 0.5f));
            Box("Body", root.transform, new Vector3(0f, 0.225f, 0f), new Vector3(1.36f, 0.45f, 0.46f), m.stoneDark);
            Box("Rim_FL", root.transform, new Vector3(0f, 0.45f, -0.25f), new Vector3(1.46f, 0.1f, 0.08f), m.woodTrim);
            Box("Rim_FR", root.transform, new Vector3(0f, 0.45f, 0.25f), new Vector3(1.46f, 0.1f, 0.08f), m.woodTrim);
            Box("Rim_L", root.transform, new Vector3(-0.7f, 0.45f, 0f), new Vector3(0.08f, 0.1f, 0.5f), m.woodTrim);
            Box("Rim_R", root.transform, new Vector3(0.7f, 0.45f, 0f), new Vector3(0.08f, 0.1f, 0.5f), m.woodTrim);
            Box("Water", root.transform, new Vector3(0f, 0.44f, 0f), new Vector3(1.3f, 0.04f, 0.38f), m.water);
            return root;
        }

        private static GameObject BuildScarecrow(Mats m)
        {
            var root = new GameObject("Prop_Scarecrow");
            Blocker(root, new Vector3(0f, 0.95f, 0f), new Vector3(0.5f, 1.9f, 0.3f));
            Box("Post", root.transform, new Vector3(0f, 0.9f, 0f), new Vector3(0.1f, 1.8f, 0.1f), m.woodTrim);
            Box("Crossbar", root.transform, new Vector3(0f, 1.32f, 0f), new Vector3(1.3f, 0.08f, 0.08f), m.woodTrim);
            Box("Shirt", root.transform, new Vector3(0f, 1.2f, 0.03f), new Vector3(0.52f, 0.5f, 0.24f), m.cloth);
            Box("Sleeve_L", root.transform, new Vector3(-0.48f, 1.32f, 0f), new Vector3(0.22f, 0.16f, 0.16f), m.cloth);
            Box("Sleeve_R", root.transform, new Vector3(0.48f, 1.32f, 0f), new Vector3(0.22f, 0.16f, 0.16f), m.cloth);
            Box("Straw_L", root.transform, new Vector3(-0.64f, 1.32f, 0f), new Vector3(0.12f, 0.1f, 0.1f), m.hay);
            Box("Straw_R", root.transform, new Vector3(0.64f, 1.32f, 0f), new Vector3(0.12f, 0.1f, 0.1f), m.hay);
            Box("Head", root.transform, new Vector3(0f, 1.62f, 0.02f), new Vector3(0.3f, 0.3f, 0.28f), m.hay);
            Box("Hat_Brim", root.transform, new Vector3(0f, 1.79f, 0.02f), new Vector3(0.52f, 0.05f, 0.5f), m.hayDark);
            Box("Hat_Crown", root.transform, new Vector3(0f, 1.9f, 0.02f), new Vector3(0.26f, 0.18f, 0.26f), m.hayDark);
            return root;
        }

        private static GameObject BuildSignPost(Mats m)
        {
            var root = new GameObject("Prop_SignPost");
            Blocker(root, new Vector3(0f, 0.82f, 0f), new Vector3(0.86f, 1.64f, 0.14f));
            Box("Post", root.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0.09f, 1.5f, 0.09f), m.woodTrim);
            Box("Board", root.transform, new Vector3(0f, 1.28f, 0.02f), new Vector3(0.86f, 0.34f, 0.06f), m.wood);
            Box("Trim_Top", root.transform, new Vector3(0f, 1.47f, 0.02f), new Vector3(0.92f, 0.05f, 0.08f), m.woodTrim);
            Box("Trim_Bottom", root.transform, new Vector3(0f, 1.09f, 0.02f), new Vector3(0.92f, 0.05f, 0.08f), m.woodTrim);
            Box("Emblem", root.transform, new Vector3(0f, 1.28f, 0.055f), new Vector3(0.12f, 0.12f, 0.03f), m.metal, false, new Vector3(0f, 0f, 45f));
            return root;
        }

        private static GameObject BuildFlowerPot(Mats m)
        {
            var root = new GameObject("Prop_FlowerPot");
            Blocker(root, new Vector3(0f, 0.22f, 0f), new Vector3(0.44f, 0.44f, 0.44f));
            Box("Pot", root.transform, new Vector3(0f, 0.2f, 0f), new Vector3(0.42f, 0.4f, 0.42f), m.pot);
            Box("Pot_Rim", root.transform, new Vector3(0f, 0.41f, 0f), new Vector3(0.48f, 0.06f, 0.48f), m.pot);
            Box("Bush", root.transform, new Vector3(0f, 0.56f, 0f), new Vector3(0.46f, 0.26f, 0.46f), m.leaf);
            Box("Bush_Top", root.transform, new Vector3(0f, 0.72f, 0f), new Vector3(0.3f, 0.14f, 0.3f), m.leaf);
            Box("Flower_1", root.transform, new Vector3(-0.14f, 0.7f, 0.1f), new Vector3(0.09f, 0.09f, 0.09f), m.flower);
            Box("Flower_2", root.transform, new Vector3(0.13f, 0.68f, -0.1f), new Vector3(0.09f, 0.09f, 0.09f), m.flower);
            Box("Flower_3", root.transform, new Vector3(0.02f, 0.82f, 0.04f), new Vector3(0.08f, 0.08f, 0.08f), m.flower);
            return root;
        }

        private static GameObject BuildDirtPatch(Mats m)
        {
            var root = new GameObject("Prop_FarmDirtPatch");
            Box("Dirt", root.transform, Vector3.zero, new Vector3(10.2f, 0.008f, 4.9f), m.dirt);
            return root;
        }

        private static GameObject BuildBarnPorch(Mats m)
        {
            var root = new GameObject("Prop_BarnPorch");
            // 5 planks across X (3.2 m wide, 1.45 m deep), no collider
            for (int i = 0; i < 5; i++)
            {
                float x = -1.28f + i * 0.64f;
                Box("Plank_" + (i + 1), root.transform, new Vector3(x, 0.02f, 0f),
                    new Vector3(0.6f, 0.04f, 1.45f), i % 2 == 0 ? m.plank : m.wood);
            }

            Box("Front_Lip", root.transform, new Vector3(0f, 0.025f, -0.735f), new Vector3(3.3f, 0.05f, 0.09f), m.woodTrim);
            Box("Edge_L", root.transform, new Vector3(-1.63f, 0.03f, 0f), new Vector3(0.06f, 0.05f, 1.5f), m.woodTrim);
            Box("Edge_R", root.transform, new Vector3(1.63f, 0.03f, 0f), new Vector3(0.06f, 0.05f, 1.5f), m.woodTrim);
            return root;
        }

        private static GameObject BuildYardLane(Mats m)
        {
            var root = new GameObject("Prop_YardLane");
            // Both lane segments are in ROOM coordinates for Barn at (-5.2, 0, 3.6) and Gate_North (2.5, -5.8):
            // place the prefab at (0,0,0) yaw 0. Flat (top y = 0.006), no collider.
            Box("Lane_South", root.transform, new Vector3(-5.20f, 0.003f, -1.72f), new Vector3(1.5f, 0.006f, 4.3f), m.earthLane);
            Box("Lane_Diagonal", root.transform, new Vector3(-1.35f, 0.003f, -4.83f), new Vector3(7.95f, 0.006f, 1.5f),
                m.earthLane, false, new Vector3(0f, 13.1f, 0f));
            return root;
        }

        private static GameObject BuildBench(Mats m)
        {
            var root = new GameObject("Prop_Bench");
            Blocker(root, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.9f, 0.52f));
            Box("Seat", root.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.08f, 0.44f), m.plank);
            Box("Seat_Trim_F", root.transform, new Vector3(0f, 0.45f, -0.22f), new Vector3(1.52f, 0.1f, 0.05f), m.woodTrim);
            Box("Back", root.transform, new Vector3(0f, 0.78f, 0.19f), new Vector3(1.5f, 0.42f, 0.07f), m.plank);
            Box("Back_Top", root.transform, new Vector3(0f, 1.0f, 0.19f), new Vector3(1.56f, 0.08f, 0.1f), m.woodTrim);
            Box("Leg_L", root.transform, new Vector3(-0.62f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.4f), m.woodTrim);
            Box("Leg_R", root.transform, new Vector3(0.62f, 0.22f, 0f), new Vector3(0.08f, 0.44f, 0.4f), m.woodTrim);
            Box("BackPost_L", root.transform, new Vector3(-0.62f, 0.62f, 0.2f), new Vector3(0.07f, 0.6f, 0.07f), m.woodTrim);
            Box("BackPost_R", root.transform, new Vector3(0.62f, 0.62f, 0.2f), new Vector3(0.07f, 0.6f, 0.07f), m.woodTrim);
            return root;
        }

        private static GameObject BuildHandCart(Mats m)
        {
            var root = new GameObject("Prop_HandCart");
            Blocker(root, new Vector3(0.05f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.95f));
            BoxCollider grip = root.AddComponent<BoxCollider>();
            grip.center = new Vector3(-1.2f, 0.62f, 0f);
            grip.size = new Vector3(0.7f, 0.12f, 0.7f);
            Box("Bed", root.transform, new Vector3(0f, 0.58f, 0f), new Vector3(1.5f, 0.07f, 0.85f), m.plank);
            Box("Side_L", root.transform, new Vector3(0f, 0.72f, -0.42f), new Vector3(1.5f, 0.28f, 0.06f), m.plank);
            Box("Side_R", root.transform, new Vector3(0f, 0.72f, 0.42f), new Vector3(1.5f, 0.28f, 0.06f), m.plank);
            Box("End_Front", root.transform, new Vector3(-0.75f, 0.72f, 0f), new Vector3(0.06f, 0.26f, 0.85f), m.woodTrim);
            Box("End_Back", root.transform, new Vector3(0.75f, 0.74f, 0f), new Vector3(0.06f, 0.3f, 0.85f), m.woodTrim);
            Cyl("Wheel_L", root.transform, new Vector3(0.15f, 0.28f, -0.46f), 0.5f, 0.08f, m.woodTrim, new Vector3(90f, 0f, 0f));
            Cyl("Wheel_R", root.transform, new Vector3(0.15f, 0.28f, 0.46f), 0.5f, 0.08f, m.woodTrim, new Vector3(90f, 0f, 0f));
            Box("Leg_Front_L", root.transform, new Vector3(-0.62f, 0.17f, -0.28f), new Vector3(0.07f, 0.34f, 0.07f), m.woodTrim);
            Box("Leg_Front_R", root.transform, new Vector3(-0.62f, 0.17f, 0.28f), new Vector3(0.07f, 0.34f, 0.07f), m.woodTrim);
            Box("Handle_L", root.transform, new Vector3(-1.12f, 0.62f, -0.3f), new Vector3(0.78f, 0.06f, 0.06f), m.woodTrim);
            Box("Handle_R", root.transform, new Vector3(-1.12f, 0.62f, 0.3f), new Vector3(0.78f, 0.06f, 0.06f), m.woodTrim);
            Box("Handle_Grip", root.transform, new Vector3(-1.48f, 0.62f, 0f), new Vector3(0.06f, 0.06f, 0.66f), m.woodTrim);
            Box("Load_Hay", root.transform, new Vector3(-0.15f, 0.89f, 0f), new Vector3(0.86f, 0.56f, 0.7f), m.hay);
            Box("Load_Hay_Strap", root.transform, new Vector3(-0.15f, 0.89f, 0f), new Vector3(0.05f, 0.57f, 0.71f), m.hayDark);
            Box("Load_Crate", root.transform, new Vector3(0.38f, 1.0f, 0.05f), new Vector3(0.48f, 0.46f, 0.48f), m.wood, false, new Vector3(0f, 8f, 0f));
            return root;
        }

        private static GameObject BuildPottedTree(Mats m)
        {
            var root = new GameObject("Prop_PottedTree");
            Blocker(root, new Vector3(0f, 1.2f, 0f), new Vector3(0.54f, 2.4f, 0.54f));
            Box("Pot", root.transform, new Vector3(0f, 0.28f, 0f), new Vector3(0.5f, 0.56f, 0.5f), m.pot);
            Box("Pot_Rim", root.transform, new Vector3(0f, 0.56f, 0f), new Vector3(0.58f, 0.08f, 0.58f), m.pot);
            Box("Soil", root.transform, new Vector3(0f, 0.6f, 0f), new Vector3(0.44f, 0.04f, 0.44f), m.dirt);
            Box("Trunk", root.transform, new Vector3(0f, 1.1f, 0f), new Vector3(0.14f, 1.05f, 0.14f), m.woodTrim);
            Box("Canopy_1", root.transform, new Vector3(0f, 1.85f, 0f), new Vector3(0.9f, 0.6f, 0.9f), m.leaf, false, new Vector3(0f, 15f, 0f));
            Box("Canopy_2", root.transform, new Vector3(0.08f, 2.25f, -0.05f), new Vector3(0.62f, 0.5f, 0.62f), m.leaf, false, new Vector3(0f, 35f, 0f));
            Box("Canopy_3", root.transform, new Vector3(-0.12f, 2.08f, 0.14f), new Vector3(0.5f, 0.42f, 0.5f), m.leaf, false, new Vector3(0f, 50f, 0f));
            return root;
        }

        private static GameObject BuildWoodStack(Mats m)
        {
            var root = new GameObject("Prop_WoodStack");
            Blocker(root, new Vector3(0f, 0.25f, 0f), new Vector3(0.62f, 0.5f, 0.72f));
            int n = 0;
            for (int row = 0; row < 3; row++)
            {
                int count = 3 - row;
                float y = 0.09f + row * 0.17f;
                for (int i = 0; i < count; i++)
                {
                    float x = (i - (count - 1) * 0.5f) * 0.2f;
                    n++;
                    Cyl("Log_" + n, root.transform, new Vector3(x, y, 0f), 0.17f, 0.7f, n % 3 == 0 ? m.plank : m.wood, new Vector3(90f, 0f, 0f));
                }
            }

            return root;
        }

        private static GameObject BuildWallWainscot(Mats m)
        {
            var root = new GameObject("Prop_WallWainscot_4m");
            // 4 m wide x 2.2 m tall wood wainscot; front faces local -Z; origin at floor centre.
            for (int i = 0; i < 6; i++)
            {
                float y = 0.26f + i * 0.344f;
                Box("Board_" + (i + 1), root.transform, new Vector3(0f, y, 0f), new Vector3(3.96f, 0.32f, 0.05f), i % 2 == 0 ? m.plank : m.wood);
            }

            Box("Skirting", root.transform, new Vector3(0f, 0.08f, -0.045f), new Vector3(4.0f, 0.16f, 0.09f), m.woodTrim);
            Box("Top_Rail", root.transform, new Vector3(0f, 2.2f, -0.045f), new Vector3(4.04f, 0.12f, 0.1f), m.woodTrim);
            Box("Post_L", root.transform, new Vector3(-1.94f, 1.1f, -0.05f), new Vector3(0.1f, 2.2f, 0.09f), m.woodTrim);
            Box("Post_M", root.transform, new Vector3(0f, 1.1f, -0.05f), new Vector3(0.1f, 2.2f, 0.09f), m.woodTrim);
            Box("Post_R", root.transform, new Vector3(1.94f, 1.1f, -0.05f), new Vector3(0.1f, 2.2f, 0.09f), m.woodTrim);
            Box("Stud_Top", root.transform, new Vector3(-0.97f, 1.1f, -0.035f), new Vector3(0.08f, 2.2f, 0.07f), m.woodTrim);
            Box("Stud_Top2", root.transform, new Vector3(0.97f, 1.1f, -0.035f), new Vector3(0.08f, 2.2f, 0.07f), m.woodTrim);
            return root;
        }

        private static GameObject BuildFarmSignArrow(Mats m)
        {
            // Wooden wayfinding sign with a glowing arrow pointing to local -X (west at yaw 0);
            // front (+Z) faces the visitor. BoxCollider on the root only.
            var root = new GameObject("Prop_FarmSignArrow");
            Blocker(root, new Vector3(0f, 0.78f, 0f), new Vector3(0.94f, 1.56f, 0.14f));
            Box("Post", root.transform, new Vector3(0f, 0.78f, 0f), new Vector3(0.09f, 1.56f, 0.09f), m.woodTrim);
            Box("Board", root.transform, new Vector3(0f, 1.25f, 0.02f), new Vector3(0.9f, 0.34f, 0.06f), m.wood);
            Box("Trim_Top", root.transform, new Vector3(0f, 1.44f, 0.02f), new Vector3(0.96f, 0.05f, 0.08f), m.woodTrim);
            Box("Trim_Bottom", root.transform, new Vector3(0f, 1.06f, 0.02f), new Vector3(0.96f, 0.05f, 0.08f), m.woodTrim);
            // glowing arrow "<-" (tip near x = -0.18, shaft to +0.27) on the +Z face
            Box("Arrow_Shaft", root.transform, new Vector3(0.05f, 1.25f, 0.055f), new Vector3(0.46f, 0.07f, 0.03f), m.lantern);
            Box("Arrow_Head_Up", root.transform, new Vector3(-0.10f, 1.31f, 0.055f), new Vector3(0.2f, 0.07f, 0.03f), m.lantern, false, new Vector3(0f, 0f, 45f));
            Box("Arrow_Head_Down", root.transform, new Vector3(-0.10f, 1.19f, 0.055f), new Vector3(0.2f, 0.07f, 0.03f), m.lantern, false, new Vector3(0f, 0f, -45f));
            Box("Foot", root.transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.28f, 0.1f, 0.28f), m.stoneDark);
            return root;
        }

        private static GameObject BuildPathStone(string name, PrimitiveType type, float width, float height, float depth, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            if (type == PrimitiveType.Cylinder)
            {
                go.transform.localScale = new Vector3(width, height * 0.5f, width);
            }
            else
            {
                go.transform.localScale = new Vector3(width, height, depth);
            }

            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }
    }
}
