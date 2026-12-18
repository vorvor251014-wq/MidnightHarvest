using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the networked lobby manager prefab (Assets/Resources/Network/LobbyManager.prefab).
    /// Safe to run again - it recreates the prefab.
    /// </summary>
    public static class LobbyManagerPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/LobbyManager.prefab";

        [MenuItem("ChromaDemo/Lobby/Rebuild LobbyManager Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            AssetDatabase.Refresh();

            var root = new GameObject("LobbyManager");
            root.AddComponent<NetworkObject>();
            root.AddComponent<LobbyManager>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);

            Debug.Log("[LobbyManagerPrefabBuilder] Built " + PrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
