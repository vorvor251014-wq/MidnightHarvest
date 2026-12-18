using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    // Dr.animal — integrates the Asset Store "Environment Pack: Free Forest Sample" (Supercyan)
    // into the Coop_Test home/farm zone WITHOUT touching the imported source assets:
    //  - creates URP/Lit materials under Assets/Art/Environment/Forest/Materials/ re-using the
    //    pack's diffuse textures with a warm tint (the pack's own materials use the Built-in
    //    Standard shader, which renders pink in URP)
    //  - creates adapted prefabs under Assets/Art/Environment/Forest/Prefabs/Forest_*.prefab:
    //    root at ground centre (y=0), model child auto-scaled to a target height in metres
    //    (the pack is authored for ~1 m characters; our player is 1.8 m), renderers use the URP
    //    materials, optional simple BoxCollider on the root (foliage has none).
    // Safe to run again (materials/prefabs overwritten in place).
    public static class ForestAssetIntegrator
    {
        public const string SourceRoot = "Assets/Supercyan Free Forest Sample";
        public const string ForestDir = "Assets/Art/Environment/Forest";
        public const string MaterialsDir = ForestDir + "/Materials";
        public const string PrefabsDir = ForestDir + "/Prefabs";

        private sealed class MatDef
        {
            public string name, texture;
            public Color tint;
            public float smoothness;
        }

        private static readonly MatDef[] MatDefs =
        {
            new MatDef { name = "M_Forest_Foliage", texture = "Textures/Foliage/forestpack_foliage_diffuse.png", tint = new Color(0.88f, 0.86f, 0.78f), smoothness = 0.05f },
            new MatDef { name = "M_Forest_Fir", texture = "Textures/Tree/Fir/forestpack_tree_fir_diffuse.png", tint = new Color(0.88f, 0.86f, 0.80f), smoothness = 0.05f },
            new MatDef { name = "M_Forest_TreeLeaf", texture = "Textures/Tree/Leaf/forestpack_tree_leaf_diffuse.png", tint = new Color(0.90f, 0.86f, 0.78f), smoothness = 0.05f },
            new MatDef { name = "M_Forest_Stump", texture = "Textures/Tree/Treestump/forestpack_treeStumpAndRoot_diffuse.png", tint = new Color(0.92f, 0.86f, 0.78f), smoothness = 0.05f },
            new MatDef { name = "M_Forest_Stone", texture = "Textures/Stone/forestpack_stone_diffuse.png", tint = new Color(0.86f, 0.84f, 0.80f), smoothness = 0.08f },
            new MatDef { name = "M_Forest_RoadSign", texture = "Textures/SignAndBridge/forestpack_roadSignAndBridge_diffuse.png", tint = new Color(0.95f, 0.90f, 0.82f), smoothness = 0.08f },
        };

        private enum ColliderMode { None, Trunk, FitBox, ThinBox }

        private sealed class PrefabDef
        {
            public string name, model, material;
            public float targetHeight;
            public ColliderMode collider;
        }

        private static readonly PrefabDef[] PrefabDefs =
        {
            new PrefabDef { name = "Forest_Tree_FirTall", model = "Models/Tree/Fir/forestpack_tree_fir_tall.fbx", material = "M_Forest_Fir", targetHeight = 3.45f, collider = ColliderMode.Trunk },
            new PrefabDef { name = "Forest_Tree_Leaf", model = "Models/Tree/Leaf/forestpack_tree_1_leaf_1.FBX", material = "M_Forest_TreeLeaf", targetHeight = 3.20f, collider = ColliderMode.Trunk },
            new PrefabDef { name = "Forest_TreeStump", model = "Models/Tree/Treestump/forestpack_tree_stump_1.FBX", material = "M_Forest_Stump", targetHeight = 0.55f, collider = ColliderMode.FitBox },
            new PrefabDef { name = "Forest_Stone_Large", model = "Models/Stone/forestpack_stone_large_1.fbx", material = "M_Forest_Stone", targetHeight = 0.95f, collider = ColliderMode.FitBox },
            new PrefabDef { name = "Forest_Stone_Medium", model = "Models/Stone/forestpack_stone_medium_1.fbx", material = "M_Forest_Stone", targetHeight = 0.50f, collider = ColliderMode.FitBox },
            new PrefabDef { name = "Forest_RoadSign", model = "Models/SignAndBridge/forestpack_roadSign_westEast_1.FBX", material = "M_Forest_RoadSign", targetHeight = 1.75f, collider = ColliderMode.ThinBox },
            new PrefabDef { name = "Forest_GrassPatch_A", model = "Models/Foliage/Grass/forestpack_foliage_grassPatch_small_1.fbx", material = "M_Forest_Foliage", targetHeight = 0.22f, collider = ColliderMode.None },
            new PrefabDef { name = "Forest_GrassPatch_B", model = "Models/Foliage/Grass/forestpack_foliage_grassPatch_small_2.fbx", material = "M_Forest_Foliage", targetHeight = 0.22f, collider = ColliderMode.None },
            new PrefabDef { name = "Forest_Mushroom_BlueBig", model = "Models/Foliage/Mushroom/forestpack_foliage_mushroom_blue_big.FBX", material = "M_Forest_Foliage", targetHeight = 0.42f, collider = ColliderMode.None },
            new PrefabDef { name = "Forest_Mushroom_RedSmall", model = "Models/Foliage/Mushroom/forestpack_foliage_mushroom_red_small.FBX", material = "M_Forest_Foliage", targetHeight = 0.24f, collider = ColliderMode.None },
        };

        [MenuItem("ChromaDemo/Art/Forest/Rebuild Forest Integration")]
        public static void BuildAll()
        {
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(PrefabsDir);
            AssetDatabase.Refresh();

            var materials = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (MatDef def in MatDefs)
            {
                Material mat = BuildMaterial(def);
                if (mat != null) materials[def.name] = mat;
            }

            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                foreach (PrefabDef def in PrefabDefs)
                {
                    Material mat = null;
                    materials.TryGetValue(def.material, out mat);
                    BuildPrefab(def, mat);
                }
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ForestAssetIntegrator] Built forest materials + prefabs under " + ForestDir);
        }

        private static Material BuildMaterial(MatDef def)
        {
            string texPath = SourceRoot + "/" + def.texture;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null)
            {
                Debug.LogError("[ForestAssetIntegrator] Missing texture " + texPath);
                return null;
            }

            string path = MaterialsDir + "/" + def.name + ".mat";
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

            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            mat.SetColor("_BaseColor", def.tint);
            mat.SetColor("_Color", def.tint);
            mat.SetFloat("_Smoothness", def.smoothness);
            mat.SetFloat("_Metallic", 0f);
            mat.DisableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void BuildPrefab(PrefabDef def, Material mat)
        {
            string fbxPath = SourceRoot + "/" + def.model;
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null)
            {
                Debug.LogError("[ForestAssetIntegrator] Missing model " + fbxPath);
                return;
            }

            GameObject inst = Object.Instantiate(model);
            inst.name = "Model";
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;

            // measure native bounds
            bool has = false;
            Bounds b = new Bounds();
            foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { b = r.bounds; has = true; } else b.Encapsulate(r.bounds);
            }

            if (!has)
            {
                Debug.LogError("[ForestAssetIntegrator] No renderer in " + fbxPath);
                Object.DestroyImmediate(inst);
                return;
            }

            float nativeHeight = Mathf.Max(0.0001f, b.size.y);
            float scale = def.targetHeight / nativeHeight;
            float widthX = b.size.x * scale;
            float widthZ = b.size.z * scale;

            var root = new GameObject(def.name);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localScale = Vector3.one * scale;
            // centre the footprint on the root and sit the lowest point on y = 0
            inst.transform.localPosition = new Vector3(-b.center.x * scale, -b.min.y * scale, -b.center.z * scale);

            if (mat != null)
            {
                foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material[] mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                }
            }

            float h = def.targetHeight;
            switch (def.collider)
            {
                case ColliderMode.Trunk:
                {
                    BoxCollider c = root.AddComponent<BoxCollider>();
                    float s = def.name == "Forest_Tree_FirTall" ? 0.55f : 0.62f;
                    c.center = new Vector3(0f, 0.95f, 0f);
                    c.size = new Vector3(s, 1.9f, s);
                    break;
                }
                case ColliderMode.FitBox:
                {
                    BoxCollider c = root.AddComponent<BoxCollider>();
                    c.center = new Vector3(0f, h * 0.45f, 0f);
                    c.size = new Vector3(widthX * 0.82f, h * 0.9f, widthZ * 0.82f);
                    break;
                }
                case ColliderMode.ThinBox:
                {
                    BoxCollider c = root.AddComponent<BoxCollider>();
                    c.center = new Vector3(0f, h * 0.5f, 0f);
                    c.size = new Vector3(widthX * 0.8f, h * 0.95f, Mathf.Max(0.22f, widthZ * 0.8f));
                    break;
                }
            }

            Debug.Log("[ForestAssetIntegrator] " + def.name + ": native h=" + nativeHeight.ToString("F2") + " w=" + b.size.x.ToString("F2") + " d=" + b.size.z.ToString("F2")
                + " -> scale " + scale.ToString("F3") + " -> target h=" + def.targetHeight.ToString("F2") + " (w=" + widthX.ToString("F2") + ", d=" + widthZ.ToString("F2") + ")");

            PrefabUtility.SaveAsPrefabAsset(root, PrefabsDir + "/" + def.name + ".prefab");
            Object.DestroyImmediate(root);
            if (inst != null) Object.DestroyImmediate(inst);
        }
    }
}
