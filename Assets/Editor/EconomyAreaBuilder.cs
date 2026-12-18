using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the greybox economy area for Coop_Test: two URP/Lit materials under
    /// Assets/Materials/Economy and two stall objects along the south wall (SeedShop, RiceBuyer),
    /// each with a BoxCollider + EconomyStationView and a Body primitive child.
    /// Tax payment moved to the Castle Guard NPC at the castle gate (see CoopTestSceneBuilder.BuildVillagers,
    /// child "TaxStation" with EconomyStationView Kind=TaxCollector). Safe to run again.
    /// </summary>
    public static class EconomyAreaBuilder
    {
        public const string MaterialsDir = "Assets/Materials/Economy";
        public const string EconomyRootName = "Economy";
        public const string StationsParentName = "Stations";
        public const float StationWidth = 1.2f;
        public const float StationHeight = 1.4f;
        public const float StationDepth = 0.8f;

        public static readonly EconomyStationKind[] StationOrder =
        {
            EconomyStationKind.SeedShop,
            EconomyStationKind.RiceBuyer,
        };

        public static Vector3 StationPosition(EconomyStationKind kind)
        {
            switch (kind)
            {
                case EconomyStationKind.SeedShop:
                    return new Vector3(-6.8f, 0f, -8.9f);
                case EconomyStationKind.RiceBuyer:
                    return new Vector3(-4.4f, 0f, -8.9f);
                default:
                    return Vector3.zero;
            }
        }

        public static EconomyStationView[] BuildStations()
        {
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();

            Material seedStall = CreateOrUpdateMaterial("M_SeedStall", new Color(0.30f, 0.62f, 0.35f));
            Material riceBuyer = CreateOrUpdateMaterial("M_RiceBuyer", new Color(0.85f, 0.68f, 0.18f));

            var economyRoot = new GameObject(EconomyRootName);
            var stationsParent = new GameObject(StationsParentName);
            stationsParent.transform.SetParent(economyRoot.transform, false);

            var views = new EconomyStationView[StationOrder.Length];
            for (int i = 0; i < StationOrder.Length; i++)
            {
                EconomyStationKind kind = StationOrder[i];
                Material material = kind == EconomyStationKind.SeedShop ? seedStall : riceBuyer;

                var stationGo = new GameObject("Station_" + kind);
                stationGo.transform.SetParent(stationsParent.transform, false);
                stationGo.transform.localPosition = StationPosition(kind);

                BoxCollider box = stationGo.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, StationHeight * 0.5f, 0f);
                box.size = new Vector3(StationWidth, StationHeight, StationDepth);

                CreateChildCube(
                    "Body",
                    stationGo.transform,
                    new Vector3(0f, StationHeight * 0.5f, 0f),
                    new Vector3(StationWidth, StationHeight, StationDepth),
                    material);

                EconomyStationView view = stationGo.AddComponent<EconomyStationView>();
                var viewSo = new SerializedObject(view);
                viewSo.FindProperty("kind").enumValueIndex = (int)kind;
                viewSo.ApplyModifiedPropertiesWithoutUndo();
                views[i] = view;
            }

            return views;
        }

        private static Material CreateOrUpdateMaterial(string name, Color baseColor)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[EconomyAreaBuilder] URP/Lit shader not found.");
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
