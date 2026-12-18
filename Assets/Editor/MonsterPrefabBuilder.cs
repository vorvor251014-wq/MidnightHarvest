using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the greybox monster prefabs (Plan 7) under Assets/Resources/Network/Monsters:
    /// Monster_ManaSlime, Monster_StormBird, Monster_WaterCrab, Monster_RoyalWarden, plus the
    /// MonsterPartPickup prefab under Assets/Resources/Dungeon/Rooms and the URP/Lit materials
    /// under Assets/Materials/Monsters. Safe to run again.
    /// </summary>
    public static class MonsterPrefabBuilder
    {
        public const string MonstersDir = "Assets/Resources/Network/Monsters";
        public const string MaterialsDir = "Assets/Materials/Monsters";
        public const string PartPickupPath = "Assets/Resources/Dungeon/Rooms/MonsterPartPickup.prefab";

        [MenuItem("ChromaDemo/Combat/Rebuild Monster Prefabs")]
        public static void RebuildFromMenu()
        {
            BuildAll();
        }

        public static string PrefabPathFor(MonsterKind kind)
        {
            return MonstersDir + "/" + MonsterRules.MonsterPrefabNameFor(kind) + ".prefab";
        }

        public static void BuildAll()
        {
            Directory.CreateDirectory(MonstersDir);
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory("Assets/Resources/Dungeon/Rooms");
            AssetDatabase.Refresh();

            Material slime = CreateOrUpdateMaterial("M_MonsterSlime", new Color(0.25f, 0.55f, 0.85f));
            Material bird = CreateOrUpdateMaterial("M_MonsterBird", new Color(0.75f, 0.70f, 0.25f));
            Material crab = CreateOrUpdateMaterial("M_MonsterCrab", new Color(0.20f, 0.45f, 0.50f));
            Material boss = CreateOrUpdateMaterial("M_MonsterBoss", new Color(0.55f, 0.10f, 0.12f));
            Material part = CreateOrUpdateMaterial("M_MonsterPart", new Color(0.85f, 0.68f, 0.20f));

            BuildMonster(MonsterKind.ManaSlime, slime, null);
            BuildMonster(MonsterKind.StormBird, bird, null);
            BuildMonster(MonsterKind.WaterCrab, crab, null);
            BuildMonster(MonsterKind.RoyalWarden, boss, boss);
            BuildPartPickup(part);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[MonsterPrefabBuilder] Built " + MonstersDir);
        }

        public static GameObject BuildMonster(MonsterKind kind, Material material, Material accentMaterial)
        {
            var root = new GameObject(MonsterRules.MonsterPrefabNameFor(kind));
            NetworkObject networkObject = root.AddComponent<NetworkObject>();
            NetworkTransform networkTransform = root.AddComponent<NetworkTransform>();
            networkTransform.AuthorityMode = NetworkTransform.AuthorityModes.Server;
            networkTransform.Interpolate = true;
            MonsterAgent agent = root.AddComponent<MonsterAgent>();
            var agentSo = new SerializedObject(agent);
            agentSo.FindProperty("kind").enumValueIndex = (int)kind;
            agentSo.ApplyModifiedPropertiesWithoutUndo();

            switch (kind)
            {
                case MonsterKind.ManaSlime:
                    AddVisual(PrimitiveType.Sphere, "Body", root.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 0.9f, 1.1f), material);
                    break;
                case MonsterKind.StormBird:
                    AddVisual(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 0.8f, 0f), new Vector3(0.6f, 0.8f, 0.6f), material);
                    break;
                case MonsterKind.WaterCrab:
                    AddVisual(PrimitiveType.Cube, "Body", root.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.4f, 0.8f, 1.0f), material);
                    break;
                case MonsterKind.RoyalWarden:
                    AddVisual(PrimitiveType.Capsule, "Body", root.transform, new Vector3(0f, 1.3f, 0f), new Vector3(1.6f, 2.2f, 1.6f), material);
                    AddVisual(PrimitiveType.Cube, "Crown", root.transform, new Vector3(0f, 2.55f, 0f), new Vector3(1.0f, 0.25f, 1.0f), accentMaterial != null ? accentMaterial : material);
                    break;
            }

            string path = PrefabPathFor(kind);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);
            return prefab;
        }

        private static void BuildPartPickup(Material material)
        {
            GameObject pickup = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pickup.name = "MonsterPartPickup";
            pickup.transform.localScale = new Vector3(0.4f, 0.4f, 0.4f);
            BoxCollider box = pickup.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.isTrigger = false;
            }

            MeshRenderer renderer = pickup.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
            }

            pickup.AddComponent<DungeonPartView>();
            PrefabUtility.SaveAsPrefabAsset(pickup, PartPickupPath);
            Object.DestroyImmediate(pickup);
        }

        private static void AddVisual(PrimitiveType type, string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
            }
        }

        private static Material CreateOrUpdateMaterial(string name, Color baseColor)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[MonsterPrefabBuilder] URP/Lit shader not found.");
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
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
