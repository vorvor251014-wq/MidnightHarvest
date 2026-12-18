using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the first environment asset of Midnight Harvest: the Barn_01 modular prefab
    /// (Assets/Art/Environment/Barn_01.prefab) out of Unity primitives + URP/Lit materials.
    /// Footprint 8 x 6 m, eave 2.75 m, ridge 3.66 m (fits the 4.0 m interior ceiling of
    /// Coop_Test), door clear opening ~1.52 x 2.19 m (fits the 1.8 m tall first-person
    /// CharacterController, radius 0.35 m).
    /// Safe to run again: materials are updated in place and the prefab is overwritten.
    /// </summary>
    public static class BarnPrefabBuilder
    {
        public const string EnvironmentDir = "Assets/Art/Environment";
        public const string MaterialsDir = "Assets/Art/Environment/Materials";
        public const string PrefabPath = "Assets/Art/Environment/Barn_01.prefab";
        public const string PreviewSceneDir = "Assets/Scenes/Art";
        public const string PreviewScenePath = "Assets/Scenes/Art/Barn_Preview.unity";
        private const string PreviewMaterialsDir = "Assets/Art/Environment/Materials/Preview";

        // Dimensions (metres)
        private const float Width = 8f;            // along X
        private const float Depth = 6f;            // along Z
        private const float WallHeight = 2.75f;    // eave height (fits 4.0 m room ceiling)
        private const float WallThickness = 0.25f;
        private const float RidgeHeight = 3.66f;   // ridge cap top at 3.92 m < 4.0 m ceiling
        private const float DoorWallOpening = 1.8f; // opening in the front wall (X)
        private const float DoorWallTop = 2.3f;     // top of the opening in the front wall
        private const float FloorTop = 0.05f;       // interior floor top surface
        private const float FoundationLift = 0.002f; // whole prefab lifted 2 mm vs room floor (anti z-fight)

        // Materials
        private static Material woodWall, woodTrim, woodDoor, woodFloor, roofMat, stoneMat, metalMat, glassMat, lanternMat;

        // Cached scene state while building
        private static Transform _root;

        [MenuItem("ChromaDemo/Art/Rebuild Barn_01 Prefab")]
        public static void Build()
        {
            Directory.CreateDirectory(EnvironmentDir);
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();

            CreateMaterials();

            Scene previousActive = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                BuildHierarchy();
                bool ok;
                GameObject asset = PrefabUtility.SaveAsPrefabAsset(_root.gameObject, PrefabPath, out ok);
                if (!ok || asset == null)
                {
                    Debug.LogError("[BarnPrefabBuilder] Failed to save " + PrefabPath);
                }
                else
                {
                    Debug.Log("[BarnPrefabBuilder] Built " + PrefabPath);
                }
            }
            finally
            {
                _root = null;
                EditorSceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("ChromaDemo/Art/Rebuild Barn Preview Scene")]
        public static void BuildPreview()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            {
                Build();
            }

            Directory.CreateDirectory(PreviewSceneDir);
            Directory.CreateDirectory(PreviewMaterialsDir);
            AssetDatabase.Refresh();

            Material groundMat = CreateOrUpdateMaterial(PreviewMaterialsDir + "/M_Preview_Ground.mat",
                new Color(0.13f, 0.16f, 0.10f), 0.05f, 0f, Color.black);

            Scene previousActive = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);
            try
            {
                // Ground
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.name = "Preview_Ground";
                ground.transform.position = new Vector3(0f, -0.1f, 0f);
                ground.transform.localScale = new Vector3(60f, 0.2f, 60f);
                ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

                // Barn instance
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                GameObject barn = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                barn.transform.position = Vector3.zero;

                // Lighting
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.36f, 0.42f, 0.52f);
                RenderSettings.ambientEquatorColor = new Color(0.24f, 0.24f, 0.22f);
                RenderSettings.ambientGroundColor = new Color(0.10f, 0.09f, 0.07f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.42f, 0.45f, 0.50f);
                RenderSettings.fogDensity = 0.006f;

                CreateDirectionalLight("Preview_Sun", new Vector3(48f, -35f, 0f), new Color(1.0f, 0.93f, 0.82f), 1.35f, true);
                CreateDirectionalLight("Preview_Fill", new Vector3(25f, 140f, 0f), new Color(0.55f, 0.65f, 0.85f), 0.35f, false);

                // Cameras
                CreateCamera("Preview_Camera_Exterior", new Vector3(11.5f, 4.0f, -12.0f), new Vector3(0f, 1.8f, 0f), 42f, true);
                CreateCamera("Preview_Camera_Close", new Vector3(3.4f, 1.75f, -8.8f), new Vector3(0f, 1.45f, -3.0f), 45f, false);
                CreateCamera("Preview_Camera_Side", new Vector3(12.5f, 2.6f, -6.0f), new Vector3(0f, 1.6f, 0f), 42f, false);

                EditorSceneManager.SaveScene(scene, PreviewScenePath);
                Debug.Log("[BarnPrefabBuilder] Built " + PreviewScenePath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(previousActive);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("ChromaDemo/Art/Capture Barn Preview Views")]
        public static void CapturePreviewViews()
        {
            Directory.CreateDirectory("Screenshots");
            Material groundMat = CreateOrUpdateMaterial(PreviewMaterialsDir + "/M_Preview_Ground.mat",
                new Color(0.13f, 0.16f, 0.10f), 0.05f, 0f, Color.black);
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                const float bx = 400f; // far from Coop_Test / dungeon floors to avoid bleed from open scenes
                GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ground.name = "Preview_Ground";
                ground.transform.position = new Vector3(bx, -0.1f, 0f);
                ground.transform.localScale = new Vector3(60f, 0.2f, 60f);
                ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab != null)
                {
                    GameObject barn = (GameObject)PrefabUtility.InstantiatePrefab(prefab, temp);
                    barn.transform.position = new Vector3(bx, 0f, 0f);
                }

                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.36f, 0.42f, 0.52f);
                RenderSettings.ambientEquatorColor = new Color(0.24f, 0.24f, 0.22f);
                RenderSettings.ambientGroundColor = new Color(0.10f, 0.09f, 0.07f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.42f, 0.45f, 0.50f);
                RenderSettings.fogDensity = 0.006f;

                CreateDirectionalLight("Preview_Sun", new Vector3(48f, -35f, 0f), new Color(1.0f, 0.93f, 0.82f), 1.35f, true);
                CreateDirectionalLight("Preview_Fill", new Vector3(25f, 140f, 0f), new Color(0.55f, 0.65f, 0.85f), 0.35f, false);

                Vector3 off = new Vector3(bx, 0f, 0f);
                CreateCamera("Preview_Camera_Exterior", off + new Vector3(11.5f, 4.0f, -12.0f), off + new Vector3(0f, 1.8f, 0f), 42f, true);
                CreateCamera("Preview_Camera_Close", off + new Vector3(3.4f, 1.75f, -8.8f), off + new Vector3(0f, 1.45f, -3.0f), 45f, false);
                CreateCamera("Preview_Camera_Side", off + new Vector3(12.5f, 2.6f, -6.0f), off + new Vector3(0f, 1.6f, 0f), 42f, false);

                string[] camNames = { "Preview_Camera_Exterior", "Preview_Camera_Close", "Preview_Camera_Side" };
                string[] files = { "Barn_01_01_Exterior.png", "Barn_01_02_DoorClose.png", "Barn_01_03_Side.png" };
                const int w = 1280, h = 720;
                for (int i = 0; i < camNames.Length; i++)
                {
                    Camera cam = null;
                    foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (c.name == camNames[i]) { cam = c; break; }
                    }

                    if (cam == null) continue;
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
                    File.WriteAllBytes("Screenshots/" + files[i], tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Debug.Log("[BarnPrefabBuilder] Captured Screenshots/" + files[i]);
                }
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
        }

        private static void CreateDirectionalLight(string name, Vector3 euler, Color color, float intensity, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.eulerAngles = euler;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        private static void CreateCamera(string name, Vector3 position, Vector3 lookAt, float fov, bool mainCamera)
        {
            var go = new GameObject(name);
            go.transform.position = position;
            go.transform.LookAt(lookAt);
            if (mainCamera)
            {
                go.tag = "MainCamera";
            }

            Camera cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            if (mainCamera)
            {
                go.AddComponent<AudioListener>();
            }
            else
            {
                cam.depth = -10f;
            }
        }

        // ------------------------------------------------------------------ materials

        private static void CreateMaterials()
        {
            woodWall = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_WoodWall.mat", new Color(0.42f, 0.20f, 0.12f), 0.05f, 0f, Color.black);
            woodTrim = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_WoodTrim.mat", new Color(0.22f, 0.13f, 0.08f), 0.06f, 0f, Color.black);
            woodDoor = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_WoodDoor.mat", new Color(0.50f, 0.25f, 0.14f), 0.08f, 0f, Color.black);
            woodFloor = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_WoodFloor.mat", new Color(0.36f, 0.27f, 0.18f), 0.06f, 0f, Color.black);
            roofMat = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_Roof.mat", new Color(0.16f, 0.15f, 0.17f), 0.15f, 0.05f, Color.black);
            stoneMat = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_Stone.mat", new Color(0.35f, 0.34f, 0.32f), 0.08f, 0f, Color.black);
            metalMat = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_Metal.mat", new Color(0.20f, 0.21f, 0.23f), 0.45f, 0.8f, Color.black);
            glassMat = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_Window.mat", new Color(0.05f, 0.07f, 0.09f), 0.85f, 0f, Color.black);
            lanternMat = CreateOrUpdateMaterial(MaterialsDir + "/M_Barn_Lantern.mat", new Color(0.95f, 0.72f, 0.35f), 0.2f, 0f, new Color(1.6f, 0.9f, 0.35f));
        }

        private static Material CreateOrUpdateMaterial(string path, Color baseColor, float smoothness, float metallic, Color emission)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[BarnPrefabBuilder] URP/Lit shader not found.");
                shader = Shader.Find("Standard");
            }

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
            if (emission.maxColorComponent > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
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

        // ------------------------------------------------------------------ hierarchy helpers

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform Part(string name, Transform parent, Vector3 localPos, Vector3 size, Material mat, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        // ------------------------------------------------------------------ barn

        private static void BuildHierarchy()
        {
            _root = new GameObject("Barn_01").transform;

            float halfW = Width * 0.5f;                    // 4.0
            float halfD = Depth * 0.5f;                    // 3.0
            float wallT = WallThickness;                   // 0.25
            float wallZ = halfD - wallT * 0.5f;            // 2.875 (front/back wall centres)
            float wallX = halfW - wallT * 0.5f;            // 3.875 (side wall centres)
            float halfOpening = DoorWallOpening * 0.5f;    // 0.9

            // ---------------- Structure: foundation, walls, gables, corner posts
            var structure = Group("Structure", _root);

            Part("Foundation_Slab", structure, new Vector3(0f, -0.15f, 0f),
                new Vector3(Width + 0.4f, 0.3f, Depth + 0.4f), stoneMat);
            Part("Floor_Interior", structure, new Vector3(0f, FloorTop * 0.5f, 0f),
                new Vector3(Width - 2f * wallT, FloorTop, Depth - 2f * wallT), woodFloor);

            // Front wall (faces -Z) has a real doorway gap: left/right segments + piece above the door.
            float frontSegW = halfW - halfOpening; // 3.1
            Part("Wall_Front_L", structure,
                new Vector3(-(halfOpening + frontSegW * 0.5f), WallHeight * 0.5f, -wallZ),
                new Vector3(frontSegW, WallHeight, wallT), woodWall);
            Part("Wall_Front_R", structure,
                new Vector3(halfOpening + frontSegW * 0.5f, WallHeight * 0.5f, -wallZ),
                new Vector3(frontSegW, WallHeight, wallT), woodWall);
            float aboveH = WallHeight - DoorWallTop; // 0.9
            Part("Wall_Front_AboveDoor", structure,
                new Vector3(0f, DoorWallTop + aboveH * 0.5f, -wallZ),
                new Vector3(DoorWallOpening, aboveH, wallT), woodWall);

            Part("Wall_Back", structure, new Vector3(0f, WallHeight * 0.5f, wallZ),
                new Vector3(Width, WallHeight, wallT), woodWall);
            float sideLen = Depth - 2f * wallT; // 5.5
            Part("Wall_Left", structure, new Vector3(-wallX, WallHeight * 0.5f, 0f),
                new Vector3(wallT, WallHeight, sideLen), woodWall);
            Part("Wall_Right", structure, new Vector3(wallX, WallHeight * 0.5f, 0f),
                new Vector3(wallT, WallHeight, sideLen), woodWall);

            // Gables: 4 stepped slabs per end, kept inside the roof line.
            float stepH = (RidgeHeight - WallHeight) / 4f; // 0.45
            float[] stepWidths = { 5.8f, 3.8f, 1.8f, 0.6f };
            for (int side = 0; side < 2; side++)
            {
                float z = side == 0 ? -wallZ : wallZ;
                string prefix = side == 0 ? "Gable_Front_Step" : "Gable_Back_Step";
                for (int i = 0; i < stepWidths.Length; i++)
                {
                    Part(prefix + (i + 1), structure,
                        new Vector3(0f, WallHeight + stepH * (i + 0.5f), z),
                        new Vector3(stepWidths[i], stepH, wallT), woodWall);
                }
            }

            // Corner posts
            float postSize = 0.2f;
            float postX = halfW - postSize * 0.5f + 0.01f; // 3.91 -> outer face 4.01
            float postZ = halfD - postSize * 0.5f + 0.01f; // 2.91 -> outer face 3.01
            Part("CornerPost_FL", structure, new Vector3(-postX, WallHeight * 0.5f, -postZ), new Vector3(postSize, WallHeight, postSize), woodTrim);
            Part("CornerPost_FR", structure, new Vector3(postX, WallHeight * 0.5f, -postZ), new Vector3(postSize, WallHeight, postSize), woodTrim);
            Part("CornerPost_BL", structure, new Vector3(-postX, WallHeight * 0.5f, postZ), new Vector3(postSize, WallHeight, postSize), woodTrim);
            Part("CornerPost_BR", structure, new Vector3(postX, WallHeight * 0.5f, postZ), new Vector3(postSize, WallHeight, postSize), woodTrim);

            // ---------------- Trim: vertical siding battens (leave gaps for the windows)
            var trim = Group("Trim", _root);
            float battenY = WallHeight * 0.5f;

            float[] frontBattenX = { -3.62f, -3.12f, -1.62f, -1.12f, 1.12f, 1.62f, 3.12f, 3.62f };
            for (int i = 0; i < frontBattenX.Length; i++)
            {
                Part("Batten_Front_" + (i + 1).ToString("00"), trim,
                    new Vector3(frontBattenX[i], battenY, -halfD - 0.025f),
                    new Vector3(0.08f, WallHeight, 0.05f), woodTrim);
            }

            float[] backBattenX = { -3.5f, -2.33f, -1.17f, 0f, 1.17f, 2.33f, 3.5f };
            for (int i = 0; i < backBattenX.Length; i++)
            {
                Part("Batten_Back_" + (i + 1).ToString("00"), trim,
                    new Vector3(backBattenX[i], battenY, halfD + 0.025f),
                    new Vector3(0.08f, WallHeight, 0.05f), woodTrim);
            }

            float[] sideBattenZ = { -2.2f, -1.5f, -0.9f, 0.9f, 1.5f, 2.2f };
            for (int i = 0; i < sideBattenZ.Length; i++)
            {
                Part("Batten_Left_" + (i + 1).ToString("00"), trim,
                    new Vector3(-halfW - 0.025f, battenY, sideBattenZ[i]),
                    new Vector3(0.05f, WallHeight, 0.08f), woodTrim);
                Part("Batten_Right_" + (i + 1).ToString("00"), trim,
                    new Vector3(halfW + 0.025f, battenY, sideBattenZ[i]),
                    new Vector3(0.05f, WallHeight, 0.08f), woodTrim);
            }

            // ---------------- Roof: two sloped slabs, ridge cap, eave beams
            var roofGroup = Group("Roof", _root);
            float rise = RidgeHeight - WallHeight; // 1.8
            float angleDeg = Mathf.Atan2(rise, halfW) * Mathf.Rad2Deg; // ~24.23 deg
            float angleRad = angleDeg * Mathf.Deg2Rad;
            float slopeLen = Mathf.Sqrt(halfW * halfW + rise * rise);   // 4.386
            float eaveOverhang = 0.45f;
            float roofThick = 0.16f;
            float roofDepth = Depth + 0.9f; // 6.9 (0.45 overhang on both gable ends)

            // Left slope: from ridge (0, RidgeHeight) toward eave (-halfW, WallHeight)
            Vector2 u = new Vector2(-halfW, -rise).normalized;                 // ridge -> eave
            Vector2 outwardL = new Vector2(u.y, -u.x);                         // up-left normal of the left slope
            Vector2 ridge = new Vector2(0f, RidgeHeight);
            Vector2 eave = new Vector2(-halfW, WallHeight);
            Vector2 eaveExt = eave + u * eaveOverhang;
            Vector2 centerL = (ridge + eaveExt) * 0.5f + outwardL * (roofThick * 0.5f);
            Part("Roof_Slope_L", roofGroup, new Vector3(centerL.x, centerL.y, 0f),
                new Vector3(slopeLen + eaveOverhang, roofThick, roofDepth), roofMat, new Vector3(0f, 0f, angleDeg));
            Part("Roof_Slope_R", roofGroup, new Vector3(-centerL.x, centerL.y, 0f),
                new Vector3(slopeLen + eaveOverhang, roofThick, roofDepth), roofMat, new Vector3(0f, 0f, -angleDeg));

            Part("Roof_RidgeCap", roofGroup, new Vector3(0f, RidgeHeight + 0.17f, 0f),
                new Vector3(0.44f, 0.18f, roofDepth + 0.04f), woodTrim);

            float eaveBeamX = halfW + eaveOverhang - 0.09f; // 4.36
            float eaveBeamY = WallHeight - 0.18f;           // beam top touches the roof underside
            Part("Roof_EaveBeam_L", roofGroup, new Vector3(-eaveBeamX, eaveBeamY, 0f),
                new Vector3(0.14f, 0.2f, roofDepth), woodTrim);
            Part("Roof_EaveBeam_R", roofGroup, new Vector3(eaveBeamX, eaveBeamY, 0f),
                new Vector3(0.14f, 0.2f, roofDepth), woodTrim);

            // ---------------- Door: frame, two hinged leaves (open outward), awning
            var door = Group("Door", _root);
            float frameDepth = 0.34f;
            float frameZ = -halfD + 0.01f; // -2.99 -> front face -3.16
            Part("DoorFrame_Post_L", door, new Vector3(-halfOpening + 0.07f, 1.2f, frameZ),
                new Vector3(0.14f, 2.4f, frameDepth), woodTrim);
            Part("DoorFrame_Post_R", door, new Vector3(halfOpening - 0.07f, 1.2f, frameZ),
                new Vector3(0.14f, 2.4f, frameDepth), woodTrim);
            Part("DoorFrame_Lintel", door, new Vector3(0f, 2.32f, frameZ),
                new Vector3(DoorWallOpening + 0.14f, 0.16f, frameDepth + 0.04f), woodTrim);

            float clearHalf = halfOpening - 0.14f; // 0.76 half clear width between the posts
            float leafW = clearHalf;               // each leaf 0.76 wide
            float leafH = 2.18f;
            float leafT = 0.07f;
            float hingeZ = -halfD - 0.06f;

            var hingeL = Group("Door_Hinge_L", door);
            hingeL.localPosition = new Vector3(-clearHalf, FloorTop, hingeZ);
            hingeL.localEulerAngles = new Vector3(0f, 175f, 0f);
            Part("Door_Leaf_L", hingeL, new Vector3(leafW * 0.5f, leafH * 0.5f, 0f),
                new Vector3(leafW, leafH, leafT), woodDoor);
            Part("Door_Brace_L_Top", hingeL, new Vector3(leafW * 0.5f, 1.72f, -0.055f),
                new Vector3(leafW - 0.1f, 0.1f, 0.04f), woodTrim);
            Part("Door_Brace_L_Bottom", hingeL, new Vector3(leafW * 0.5f, 0.42f, -0.055f),
                new Vector3(leafW - 0.1f, 0.1f, 0.04f), woodTrim);
            Part("Door_Handle_L", hingeL, new Vector3(leafW - 0.1f, 1.05f, -0.075f),
                new Vector3(0.05f, 0.18f, 0.05f), metalMat);

            var hingeR = Group("Door_Hinge_R", door);
            hingeR.localPosition = new Vector3(clearHalf, FloorTop, hingeZ);
            hingeR.localEulerAngles = new Vector3(0f, -175f, 0f);
            Part("Door_Leaf_R", hingeR, new Vector3(-leafW * 0.5f, leafH * 0.5f, 0f),
                new Vector3(leafW, leafH, leafT), woodDoor);
            Part("Door_Brace_R_Top", hingeR, new Vector3(-leafW * 0.5f, 1.72f, -0.055f),
                new Vector3(leafW - 0.1f, 0.1f, 0.04f), woodTrim);
            Part("Door_Brace_R_Bottom", hingeR, new Vector3(-leafW * 0.5f, 0.42f, -0.055f),
                new Vector3(leafW - 0.1f, 0.1f, 0.04f), woodTrim);
            Part("Door_Handle_R", hingeR, new Vector3(-(leafW - 0.1f), 1.05f, -0.075f),
                new Vector3(0.05f, 0.18f, 0.05f), metalMat);

            Part("Door_Awning", door, new Vector3(0f, 2.56f, -halfD - 0.35f),
                new Vector3(2.0f, 0.1f, 0.9f), roofMat, new Vector3(-18f, 0f, 0f));

            // ---------------- Windows: front x2, left, right
            var windows = Group("Windows", _root);
            MakeWindow("Window_Front_L", windows, new Vector3(-2.45f, 1.95f, -halfD), Vector3.zero);
            MakeWindow("Window_Front_R", windows, new Vector3(2.45f, 1.95f, -halfD), Vector3.zero);
            MakeWindow("Window_Left", windows, new Vector3(-halfW, 1.95f, 0f), new Vector3(0f, 90f, 0f));
            MakeWindow("Window_Right", windows, new Vector3(halfW, 1.95f, 0f), new Vector3(0f, -90f, 0f));

            // ---------------- Details: hayloft door on the front gable, wall lantern
            var details = Group("Details", _root);

            var hayloft = Group("Hayloft_Door", details);
            hayloft.localPosition = new Vector3(0f, 3.15f, -halfD);
            Part("Panel", hayloft, new Vector3(0f, 0f, -0.02f), new Vector3(0.56f, 0.56f, 0.05f), woodDoor);
            Part("Frame_Top", hayloft, new Vector3(0f, 0.31f, -0.04f), new Vector3(0.7f, 0.06f, 0.08f), woodTrim);
            Part("Frame_Bottom", hayloft, new Vector3(0f, -0.31f, -0.04f), new Vector3(0.7f, 0.06f, 0.08f), woodTrim);
            Part("Frame_Left", hayloft, new Vector3(-0.32f, 0f, -0.04f), new Vector3(0.06f, 0.68f, 0.08f), woodTrim);
            Part("Frame_Right", hayloft, new Vector3(0.32f, 0f, -0.04f), new Vector3(0.06f, 0.68f, 0.08f), woodTrim);
            Part("Panel_Cross", hayloft, new Vector3(0f, 0f, -0.05f), new Vector3(0.56f, 0.035f, 0.03f), woodTrim);
            Part("Panel_Divider", hayloft, new Vector3(0f, 0f, -0.05f), new Vector3(0.035f, 0.56f, 0.03f), woodTrim);

            var lantern = Group("Lantern", details);
            lantern.localPosition = new Vector3(1.32f, 2.42f, -halfD);
            Part("Lantern_Bracket", lantern, new Vector3(0f, 0.2f, -0.1f), new Vector3(0.05f, 0.05f, 0.22f), metalMat);
            Part("Lantern_Cap", lantern, new Vector3(0f, 0.11f, -0.2f), new Vector3(0.2f, 0.05f, 0.2f), metalMat);
            Part("Lantern_Body", lantern, new Vector3(0f, 0f, -0.2f), new Vector3(0.14f, 0.2f, 0.14f), lanternMat);
            Part("Lantern_Base", lantern, new Vector3(0f, -0.11f, -0.2f), new Vector3(0.18f, 0.04f, 0.18f), metalMat);

            // Lift the whole building 2 mm so the foundation top (y = 0.002) is never coplanar with
            // the Coop_Test room floor (y = 0) — avoids faint z-fighting at the 0.2 m base ledge.
            foreach (Transform child in _root)
            {
                child.localPosition += new Vector3(0f, FoundationLift, 0f);
            }
        }

        /// <summary>
        /// Window built facing local -Z (outward). Place the group on the wall face and rotate
        /// around Y for the other walls.
        /// </summary>
        private static void MakeWindow(string name, Transform parent, Vector3 position, Vector3 euler)
        {
            Transform g = Group(name, parent);
            g.localPosition = position;
            g.localEulerAngles = euler;

            const float w = 0.8f;
            const float h = 0.8f;
            Part("Glass", g, new Vector3(0f, 0f, -0.02f), new Vector3(w, h, 0.04f), glassMat);
            Part("Frame_Top", g, new Vector3(0f, h * 0.5f + 0.04f, -0.05f), new Vector3(w + 0.16f, 0.08f, 0.1f), woodTrim);
            Part("Frame_Bottom", g, new Vector3(0f, -(h * 0.5f + 0.04f), -0.05f), new Vector3(w + 0.16f, 0.08f, 0.1f), woodTrim);
            Part("Frame_Left", g, new Vector3(-(w * 0.5f + 0.04f), 0f, -0.05f), new Vector3(0.08f, h, 0.1f), woodTrim);
            Part("Frame_Right", g, new Vector3(w * 0.5f + 0.04f, 0f, -0.05f), new Vector3(0.08f, h, 0.1f), woodTrim);
            Part("Muntin_V", g, new Vector3(0f, 0f, -0.055f), new Vector3(0.04f, h, 0.07f), woodTrim);
            Part("Muntin_H", g, new Vector3(0f, 0f, -0.055f), new Vector3(w, 0.04f, 0.07f), woodTrim);
            Part("Sill", g, new Vector3(0f, -(h * 0.5f + 0.13f), -0.09f), new Vector3(w + 0.26f, 0.07f, 0.18f), woodTrim);
        }
    }
}
