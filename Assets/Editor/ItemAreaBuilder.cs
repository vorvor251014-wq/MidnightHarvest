using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the greybox item shop for Coop_Test: five URP/Lit materials under
    /// Assets/Materials/Items and five stations along the north wall (ManaPotion, WaterSprayer,
    /// StormStaff, ManaRootRing, BagUpgrade), each with a BoxCollider + ItemShopView and a Body
    /// primitive child. Safe to run again.
    /// </summary>
    public static class ItemAreaBuilder
    {
        public const string MaterialsDir = "Assets/Materials/Items";
        public const string ShopRootName = "ItemShop";
        public const string StationsParentName = "Stations";
        public const float StationWidth = 1.0f;
        public const float StationHeight = 1.2f;
        public const float StationDepth = 0.8f;
        public const float StationFirstX = -6.8f;
        public const float StationPitchX = 1.4f;
        public const float StationZ = 8.9f;

        public const string ManaPotionStationName = "Station_ManaPotion";
        public const string WaterSprayerStationName = "Station_WaterSprayer";
        public const string StormStaffStationName = "Station_StormStaff";
        public const string ManaRootRingStationName = "Station_ManaRootRing";
        public const string BagUpgradeStationName = "Station_BagUpgrade";

        public static Vector3 StationPosition(int index)
        {
            return new Vector3(StationFirstX + index * StationPitchX, 0f, StationZ);
        }

        public static ItemShopView[] BuildStations()
        {
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();

            Material potionMaterial = CreateOrUpdateMaterial("M_ManaPotion", new Color(0.20f, 0.45f, 0.85f));
            Material sprayerMaterial = CreateOrUpdateMaterial("M_WaterSprayer", new Color(0.20f, 0.70f, 0.75f));
            Material staffMaterial = CreateOrUpdateMaterial("M_StormStaff", new Color(0.55f, 0.30f, 0.80f));
            Material ringMaterial = CreateOrUpdateMaterial("M_ManaRootRing", new Color(0.25f, 0.65f, 0.45f));
            Material bagMaterial = CreateOrUpdateMaterial("M_BagUpgrade", new Color(0.55f, 0.42f, 0.25f));

            var shopRoot = new GameObject(ShopRootName);
            var stationsParent = new GameObject(StationsParentName);
            stationsParent.transform.SetParent(shopRoot.transform, false);

            var views = new ItemShopView[5];
            views[0] = CreateStation(stationsParent.transform, 0, ManaPotionStationName, ShopOfferKind.ManaPotion, string.Empty, potionMaterial);
            views[1] = CreateStation(stationsParent.transform, 1, WaterSprayerStationName, ShopOfferKind.Gear, ItemCatalogBuilder.WaterSprayerId, sprayerMaterial);
            views[2] = CreateStation(stationsParent.transform, 2, StormStaffStationName, ShopOfferKind.Gear, ItemCatalogBuilder.StormStaffId, staffMaterial);
            views[3] = CreateStation(stationsParent.transform, 3, ManaRootRingStationName, ShopOfferKind.Gear, ItemCatalogBuilder.ManaRootRingId, ringMaterial);
            views[4] = CreateStation(stationsParent.transform, 4, BagUpgradeStationName, ShopOfferKind.BagUpgrade, string.Empty, bagMaterial);
            return views;
        }

        private static ItemShopView CreateStation(Transform parent, int index, string name, ShopOfferKind kind, string itemId, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = StationPosition(index);

            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, StationHeight * 0.5f, 0f);
            box.size = new Vector3(StationWidth, StationHeight, StationDepth);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, StationHeight * 0.5f, 0f);
            body.transform.localScale = new Vector3(StationWidth, StationHeight, StationDepth);
            Collider collider = body.GetComponent<Collider>();
            if (collider != null)
            {
                Object.DestroyImmediate(collider);
            }

            body.GetComponent<MeshRenderer>().sharedMaterial = material;

            ItemShopView view = go.AddComponent<ItemShopView>();
            view.Configure(kind, itemId);
            return view;
        }

        private static Material CreateOrUpdateMaterial(string name, Color baseColor)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[ItemAreaBuilder] URP/Lit shader not found.");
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
    }
}
