using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>Places the village art and moves the existing rice interaction without rebuilding the scene.</summary>
    public static class VillageSceneInstaller
    {
        public const string RootName = "Village";
        public const string RiceBuyerName = "Villager_RiceBuyer";
        public static readonly Vector3 MarketPosition = new Vector3(0f, 0f, -47f);
        public static readonly Vector3 RiceStationPosition = new Vector3(0f, 0f, -45.93f);

        private struct Placement
        {
            public string Path, Name;
            public Vector3 Position;
            public float Yaw;
            public Placement(string path, string name, float x, float z, float yaw = 0f)
            {
                Path = path; Name = name; Position = new Vector3(x, 0f, z); Yaw = yaw;
            }
        }

        private static readonly Placement[] Pieces =
        {
            new Placement("Assets/Art/Environment/Village/Village_Signpost.prefab", "Village_Signpost", 0f, -42.5f),
            new Placement("Assets/Art/Environment/Village/Village_RiceMarket.prefab", "Village_RiceMarket", 0f, -47f),
            new Placement("Assets/Art/Characters/NPC_RiceBuyer.prefab", RiceBuyerName, 0f, -47.65f),
            new Placement("Assets/Art/Environment/Village/Village_Well.prefab", "Village_Well", 4.6f, -50f),
            new Placement("Assets/Art/Environment/Village/Village_House_B.prefab", "Village_House_B", -6.2f, -53.8f, 6f),
            new Placement("Assets/Art/Environment/Village/Village_House_A.prefab", "Village_House_A", 5f, -53.6f, -8f),
            new Placement("Assets/Art/Environment/Village/Village_House_C.prefab", "Village_House_C", -1.2f, -59.8f),
            new Placement("Assets/Art/Environment/Village/Village_Lantern.prefab", "Village_Lantern_1", -2.6f, -43.6f),
            new Placement("Assets/Art/Environment/Village/Village_Lantern.prefab", "Village_Lantern_2", 2.6f, -43.6f),
            new Placement("Assets/Art/Environment/Village/Village_Lantern.prefab", "Village_Lantern_3", -1.7f, -50.8f),
            new Placement("Assets/Art/Environment/Village/Village_Lantern.prefab", "Village_Lantern_4", 1.6f, -50.8f),
        };

        /// <summary>Installs once; refuses to replace an existing village or modify an unexpected scene.</summary>
        public static bool Install(Scene scene, bool allowUnsavedBuilderScene = false)
        {
            bool validPath = scene.path == CoopTestSceneBuilder.ScenePath || (allowUnsavedBuilderScene && string.IsNullOrEmpty(scene.path));
            if (!scene.IsValid() || !scene.isLoaded || !validPath ||
                SceneManager.GetActiveScene() != scene)
            {
                Debug.LogError("[VillageSceneInstaller] Open Coop_Test as the active scene first.");
                return false;
            }
            if (GameObject.Find(RootName) != null)
            {
                Debug.LogError("[VillageSceneInstaller] A Village already exists; no objects were replaced.");
                return false;
            }

            GameObject station = GameObject.Find("Economy/Stations/Station_RiceBuyer");
            GameObject seed = GameObject.Find("Economy/Stations/Station_SeedShop");
            GameObject merchant = GameObject.Find("Villagers/Villager_SeedAndRiceMerchant");
            if (station == null || seed == null || merchant == null || station.GetComponent<BoxCollider>() == null ||
                station.GetComponent<EconomyStationView>() == null || station.GetComponent<EconomyStationView>().Kind != EconomyStationKind.RiceBuyer)
            {
                Debug.LogError("[VillageSceneInstaller] Expected rice station, seed stall or merchant missing; nothing changed.");
                return false;
            }
            foreach (Placement placement in Pieces)
            {
                if (AssetDatabase.LoadAssetAtPath<GameObject>(placement.Path) == null)
                {
                    Debug.LogError("[VillageSceneInstaller] Missing prefab " + placement.Path + "; nothing changed.");
                    return false;
                }
            }

            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            foreach (Placement placement in Pieces)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(placement.Path);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = placement.Name;
                instance.transform.SetParent(root.transform, false);
                instance.transform.position = placement.Position;
                instance.transform.rotation = Quaternion.Euler(0f, placement.Yaw, 0f);
            }

            // Keep the station's identity and gameplay component, but use the village market art.
            station.transform.position = RiceStationPosition;
            station.transform.rotation = Quaternion.identity;
            BoxCollider hitBox = station.GetComponent<BoxCollider>();
            hitBox.center = new Vector3(0f, 1.1f, 0f);
            hitBox.size = new Vector3(2.8f, 2.2f, 0.16f);
            Transform body = station.transform.Find("Body");
            Transform oldArt = station.transform.Find("StationArt");
            if (body != null) body.gameObject.SetActive(false);
            if (oldArt != null) oldArt.gameObject.SetActive(false);

            Vector3 merchantPosition = merchant.transform.position;
            merchantPosition.x = seed.transform.position.x;
            merchant.transform.position = merchantPosition;
            EditorSceneManager.MarkSceneDirty(scene);
            return true;
        }

        [MenuItem("ChromaDemo/Art/Install Village In Open Coop_Test")]
        public static void InstallInOpenScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.isDirty)
            {
                Debug.LogError("[VillageSceneInstaller] Stop Play Mode and save or resolve existing scene changes first.");
                return;
            }
            if (Install(scene))
            {
                if (!EditorSceneManager.SaveScene(scene))
                    Debug.LogError("[VillageSceneInstaller] Village installed but scene save failed.");
            }
        }
    }
}
