using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the standalone networked PlayerInventory prefab (Assets/Resources/Network/PlayerInventory.prefab).
    /// The real game carries PlayerInventory on the NetworkPlayer prefab; this asset exists so
    /// PlayMode tests can spawn a valid (registered, hashed) NetworkObject with only the inventory
    /// component. Safe to run again.
    /// </summary>
    public static class PlayerInventoryPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/PlayerInventory.prefab";

        [MenuItem("ChromaDemo/Items/Rebuild PlayerInventory Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            AssetDatabase.Refresh();

            var root = new GameObject("PlayerInventory");
            root.AddComponent<NetworkObject>();
            root.AddComponent<PlayerInventory>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);

            Debug.Log("[PlayerInventoryPrefabBuilder] Built " + PrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
