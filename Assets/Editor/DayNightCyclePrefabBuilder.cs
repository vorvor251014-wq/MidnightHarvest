using System.IO;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the networked day/night cycle prefab (Assets/Resources/Network/DayNightCycle.prefab).
    /// Safe to run again - it recreates the prefab.
    /// </summary>
    public static class DayNightCyclePrefabBuilder
    {
        public const string PrefabPath = "Assets/Resources/Network/DayNightCycle.prefab";

        [MenuItem("ChromaDemo/Day Night/Rebuild DayNightCycle Prefab")]
        public static void RebuildFromMenu()
        {
            Build();
        }

        public static GameObject Build()
        {
            Directory.CreateDirectory("Assets/Resources/Network");
            AssetDatabase.Refresh();

            var root = new GameObject("DayNightCycle");
            root.AddComponent<NetworkObject>();
            DayNightCycle cycle = root.AddComponent<DayNightCycle>();
            var cycleSo = new SerializedObject(cycle);
            cycleSo.FindProperty("dayDurationSeconds").floatValue = DayNightClock.DefaultDayDurationSeconds;
            cycleSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            NetworkPlayerPrefabBuilder.RefreshNetworkObjectHash(prefab);

            Debug.Log("[DayNightCyclePrefabBuilder] Built " + PrefabPath);
            return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }
    }
}
