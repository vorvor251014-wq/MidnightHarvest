using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    // Builds the Midnight Harvest wooden fence set from Unity primitives (wood materials of Barn_01).
    // Prefabs written to Assets/Art/Environment/: Fence_Post, Fence_Rails (2 m), Fence_Rails_1m,
    // Fence_Segment (2 posts + 3 rails, 2 m), Fence_Corner (arms +X/+Z, 1 m), Fence_Gate (posts 2 m
    // apart, leaf opens toward +Z), Fence_FarmEnclosure (fence around the 8 farm plots of
    // FarmAreaBuilder: X -0.5..8.5, Z -9.8..-5.8, north gate posts at X 0.5 & 2.5 (clear opening
    // x 0.57..2.43, leaf folded on the east half 1.89..2.46; west side is an open 1.87 m gateway).
    // Preview scene: Assets/Scenes/Art/Fence_Preview.unity (own scene, Coop_Test untouched).
    public static class FencePrefabBuilder
    {
        public const string Dir = "Assets/Art/Environment";
        public const string PostPath = Dir + "/Fence_Post.prefab";
        public const string RailsPath = Dir + "/Fence_Rails.prefab";
        public const string Rails1mPath = Dir + "/Fence_Rails_1m.prefab";
        public const string SegmentPath = Dir + "/Fence_Segment.prefab";
        public const string CornerPath = Dir + "/Fence_Corner.prefab";
        public const string GatePath = Dir + "/Fence_Gate.prefab";
        public const string EnclosurePath = Dir + "/Fence_FarmEnclosure.prefab";
        public const string PreviewScenePath = "Assets/Scenes/Art/Fence_Preview.unity";
        private const string MatDir = Dir + "/Materials/";
        private const string PrevMatDir = Dir + "/Materials/Preview/";

        // Enclosure centre line around Field 1 (the free main field, owner's 11-field design):
        // 4 columns x 6 rows = 24 squares (FarmAreaBuilder: X 1.4..7.1, Z -7.35..-17.85, pitch
        // 1.9 x 2.1), so the fence stretches south to Z -19.05 (depth 13.25 m; was -14.85 for the
        // 4x4 board and -9.8 before). The 10 new locked fields stand outside this fence in the
        // south-east meadow (FarmAreaBuilder.Farm/Fields) with their own lightweight covers.
        public const float XMin = -0.5f, XMax = 8.5f, ZNorth = -5.8f, ZSouth = -19.05f;
        public const float GateX = 1.5f, GateHalf = 1.0f;

        /// <summary>Rebuilds only Fence_FarmEnclosure.prefab (other fence prefabs untouched).</summary>
        [MenuItem("ChromaDemo/Art/Fence/Rebuild Farm Enclosure Prefab Only")]
        public static void RebuildEnclosurePrefabOnly()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            LoadMats();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                Save(BuildEnclosure(), EnclosurePath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private const float PostSize = 0.13f, PostHeight = 1.05f, CapSize = 0.18f, CapH = 0.05f;
        private const float RailH = 0.10f, RailD = 0.05f;
        private static readonly float[] RailYs = { 0.32f, 0.62f, 0.92f };
        private static readonly string[] RailNames = { "Rail_Bottom", "Rail_Mid", "Rail_Top" };

        private static Material trimMat, railMat, metalMat;

        [MenuItem("ChromaDemo/Art/Rebuild Fence Prefabs")]
        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.Refresh();
            LoadMats();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                Save(BuildPost(), PostPath);
                Save(BuildRails("Fence_Rails", 2f), RailsPath);
                Save(BuildRails("Fence_Rails_1m", 1f), Rails1mPath);
                Save(BuildSegment(), SegmentPath);
                Save(BuildCorner(), CornerPath);
                Save(BuildGate(), GatePath);
                Save(BuildEnclosure(), EnclosurePath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("ChromaDemo/Art/Rebuild Fence Preview Scene")]
        public static void BuildPreview()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(EnclosurePath) == null) Build();
            Directory.CreateDirectory(PrevMatDir);
            AssetDatabase.Refresh();
            LoadMats();
            Material ground = AssetDatabase.LoadAssetAtPath<Material>(PrevMatDir + "M_Preview_Ground.mat");
            if (ground == null) ground = MakeMat("M_Preview_Ground", new Color(0.13f, 0.16f, 0.10f));
            MakeMat("M_Preview_Soil", new Color(0.34f, 0.24f, 0.15f));
            MakeMat("M_Preview_Crop", new Color(0.35f, 0.62f, 0.25f));

            Scene prev = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);
            try
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = "Preview_Ground";
                g.transform.position = new Vector3(0f, -0.1f, 0f);
                g.transform.localScale = new Vector3(60f, 0.2f, 60f);
                g.GetComponent<MeshRenderer>().sharedMaterial = ground;

                Inst(EnclosurePath, scene, "Fence_FarmEnclosure", Vector3.zero, Vector3.zero);

                // Greybox reference plots at the FarmAreaBuilder positions (preview only)
                for (int i = 0; i < FarmAreaBuilder.PlotRows * FarmAreaBuilder.PlotColumns; i++)
                {
                    Vector3 p = FarmAreaBuilder.PlotPosition(i);
                    Cube("Preview_Plot_" + i + "_Soil", null, p + new Vector3(0f, FarmAreaBuilder.SoilHeight * 0.5f, 0f),
                        new Vector3(FarmAreaBuilder.PlotSize, FarmAreaBuilder.SoilHeight, FarmAreaBuilder.PlotSize),
                        AssetDatabase.LoadAssetAtPath<Material>(PrevMatDir + "M_Preview_Soil.mat"), false);
                    Cube("Preview_Plot_" + i + "_Crop", null, p + new Vector3(0f, FarmAreaBuilder.SoilHeight + 0.15f, 0f),
                        new Vector3(FarmAreaBuilder.CropWidth, 0.3f, FarmAreaBuilder.CropWidth),
                        AssetDatabase.LoadAssetAtPath<Material>(PrevMatDir + "M_Preview_Crop.mat"), false);
                }

                // Showcase of the modular pieces north of the enclosure
                Inst(PostPath, null, "Showcase_Post", new Vector3(0.3f, 0f, 3f), Vector3.zero);
                Inst(SegmentPath, null, "Showcase_Segment", new Vector3(2f, 0f, 3f), Vector3.zero);
                Inst(CornerPath, null, "Showcase_Corner", new Vector3(4.6f, 0f, 3f), Vector3.zero);
                Inst(GatePath, null, "Showcase_Gate", new Vector3(7.6f, 0f, 3f), Vector3.zero);

                RenderSettings.skybox = null;
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.36f, 0.42f, 0.52f);
                RenderSettings.ambientEquatorColor = new Color(0.24f, 0.24f, 0.22f);
                RenderSettings.ambientGroundColor = new Color(0.10f, 0.09f, 0.07f);
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = new Color(0.42f, 0.45f, 0.50f);
                RenderSettings.fogDensity = 0.006f;

                MakeSun("Preview_Sun", new Vector3(48f, 143f, 0f), new Color(1f, 0.93f, 0.82f), 1.35f, true);
                MakeSun("Preview_Fill", new Vector3(25f, -50f, 0f), new Color(0.55f, 0.65f, 0.85f), 0.35f, false);

                MakeCam("Preview_Camera_Overview", new Vector3(-2.2f, 4.8f, 0.4f), new Vector3(4f, 0.5f, -7.7f), 45f, true);
                MakeCam("Preview_Camera_Gate", new Vector3(0.6f, 1.75f, -2.1f), new Vector3(1.5f, 0.85f, -5.8f), 45f, false);
                MakeCam("Preview_Camera_Corner", new Vector3(-2.6f, 1.6f, -11.6f), new Vector3(1.4f, 0.6f, -8.8f), 45f, false);
                MakeCam("Preview_Camera_Modules", new Vector3(4.4f, 2.8f, 10.6f), new Vector3(4.4f, 0.6f, 3f), 42f, false);

                EditorSceneManager.SaveScene(scene, PreviewScenePath);
                Debug.Log("[FencePrefabBuilder] Built " + PreviewScenePath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ---------------------------------------------------------------- materials

        private static void LoadMats()
        {
            trimMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_Barn_WoodTrim.mat");
            railMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_Barn_WoodDoor.mat");
            metalMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "M_Barn_Metal.mat");
            if (trimMat == null || railMat == null || metalMat == null)
            {
                Debug.LogError("[FencePrefabBuilder] Missing Barn materials under " + MatDir);
            }
        }

        private static Material MakeMat(string name, Color baseColor)
        {
            string path = PrevMatDir + name + ".mat";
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
            mat.SetFloat("_Smoothness", 0.05f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ---------------------------------------------------------------- helpers

        private static void Save(GameObject root, string path)
        {
            bool ok;
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
            if (ok && asset != null) Debug.Log("[FencePrefabBuilder] Built " + path);
            else Debug.LogError("[FencePrefabBuilder] Failed to save " + path);
            Object.DestroyImmediate(root);
        }

        private static Transform Group(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        private static Transform Part(string name, Transform parent, Vector3 pos, Vector3 size, Material mat,
            Vector3 euler = default, bool collider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go.transform;
        }

        private static Transform Cube(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider)
        {
            return Part(name, parent, pos, size, mat, default, collider);
        }

        private static GameObject Inst(string path, Transform parent, string name, Vector3 pos, Vector3 euler)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                Debug.LogError("[FencePrefabBuilder] Missing prefab " + path);
                return null;
            }

            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            return go;
        }

        private static void Inst(string path, Scene scene, string name, Vector3 pos, Vector3 euler)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) return;
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = name;
            go.transform.position = pos;
            go.transform.eulerAngles = euler;
        }

        private static void MakeSun(string name, Vector3 euler, Color color, float intensity, bool shadows)
        {
            var go = new GameObject(name);
            go.transform.eulerAngles = euler;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        private static void MakeCam(string name, Vector3 pos, Vector3 lookAt, float fov, bool main)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            go.transform.LookAt(lookAt);
            if (main) go.tag = "MainCamera";
            Camera c = go.AddComponent<Camera>();
            c.fieldOfView = fov;
            c.nearClipPlane = 0.1f;
            c.farClipPlane = 200f;
            if (main) go.AddComponent<AudioListener>();
            else c.depth = -10f;
        }

        // ---------------------------------------------------------------- prefabs

        private static void AddPost(Transform parent, string name, Vector3 pos)
        {
            Transform p = Group(name, parent);
            p.localPosition = pos;
            Part("Post", p, new Vector3(0f, PostHeight * 0.5f, 0f), new Vector3(PostSize, PostHeight, PostSize), trimMat);
            Part("PostCap", p, new Vector3(0f, PostHeight + CapH * 0.5f, 0f), new Vector3(CapSize, CapH, CapSize), trimMat, default, false);
        }

        private static void AddRails(Transform parent, float spacing)
        {
            // rails run between posts: length = spacing - 0.10 so they sink 0.015 into both posts
            for (int i = 0; i < RailNames.Length; i++)
            {
                Part(RailNames[i], parent, new Vector3(0f, RailYs[i], 0f), new Vector3(spacing - 0.10f, RailH, RailD), railMat, default, false);
            }
        }

        private static void AddBlocker(GameObject root, float width)
        {
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, PostHeight * 0.5f, 0f);
            box.size = new Vector3(width, PostHeight, 0.13f);
        }

        private static GameObject BuildPost()
        {
            var root = new GameObject("Fence_Post");
            AddPost(root.transform, "PostRoot", Vector3.zero);
            return root;
        }

        private static GameObject BuildRails(string name, float spacing)
        {
            var root = new GameObject(name);
            AddRails(Group("Rails", root.transform), spacing);
            AddBlocker(root, spacing + PostSize);
            return root;
        }

        private static GameObject BuildSegment()
        {
            var root = new GameObject("Fence_Segment");
            AddPost(root.transform, "Post_L", new Vector3(-1f, 0f, 0f));
            AddPost(root.transform, "Post_R", new Vector3(1f, 0f, 0f));
            AddRails(Group("Rails", root.transform), 2f);
            AddBlocker(root, 2f + PostSize);
            return root;
        }

        private static GameObject BuildCorner()
        {
            var root = new GameObject("Fence_Corner");
            Transform t = root.transform;
            Part("Post", t, new Vector3(0f, 0.55f, 0f), new Vector3(0.16f, 1.10f, 0.16f), trimMat);
            Part("PostCap", t, new Vector3(0f, 1.10f + CapH * 0.5f, 0f), new Vector3(0.21f, CapH, 0.21f), trimMat, default, false);
            Transform armX = Group("Arm_X", t);
            Transform armZ = Group("Arm_Z", t);
            for (int i = 0; i < RailNames.Length; i++)
            {
                Part(RailNames[i], armX, new Vector3(0.49f, RailYs[i], 0f), new Vector3(0.92f, RailH, RailD), railMat);
                Part(RailNames[i], armZ, new Vector3(0f, RailYs[i], 0.49f), new Vector3(RailD, RailH, 0.92f), railMat);
            }

            return root;
        }

        private static GameObject BuildGate()
        {
            var root = new GameObject("Fence_Gate");
            Transform t = root.transform;
            for (int s = 0; s < 2; s++)
            {
                Transform p = Group(s == 0 ? "GatePost_L" : "GatePost_R", t);
                p.localPosition = new Vector3(s == 0 ? -GateHalf : GateHalf, 0f, 0f);
                Part("Post", p, new Vector3(0f, 0.65f, 0f), new Vector3(0.14f, 1.30f, 0.14f), trimMat);
                Part("PostCap", p, new Vector3(0f, 1.30f + CapH * 0.5f, 0f), new Vector3(0.19f, CapH, 0.19f), trimMat, default, false);
            }

            // Leaf 1.82 m wide, hinged at the RIGHT post, swung open toward local +Z (east half of
            // the opening, local x +0.45..+0.93) so the leaf never hangs over the left post side.
            Transform hinge = Group("Gate_Hinge_R", t);
            hinge.localPosition = new Vector3(0.925f, 0.08f, 0f);
            hinge.localEulerAngles = new Vector3(0f, -105f, 0f);
            const float w = 1.82f;
            float cx = w * 0.5f;
            Part("Leaf_Rail_Top", hinge, new Vector3(cx, 0.98f, 0f), new Vector3(w, 0.10f, 0.05f), railMat);
            Part("Leaf_Rail_Mid", hinge, new Vector3(cx, 0.56f, 0f), new Vector3(w, 0.10f, 0.05f), railMat);
            Part("Leaf_Rail_Bottom", hinge, new Vector3(cx, 0.14f, 0f), new Vector3(w, 0.10f, 0.05f), railMat);
            Part("Leaf_Stile_Left", hinge, new Vector3(0.05f, 0.56f, 0.035f), new Vector3(0.07f, 1.0f, 0.04f), trimMat);
            Part("Leaf_Stile_Right", hinge, new Vector3(w - 0.05f, 0.56f, 0.035f), new Vector3(0.07f, 1.0f, 0.04f), trimMat);
            Part("Leaf_Brace", hinge, new Vector3(cx, 0.56f, 0.055f), new Vector3(1.70f, 0.08f, 0.035f), trimMat, new Vector3(0f, 0f, 23.4f));
            Part("Leaf_Handle", hinge, new Vector3(w - 0.12f, 0.60f, 0.095f), new Vector3(0.05f, 0.16f, 0.05f), metalMat, default, false);
            return root;
        }

        private static GameObject BuildEnclosure()
        {
            var root = new GameObject("Fence_FarmEnclosure");
            Transform t = root.transform;
            float xW = XMin, xE = XMax, zN = ZNorth, zS = ZSouth;

            Transform corners = Group("Corners", t);
            Inst(CornerPath, corners, "Corner_SW", new Vector3(xW, 0f, zS), new Vector3(0f, 0f, 0f));
            Inst(CornerPath, corners, "Corner_SE", new Vector3(xE, 0f, zS), new Vector3(0f, 270f, 0f));
            Inst(CornerPath, corners, "Corner_NE", new Vector3(xE, 0f, zN), new Vector3(0f, 180f, 0f));
            Inst(CornerPath, corners, "Corner_NW", new Vector3(xW, 0f, zN), new Vector3(0f, 90f, 0f));

            Transform posts = Group("Posts", t);
            // North side: gate posts serve x = 0.5 and 2.5 (Gate_North at GateX = 1.5); the rest of
            // the north side is filled by 2 m rails 3.5 / 5.5 + 1 m rails 7.0 up to the NE corner arm.
            Inst(PostPath, posts, "Post_North_4_5", new Vector3(4.5f, 0f, zN), Vector3.zero);
            Inst(PostPath, posts, "Post_North_6_5", new Vector3(6.5f, 0f, zN), Vector3.zero);
            Inst(PostPath, posts, "Post_North_7_5", new Vector3(7.5f, 0f, zN), Vector3.zero);
            Inst(PostPath, posts, "Post_South_0_5", new Vector3(0.5f, 0f, zS), Vector3.zero);
            Inst(PostPath, posts, "Post_South_2_5", new Vector3(2.5f, 0f, zS), Vector3.zero);
            Inst(PostPath, posts, "Post_South_4_5", new Vector3(4.5f, 0f, zS), Vector3.zero);
            Inst(PostPath, posts, "Post_South_6_5", new Vector3(6.5f, 0f, zS), Vector3.zero);
            Inst(PostPath, posts, "Post_South_7_5", new Vector3(7.5f, 0f, zS), Vector3.zero);
            // West side: plain posts at z = -8.8 and -6.8 with NO rails between them -> an open
            // 1.87 m gateway so spawn slot 2 (0, 0, -8.2) walks west to the yard without any leaf
            // that could swing into the Economy stations. South of the gateway the west side is
            // fenced again down to the moved SW corner; the east side keeps posts + rails all the
            // way to the new (deeper) south side.
            Inst(PostPath, posts, "Post_West_8_8", new Vector3(xW, 0f, -8.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_West_6_8", new Vector3(xW, 0f, -6.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_West_10_8", new Vector3(xW, 0f, -10.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_West_12_8", new Vector3(xW, 0f, -12.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_West_14_8", new Vector3(xW, 0f, -14.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_West_16_8", new Vector3(xW, 0f, -16.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_East_8_8", new Vector3(xE, 0f, -8.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_East_6_8", new Vector3(xE, 0f, -6.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_East_10_8", new Vector3(xE, 0f, -10.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_East_12_8", new Vector3(xE, 0f, -12.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_East_14_8", new Vector3(xE, 0f, -14.8f), Vector3.zero);
            Inst(PostPath, posts, "Post_East_16_8", new Vector3(xE, 0f, -16.8f), Vector3.zero);

            Transform rails = Group("Rails", t);
            Inst(RailsPath, rails, "Rails_North_2m_Center3_5", new Vector3(3.5f, 0f, zN), Vector3.zero);
            Inst(RailsPath, rails, "Rails_North_2m_Center5_5", new Vector3(5.5f, 0f, zN), Vector3.zero);
            Inst(Rails1mPath, rails, "Rails_North_1m_Center7_0", new Vector3(7.0f, 0f, zN), Vector3.zero);
            Inst(RailsPath, rails, "Rails_South_2m_Center1_5", new Vector3(1.5f, 0f, zS), Vector3.zero);
            Inst(RailsPath, rails, "Rails_South_2m_Center3_5", new Vector3(3.5f, 0f, zS), Vector3.zero);
            Inst(RailsPath, rails, "Rails_South_2m_Center5_5", new Vector3(5.5f, 0f, zS), Vector3.zero);
            Inst(Rails1mPath, rails, "Rails_South_1m_Center7_0", new Vector3(7.0f, 0f, zS), Vector3.zero);
            // Side fences from the north corners down to the SW/SE corners at zS: posts every
            // 2 m from -6.8 to -16.8, one 2 m rail between each pair, and the last rail
            // (centre -17.8, spans -16.8..-18.8) meets the 1 m corner arm (covers -18.05..-19.05).
            for (int i = 0; i < 6; i++)
            {
                float z = -7.8f - i * 2f;
                string suffix = Mathf.Abs(z).ToString("F1", System.Globalization.CultureInfo.InvariantCulture).Replace('.', '_');
                Inst(RailsPath, rails, "Rails_East_2m_CenterZ_" + suffix, new Vector3(xE, 0f, z), new Vector3(0f, 90f, 0f));
                Inst(RailsPath, rails, "Rails_West_2m_CenterZ_" + suffix, new Vector3(xW, 0f, z), new Vector3(0f, 90f, 0f));
            }

            Transform gate = Group("Gate", t);
            Inst(GatePath, gate, "Gate_North", new Vector3(GateX, 0f, zN), Vector3.zero);
            return root;
        }
    }
}
