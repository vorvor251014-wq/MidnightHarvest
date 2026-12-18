using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the networked economy prefab (Assets/Resources/Network/EconomyManager.prefab).
    /// Safe to run again - it recreates the prefab.
    /// </summary>
    public static class EconomyManagerPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/EconomyManager.prefab";

        [MenuItem("ChromaDemo/Economy/Rebuild EconomyManager Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            AssetDatabase.Refresh();

            var root = new GameObject("EconomyManager");
            root.AddComponent<NetworkObject>();
            EconomyManager economy = root.AddComponent<EconomyManager>();
            var economySo = new SerializedObject(economy);
            economySo.FindProperty("startingMoney").intValue = EconomyRules.StartingMoney;
            economySo.FindProperty("debtCeiling").intValue = EconomyRules.DebtCeiling;
            economySo.FindProperty("maxOverdueRounds").intValue = EconomyRules.MaxOverdueRounds;
            economySo.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);

            Debug.Log("[EconomyManagerPrefabBuilder] Built " + PrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
