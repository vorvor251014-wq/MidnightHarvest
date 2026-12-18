using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the networked farm prefab (Assets/Resources/Network/FarmManager.prefab).
    /// Safe to run again - it recreates the prefab.
    /// </summary>
    public static class FarmManagerPrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/FarmManager.prefab";

        [MenuItem("ChromaDemo/Farm/Rebuild FarmManager Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            AssetDatabase.Refresh();

            var root = new GameObject("FarmManager");
            root.AddComponent<NetworkObject>();
            FarmManager farm = root.AddComponent<FarmManager>();
            var farmSo = new SerializedObject(farm);
            farmSo.FindProperty("plotCount").intValue = FarmRules.DefaultPlotCount;
            farmSo.FindProperty("autoSupplySeeds").boolValue = false;
            farmSo.FindProperty("autoSupplyFertilizer").boolValue = false;
            farmSo.FindProperty("dailySeedSupply").intValue = FarmRules.TemporaryDailySeedSupply;
            farmSo.FindProperty("dailyFertilizerSupply").intValue = FarmRules.TemporaryDailyFertilizerSupply;
            farmSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);

            Debug.Log("[FarmManagerPrefabBuilder] Built " + PrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
