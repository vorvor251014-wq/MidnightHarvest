using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the networked audio relay prefab (Assets/Resources/Network/AudioNet.prefab):
    /// a bare NetworkObject + AudioNet spawned by AudioBootstrap when hosting starts.
    /// Safe to run again - it recreates the prefab.
    /// </summary>
    public static class AudioNetPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/AudioNet.prefab";

        [MenuItem("ChromaDemo/Audio/Rebuild AudioNet Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            AssetDatabase.Refresh();

            var root = new GameObject("AudioNet");
            root.AddComponent<NetworkObject>();
            root.AddComponent<AudioNet>();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);

            Debug.Log("[AudioNetPrefabBuilder] Built " + PrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
