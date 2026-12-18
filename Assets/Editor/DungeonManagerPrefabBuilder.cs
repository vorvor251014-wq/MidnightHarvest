using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the networked dungeon manager prefab (Assets/Resources/Network/DungeonManager.prefab).
    /// Safe to run again - it recreates the prefab.
    /// </summary>
    public static class DungeonManagerPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/DungeonManager.prefab";

        [MenuItem("ChromaDemo/Dungeon/Rebuild DungeonManager Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            AssetDatabase.Refresh();

            var root = new GameObject("DungeonManager");
            root.AddComponent<NetworkObject>();
            DungeonManager dungeon = root.AddComponent<DungeonManager>();
            var dungeonSo = new SerializedObject(dungeon);
            dungeonSo.FindProperty("seedOverride").intValue = 0;
            dungeonSo.ApplyModifiedPropertiesWithoutUndo();

            // Plan 7: monsters spawn/tick server-side from the same network object.
            root.AddComponent<MonsterDirector>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);

            Debug.Log("[DungeonManagerPrefabBuilder] Built " + PrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
