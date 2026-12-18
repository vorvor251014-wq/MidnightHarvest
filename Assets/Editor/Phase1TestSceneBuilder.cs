using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the Phase 1 test scene (Assets/Scenes/Phase1_Test.unity) from primitives.
    /// Low-poly on purpose: flat colours, no baked lighting, one shadow-casting light.
    /// Safe to run again - it recreates the scene and materials.
    /// </summary>
    public static class Phase1TestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Phase1_Test.unity";
        private const string MaterialsDir = "Assets/Materials/Phase1";
        private const string LightingPath = "Assets/Settings/Phase1_TestLighting.lighting";

        // Room interior: 20 x 20 m, ceiling at 4 m.
        private const float Half = 10f;
        private const float WallHeight = 4.5f;   // extends from y = -0.25 to 4.25
        private const float WallThickness = 0.5f;
        private const float CeilingY = 4f;

        [MenuItem("ChromaDemo/Phase 1/Rebuild Phase1_Test Scene")]
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();

            var mats = CreateMaterials();

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            ConfigureLighting();
            BuildEnvironment(mats);
            BuildLights();
            BuildPlayer(mats);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Phase1TestSceneBuilder] Built " + ScenePath);
        }

        // ------------------------------------------------------------------ materials

        internal struct MaterialSet
        {
            public Material floor, wall, ceiling, pillar, crateWood, crateMetal, crateAccent;
        }

        internal static MaterialSet CreateMaterials()
        {
            var set = new MaterialSet
            {
                floor = CreateOrUpdateMaterial("M_Floor", new Color(0.22f, 0.23f, 0.26f), 0.25f, 0f),
                wall = CreateOrUpdateMaterial("M_Wall", new Color(0.27f, 0.26f, 0.25f), 0.05f, 0f),
                ceiling = CreateOrUpdateMaterial("M_Ceiling", new Color(0.15f, 0.15f, 0.17f), 0f, 0f),
                pillar = CreateOrUpdateMaterial("M_Pillar", new Color(0.36f, 0.34f, 0.31f), 0.15f, 0f),
                crateWood = CreateOrUpdateMaterial("M_CrateWood", new Color(0.48f, 0.31f, 0.16f), 0.08f, 0f),
                crateMetal = CreateOrUpdateMaterial("M_CrateMetal", new Color(0.26f, 0.35f, 0.43f), 0.4f, 0.25f),
                crateAccent = CreateOrUpdateMaterial("M_CrateAccent", new Color(0.55f, 0.22f, 0.16f), 0.2f, 0f),
            };
            return set;
        }

        private static Material CreateOrUpdateMaterial(string name, Color baseColor, float smoothness, float metallic)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[Phase1TestSceneBuilder] URP/Lit shader not found.");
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
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ lighting

        internal static void ConfigureLighting()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.10f, 0.105f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.015f, 0.017f, 0.025f);
            RenderSettings.fogDensity = 0.015f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.15f;

            LightingSettings ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingPath);
            if (ls == null)
            {
                ls = new LightingSettings();
                AssetDatabase.CreateAsset(ls, LightingPath);
            }
            ls.bakedGI = false;
            ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;
        }

        // ------------------------------------------------------------------ environment

        internal static void BuildEnvironment(MaterialSet mats)
        {
            var env = new GameObject("Environment").transform;

            var structure = new GameObject("Structure").transform;
            structure.SetParent(env, false);

            // Floor, ceiling, four walls (outer shell 21 x 21 m).
            CreateBox("Floor", structure, new Vector3(0f, -0.25f, 0f), new Vector3(21f, 0.5f, 21f), mats.floor, true);
            CreateBox("Ceiling", structure, new Vector3(0f, CeilingY + 0.15f, 0f), new Vector3(21f, 0.3f, 21f), mats.ceiling, true);

            float wallCenterY = (CeilingY + 0.25f + (-0.25f)) * 0.5f; // top at 4.25, bottom at -0.25
            float wallPos = Half + WallThickness * 0.5f;
            CreateBox("Wall_North", structure, new Vector3(0f, wallCenterY, wallPos), new Vector3(21f, WallHeight, WallThickness), mats.wall, true);
            CreateBox("Wall_South", structure, new Vector3(0f, wallCenterY, -wallPos), new Vector3(21f, WallHeight, WallThickness), mats.wall, true);
            CreateBox("Wall_East", structure, new Vector3(wallPos, wallCenterY, 0f), new Vector3(WallThickness, WallHeight, 21f), mats.wall, true);
            CreateBox("Wall_West", structure, new Vector3(-wallPos, wallCenterY, 0f), new Vector3(WallThickness, WallHeight, 21f), mats.wall, true);

            // Four pillars, 5 m in from each corner.
            var pillars = new GameObject("Pillars").transform;
            pillars.SetParent(env, false);
            CreateBox("Pillar_NW", pillars, new Vector3(-5f, CeilingY * 0.5f, 5f), new Vector3(1f, CeilingY, 1f), mats.pillar, true);
            CreateBox("Pillar_NE", pillars, new Vector3(5f, CeilingY * 0.5f, 5f), new Vector3(1f, CeilingY, 1f), mats.pillar, true);
            CreateBox("Pillar_SW", pillars, new Vector3(-5f, CeilingY * 0.5f, -5f), new Vector3(1f, CeilingY, 1f), mats.pillar, true);
            CreateBox("Pillar_SE", pillars, new Vector3(5f, CeilingY * 0.5f, -5f), new Vector3(1f, CeilingY, 1f), mats.pillar, true);

            // Crates / boxes to walk around, step onto and jump over.
            var props = new GameObject("Props").transform;
            props.SetParent(env, false);

            // Cluster near the north-east pillar.
            CreateBox("Crate_A", props, new Vector3(2.5f, 0.5f, 3.4f), new Vector3(1f, 1f, 1f), mats.crateWood, true, 15f);
            CreateBox("Crate_B", props, new Vector3(3.7f, 0.5f, 4.3f), new Vector3(1f, 1f, 1f), mats.crateWood, true, -10f);
            CreateBox("Crate_A_Top", props, new Vector3(2.55f, 1.35f, 3.35f), new Vector3(0.75f, 0.7f, 0.75f), mats.crateAccent, true, 28f);

            // Big central-west stack.
            CreateBox("Crate_Big", props, new Vector3(-3.6f, 0.75f, 1.2f), new Vector3(1.5f, 1.5f, 1.5f), mats.crateMetal, true, 6f);
            CreateBox("Crate_Small_OnTop", props, new Vector3(-3.55f, 1.85f, 1.15f), new Vector3(0.7f, 0.7f, 0.7f), mats.crateWood, true, -22f);

            // Low step boxes (0.3 m tall) the player can walk straight onto.
            CreateBox("Step_Low_1", props, new Vector3(-1.2f, 0.15f, 6.6f), new Vector3(2.4f, 0.3f, 1.6f), mats.crateWood, true, 0f);
            CreateBox("Step_Low_2", props, new Vector3(1.2f, 0.15f, 6.6f), new Vector3(1.2f, 0.3f, 1.6f), mats.crateMetal, true, 0f);

            // Scattered single crates.
            CreateBox("Crate_South_1", props, new Vector3(0.4f, 0.5f, -3.2f), new Vector3(1f, 1f, 1f), mats.crateWood, true, 35f);
            CreateBox("Crate_South_2", props, new Vector3(-0.9f, 0.45f, -2.3f), new Vector3(0.9f, 0.9f, 0.9f), mats.crateMetal, true, -20f);
            CreateBox("Crate_East_1", props, new Vector3(6.6f, 0.6f, -1.8f), new Vector3(1.2f, 1.2f, 1.2f), mats.crateAccent, true, 20f);
            CreateBox("Crate_East_2", props, new Vector3(7.3f, 0.4f, 5.6f), new Vector3(0.8f, 0.8f, 0.8f), mats.crateWood, true, 40f);
            CreateBox("Crate_SW_Tall", props, new Vector3(-7.2f, 1f, -5.6f), new Vector3(1f, 2f, 1.4f), mats.crateMetal, true, -15f);
            CreateBox("Crate_SW_Small", props, new Vector3(-8.1f, 0.35f, -4.4f), new Vector3(0.8f, 0.7f, 0.8f), mats.crateWood, true, 12f);
        }

        private static GameObject CreateBox(string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool isStatic, float yaw = 0f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;

            if (isStatic)
            {
                GameObjectUtility.SetStaticEditorFlags(go,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            }
            return go;
        }

        // ------------------------------------------------------------------ lights

        internal static void BuildLights()
        {
            var lights = new GameObject("Lighting").transform;

            // Main warm dungeon lamp in the middle, the only shadow caster.
            CreatePointLight("Light_CeilingWarm", lights, new Vector3(0f, 3.45f, 0f), new Color(1f, 0.72f, 0.45f), 26f, 20f, LightShadows.Soft);
            // Cool accent near the south-east crates.
            CreatePointLight("Light_AccentCyan", lights, new Vector3(6.2f, 3.2f, -6.0f), new Color(0.42f, 0.75f, 1f), 10f, 11f, LightShadows.None);
            // Reddish accent near the north-east crate cluster.
            CreatePointLight("Light_AccentEmber", lights, new Vector3(3.2f, 3.2f, 4.2f), new Color(1f, 0.46f, 0.3f), 8f, 9f, LightShadows.None);
        }

        private static Light CreatePointLight(string name, Transform parent, Vector3 position, Color color, float intensity, float range, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = shadows;
            if (shadows != LightShadows.None)
            {
                light.shadowStrength = 0.85f;
                light.shadowNearPlane = 0.2f;
            }
            light.renderMode = LightRenderMode.ForcePixel;
            return light;
        }

        // ------------------------------------------------------------------ player

        private static void BuildPlayer(MaterialSet mats)
        {
            var player = new GameObject("Player");
            player.tag = "Player";
            // West side of the room, facing +X across the open floor toward the centre lamp.
            // (Not on the corner diagonal: the north-west pillar sits on that line.)
            // z = 0 keeps a clear runway to the east wall (the big crate stack starts at z ~ 0.45).
            player.transform.position = new Vector3(-8.2f, 0.05f, 0f);
            player.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

            CharacterController cc = player.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.slopeLimit = 45f;
            cc.stepOffset = 0.35f;
            cc.skinWidth = 0.03f;
            cc.minMoveDistance = 0f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(player.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camGo.transform.localRotation = Quaternion.identity;

            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.01f, 0.012f, 0.02f, 1f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 120f;
            cam.fieldOfView = 75f;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            UniversalAdditionalCameraData camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = false;
            camData.antialiasing = AntialiasingMode.None;

            camGo.AddComponent<AudioListener>();

            // Weak personal lamp so corners without room lights stay readable.
            // Sits just behind the camera so pressing up against a wall does not white out the view.
            var lampGo = new GameObject("PlayerLamp");
            lampGo.transform.SetParent(camGo.transform, false);
            lampGo.transform.localPosition = new Vector3(0f, 0.05f, -0.15f);
            Light lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(0.85f, 0.92f, 1f);
            lamp.intensity = 1.7f;
            lamp.range = 9f;
            lamp.shadows = LightShadows.None;
            lamp.renderMode = LightRenderMode.ForcePixel;

            FirstPersonController fpc = player.AddComponent<FirstPersonController>();
            // Assign the private serialized camera reference.
            var so = new SerializedObject(fpc);
            so.FindProperty("playerCamera").objectReferenceValue = cam;
            so.ApplyModifiedPropertiesWithoutUndo();

            // Register so static occlusion flags stay tidy: nothing to do for dynamic player.
        }

        // ------------------------------------------------------------------ build settings

        private static void RegisterSceneInBuildSettings()
        {
            string guid = AssetDatabase.AssetPathToGUID(ScenePath);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(s => s.path == ScenePath);
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            // Ensure only one entry per path remains.
            var seen = new HashSet<string>();
            list.RemoveAll(s => !seen.Add(s.path));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
