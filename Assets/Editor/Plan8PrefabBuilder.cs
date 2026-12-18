using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the two new Plan 8 system prefabs in their own folders (Mode A — never touches the
    /// scene, existing prefabs, art or item assets):
    /// - Assets/Resources/Crafting/CraftingTable.prefab (home workbench: BoxCollider +
    ///   CraftingTableView + CraftingStationController + CraftingHud + Body visual)
    /// - Assets/Resources/Ending/RoyalAltar.prefab (stand-in floor-5 altar: BoxCollider +
    ///   DungeonFinaleAltarView + Body visual)
    /// The owner drags CraftingTable.prefab into the home scene manually (see the Placement
    /// Checklist in docs/superpowers/plans/2026-12-16-crafting-skills-ending.md).
    /// </summary>
    public static class Plan8PrefabBuilder
    {
        public const string CraftingTablePrefabPath = "Assets/Resources/Crafting/CraftingTable.prefab";
        public const string RoyalAltarPrefabPath = "Assets/Resources/Ending/RoyalAltar.prefab";
        public const string CraftingTableRootName = "CraftingTable";
        public const string CraftingStationId = "workbench";
        public const string RoyalAltarRootName = "RoyalAltar";
        public const string CraftingTableMaterialDir = "Assets/Materials/Crafting";
        public const string CraftingTableMaterialPath = CraftingTableMaterialDir + "/M_CraftingTable.mat";
        public const string RoyalAltarMaterialDir = "Assets/Materials/Ending";
        public const string RoyalAltarMaterialPath = RoyalAltarMaterialDir + "/M_RoyalAltar.mat";

        [MenuItem("ChromaDemo/Plan8/Rebuild Plan 8 Prefabs")]
        public static void RebuildFromMenu()
        {
            BuildAll();
        }

        public static void BuildAll()
        {
            Directory.CreateDirectory("Assets/Resources/Crafting");
            Directory.CreateDirectory("Assets/Resources/Ending");
            Directory.CreateDirectory(CraftingTableMaterialDir);
            Directory.CreateDirectory(RoyalAltarMaterialDir);
            AssetDatabase.Refresh();

            BuildCraftingTable();
            BuildRoyalAltar();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Plan8PrefabBuilder] Built " + CraftingTablePrefabPath + " + " + RoyalAltarPrefabPath);
        }

        public static GameObject BuildCraftingTable()
        {
            Directory.CreateDirectory(CraftingTableMaterialDir);
            Directory.CreateDirectory("Assets/Resources/Crafting");
            AssetDatabase.Refresh();
            Material material = CreateOrUpdateMaterial(CraftingTableMaterialPath, "M_CraftingTable", new Color(0.45f, 0.30f, 0.18f));

            var root = new GameObject(CraftingTableRootName);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.5f, 0f);
            box.size = new Vector3(1.6f, 1.0f, 0.9f);
            box.isTrigger = false;

            CraftingTableView view = root.AddComponent<CraftingTableView>();
            view.Configure(CraftingStationId);

            CraftingStationController controller = root.AddComponent<CraftingStationController>();
            var controllerSo = new SerializedObject(controller);
            controllerSo.FindProperty("interactRange").floatValue = CraftRules.InteractRange;
            controllerSo.ApplyModifiedPropertiesWithoutUndo();

            CreateChildCube("Body", root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.6f, 1.0f, 0.9f), material);

            var hudGo = new GameObject("CraftingHud");
            hudGo.transform.SetParent(root.transform, false);
            hudGo.AddComponent<CraftingHud>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CraftingTablePrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return prefab;
        }

        public static GameObject BuildRoyalAltar()
        {
            Directory.CreateDirectory(RoyalAltarMaterialDir);
            Directory.CreateDirectory("Assets/Resources/Ending");
            AssetDatabase.Refresh();
            Material material = CreateOrUpdateMaterial(RoyalAltarMaterialPath, "M_RoyalAltar", new Color(0.85f, 0.72f, 0.25f));

            var root = new GameObject(RoyalAltarRootName);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.8f, 0f);
            box.size = new Vector3(2.4f, 1.6f, 1.2f);
            box.isTrigger = false;
            root.AddComponent<DungeonFinaleAltarView>();

            CreateChildCube("Body", root.transform, new Vector3(0f, 0.8f, 0f), new Vector3(2.4f, 1.6f, 1.2f), material);

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, RoyalAltarPrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return prefab;
        }

        private static Material CreateOrUpdateMaterial(string path, string name, Color baseColor)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[Plan8PrefabBuilder] URP/Lit shader not found.");
                shader = Shader.Find("Standard");
            }

            if (mat == null)
            {
                mat = new Material(shader);
                mat.name = name;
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

        private static Renderer CreateChildCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
