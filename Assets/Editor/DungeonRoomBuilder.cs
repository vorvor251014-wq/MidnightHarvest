using System.IO;
using UnityEditor;
using UnityEngine;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the greybox dungeon room prefabs (Plan 6) under Assets/Resources/Dungeon/Rooms:
    /// Room_Entrance, Room_Start, Room_Combat, Room_Treasure, Room_Stairs, Room_Finale and
    /// RelicPickup, plus the URP/Lit materials under Assets/Materials/Dungeon. Safe to run again.
    /// </summary>
    public static class DungeonRoomBuilder
    {
        public const string RoomsDir = "Assets/Resources/Dungeon/Rooms";
        public const string MaterialsDir = "Assets/Materials/Dungeon";
        public const float WallHeight = DungeonRules.RoomWallHeight;
        public const float WallThickness = 0.5f;
        public const float CeilingY = 4.25f;
        public const float DoorWidth = 2.5f;
        public const float DoorHeight = 2.3f;

        public static readonly Vector3 StairsUpLocal = new Vector3(0f, 0f, 3.5f);
        public static readonly Vector3 StairsDownPadLocal = new Vector3(0f, 0f, 3f);
        public static readonly Vector3 ExitLocal = new Vector3(3.5f, 0f, 4.6f);
        public static readonly Vector3 SellRelicsLocal = new Vector3(-3.5f, 0f, 4.6f);
        public static readonly Vector3 AltarLocal = new Vector3(0f, 0f, 4.2f);
        public const float VendorShopX = -5.3f;

        public static readonly string[] VendorShopNames =
        {
            "Station_ManaPotion", "Station_WaterSprayer", "Station_StormStaff", "Station_ManaRootRing", "Station_BagUpgrade",
        };

        public static readonly ShopOfferKind[] VendorShopKinds =
        {
            ShopOfferKind.ManaPotion, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.BagUpgrade,
        };

        public static readonly string[] VendorShopItemIds =
        {
            "", ItemCatalogBuilder.WaterSprayerId, ItemCatalogBuilder.StormStaffId, ItemCatalogBuilder.ManaRootRingId, "",
        };

        public static readonly Vector3[] MonsterSpawnLocals =
        {
            new Vector3(-2f, 0f, 2f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, -2f),
        };

        private struct RoomMaterials
        {
            public Material floor;
            public Material wall;
            public Material door;
            public Material accent;
            public Material gold;
            public Material vendor;
            public Material altar;
        }

        [MenuItem("ChromaDemo/Dungeon/Rebuild Dungeon Room Prefabs")]
        public static void RebuildFromMenu()
        {
            BuildRooms();
        }

        public static Vector3 VendorShopLocal(int index)
        {
            return new Vector3(VendorShopX, 0f, -2.6f + index * 1.3f);
        }

        public static void BuildRooms()
        {
            Directory.CreateDirectory(RoomsDir);
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();

            var mats = new RoomMaterials
            {
                floor = CreateOrUpdateMaterial("M_DungeonFloor", new Color(0.16f, 0.16f, 0.19f)),
                wall = CreateOrUpdateMaterial("M_DungeonWall", new Color(0.24f, 0.23f, 0.26f)),
                door = CreateOrUpdateMaterial("M_DungeonDoor", new Color(0.30f, 0.27f, 0.22f)),
                accent = CreateOrUpdateMaterial("M_DungeonAccent", new Color(0.55f, 0.28f, 0.20f)),
                gold = CreateOrUpdateMaterial("M_DungeonGold", new Color(0.85f, 0.68f, 0.20f)),
                vendor = CreateOrUpdateMaterial("M_DungeonVendor", new Color(0.35f, 0.25f, 0.55f)),
                altar = CreateOrUpdateMaterial("M_DungeonAltar", new Color(0.50f, 0.12f, 0.14f)),
            };

            for (int k = 0; k <= (int)DungeonRoomKind.Finale; k++)
            {
                CreateRoomPrefab((DungeonRoomKind)k, mats);
            }

            CreateRelicPrefab(mats);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DungeonRoomBuilder] Built " + RoomsDir);
        }

        private static void CreateRoomPrefab(DungeonRoomKind kind, RoomMaterials mats)
        {
            string prefabName = DungeonRules.PrefabNameFor(kind);
            var root = new GameObject(prefabName);

            BuildStructure(root.transform, mats);
            BuildMarkers(root.transform);
            BuildRoomLight(root.transform);

            switch (kind)
            {
                case DungeonRoomKind.Entrance:
                    BuildEntrance(root.transform, mats);
                    break;
                case DungeonRoomKind.Start:
                    BuildStart(root.transform, mats);
                    break;
                case DungeonRoomKind.Combat:
                    BuildCombat(root.transform, mats);
                    break;
                case DungeonRoomKind.Treasure:
                    BuildTreasure(root.transform, mats);
                    break;
                case DungeonRoomKind.Stairs:
                    BuildStairs(root.transform, mats);
                    break;
                case DungeonRoomKind.Finale:
                    BuildFinale(root.transform, mats);
                    break;
            }

            string path = RoomsDir + "/" + prefabName + ".prefab";
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        private static void BuildStructure(Transform root, RoomMaterials mats)
        {
            var structure = new GameObject("Structure").transform;
            structure.SetParent(root, false);
            float size = DungeonRules.RoomSize;
            CreateCube("Floor", structure, new Vector3(0f, -0.25f, 0f), new Vector3(size, 0.5f, size), mats.floor, true);
            CreateCube("Ceiling", structure, new Vector3(0f, CeilingY + 0.15f, 0f), new Vector3(size, 0.3f, size), mats.floor, true);

            var sides = new GameObject("Sides").transform;
            sides.SetParent(root, false);

            string[] names = { "N", "E", "S", "W" };
            Vector3[] positions =
            {
                new Vector3(0f, 0f, 6f), new Vector3(6f, 0f, 0f), new Vector3(0f, 0f, -6f), new Vector3(-6f, 0f, 0f),
            };
            Quaternion[] rotations =
            {
                Quaternion.identity, Quaternion.Euler(0f, 90f, 0f), Quaternion.Euler(0f, 180f, 0f), Quaternion.Euler(0f, 270f, 0f),
            };
            float jambWidth = (DungeonRules.RoomSize - DoorWidth) * 0.5f;
            float jambOffset = DoorWidth * 0.5f + jambWidth * 0.5f;

            for (int d = 0; d < 4; d++)
            {
                Vector3 wallPos = positions[d] + new Vector3(0f, 2f, 0f);
                GameObject wall = CreateCube("Wall_" + names[d], sides, wallPos, new Vector3(DungeonRules.RoomSize, WallHeight, WallThickness), mats.wall, true);
                wall.transform.localRotation = rotations[d];

                var frame = new GameObject("Frame_" + names[d]);
                frame.transform.SetParent(sides, false);
                frame.transform.localPosition = positions[d];
                frame.transform.localRotation = rotations[d];

                CreateCube("Jamb_L", frame.transform, new Vector3(-jambOffset, 2f, 0f), new Vector3(jambWidth, WallHeight, 0.6f), mats.door, true);
                CreateCube("Jamb_R", frame.transform, new Vector3(jambOffset, 2f, 0f), new Vector3(jambWidth, WallHeight, 0.6f), mats.door, true);
                float lintelHeight = WallHeight - DoorHeight;
                CreateCube("Lintel", frame.transform, new Vector3(0f, DoorHeight + lintelHeight * 0.5f - 0.1f, 0f), new Vector3(DoorWidth, lintelHeight, 0.6f), mats.door, true);
                frame.SetActive(false);
            }

            GameObject[] walls =
            {
                sides.Find("Wall_N").gameObject, sides.Find("Wall_E").gameObject, sides.Find("Wall_S").gameObject, sides.Find("Wall_W").gameObject,
            };
            GameObject[] frames =
            {
                sides.Find("Frame_N").gameObject, sides.Find("Frame_E").gameObject, sides.Find("Frame_S").gameObject, sides.Find("Frame_W").gameObject,
            };
            DungeonRoomView view = root.gameObject.AddComponent<DungeonRoomView>();
            view.Configure(walls, frames);
        }

        private static void BuildMarkers(Transform root)
        {
            var markers = new GameObject("Markers").transform;
            markers.SetParent(root, false);
            for (int i = 0; i < DungeonRules.MonsterSpawnMarkerCount; i++)
            {
                CreateMarker("MonsterSpawn_" + i, markers, MonsterSpawnLocals[i]);
            }

            for (int i = 0; i < DungeonRules.RelicSpotCount; i++)
            {
                CreateMarker("RelicSpot_" + i, markers, DungeonRules.RelicSpotLocal(i));
            }
        }

        private static Transform CreateMarker(string name, Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        private static void BuildRoomLight(Transform root)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(0f, 3.4f, 0f);
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.72f, 0.5f);
            light.intensity = 5.5f;
            light.range = 11f;
            light.shadows = LightShadows.None;
        }

        private static void BuildEntrance(Transform root, RoomMaterials mats)
        {
            CreateMarker("SpawnPoint", root, DungeonRules.SpawnLocal);
            GameObject exit = CreateStation("Exit", root, ExitLocal, new Vector3(0f, 1.1f, 0f), new Vector3(1.8f, 2.2f, 0.8f), new Vector3(1.6f, 2.0f, 0.6f), new Vector3(0f, 1.0f, 0f), mats.gold);
            exit.AddComponent<DungeonExitView>();

            var vendors = new GameObject("Vendors").transform;
            vendors.SetParent(root, false);
            GameObject sell = CreateStation("Station_SellRelics", vendors, SellRelicsLocal, new Vector3(0f, 0.8f, 0f), new Vector3(1.4f, 1.6f, 0.8f), new Vector3(1.2f, 1.4f, 0.6f), new Vector3(0f, 0.7f, 0f), mats.vendor);
            sell.AddComponent<DungeonVendorStationView>().Configure(DungeonVendorKind.SellRelics);

            for (int i = 0; i < VendorShopNames.Length; i++)
            {
                Material bodyMat = i % 2 == 0 ? mats.accent : mats.vendor;
                GameObject station = CreateStation(VendorShopNames[i], vendors, VendorShopLocal(i), new Vector3(0f, 0.6f, 0f), new Vector3(0.8f, 1.2f, 0.8f), new Vector3(0.7f, 1.1f, 0.7f), new Vector3(0f, 0.55f, 0f), bodyMat);
                station.AddComponent<DungeonVendorStationView>().Configure(DungeonVendorKind.Shop, VendorShopKinds[i], VendorShopItemIds[i]);
            }
        }

        private static void BuildStart(Transform root, RoomMaterials mats)
        {
            CreateMarker("SpawnPoint", root, DungeonRules.SpawnLocal);
            CreatePad("StairsUp", root, StairsUpLocal, DungeonStairsDirection.Up, mats.door);
            CreateCube("Pillar_NW", root, new Vector3(-3.5f, 2f, 3.5f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Pillar_NE", root, new Vector3(3.5f, 2f, 3.5f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Pillar_SW", root, new Vector3(-3.5f, 2f, -3.5f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Pillar_SE", root, new Vector3(3.5f, 2f, -3.5f), new Vector3(1f, 4f, 1f), mats.wall, true);
        }

        private static void BuildStairs(Transform root, RoomMaterials mats)
        {
            CreatePad("StairsDown", root, StairsDownPadLocal, DungeonStairsDirection.Down, mats.door);
            CreateCube("Pillar_W", root, new Vector3(-3.5f, 2f, 3f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Pillar_E", root, new Vector3(3.5f, 2f, 3f), new Vector3(1f, 4f, 1f), mats.wall, true);
        }

        private static void BuildCombat(Transform root, RoomMaterials mats)
        {
            CreateCube("Pillar_NW", root, new Vector3(-3.6f, 2f, 3.6f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Pillar_NE", root, new Vector3(3.6f, 2f, 3.6f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Pillar_SW", root, new Vector3(-3.6f, 2f, -3.6f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Pillar_SE", root, new Vector3(3.6f, 2f, -3.6f), new Vector3(1f, 4f, 1f), mats.wall, true);
            CreateCube("Crate_A", root, new Vector3(1.8f, 0.5f, -1.8f), new Vector3(1.2f, 1f, 1.2f), mats.accent, true);
            CreateCube("Crate_B", root, new Vector3(-1.8f, 0.5f, 1.8f), new Vector3(1.2f, 1f, 1.2f), mats.accent, true);
        }

        private static void BuildTreasure(Transform root, RoomMaterials mats)
        {
            CreateCube("Pedestal", root, new Vector3(0f, 0.4f, 0f), new Vector3(1.8f, 0.8f, 1.8f), mats.accent, true);
            CreateCube("Chest", root, new Vector3(0f, 1.15f, 0f), new Vector3(1.0f, 0.7f, 1.0f), mats.gold, true);
            CreateCube("Pillar_NW", root, new Vector3(-4.5f, 2f, 4.5f), new Vector3(0.8f, 4f, 0.8f), mats.wall, true);
            CreateCube("Pillar_NE", root, new Vector3(4.5f, 2f, 4.5f), new Vector3(0.8f, 4f, 0.8f), mats.wall, true);
            CreateCube("Pillar_SW", root, new Vector3(-4.5f, 2f, -4.5f), new Vector3(0.8f, 4f, 0.8f), mats.wall, true);
            CreateCube("Pillar_SE", root, new Vector3(4.5f, 2f, -4.5f), new Vector3(0.8f, 4f, 0.8f), mats.wall, true);
        }

        private static void BuildFinale(Transform root, RoomMaterials mats)
        {
            CreateMarker("SpawnPoint", root, DungeonRules.SpawnLocal);
            GameObject altar = CreateStation("Altar", root, AltarLocal, new Vector3(0f, 0.8f, 0f), new Vector3(2.4f, 1.6f, 1.2f), new Vector3(2.2f, 1.5f, 1.0f), new Vector3(0f, 0.75f, 0f), mats.altar);
            altar.AddComponent<DungeonFinaleAltarView>();
            CreatePad("StairsUp", root, new Vector3(-3.8f, 0f, -3.8f), DungeonStairsDirection.Up, mats.door);
            CreateCube("Pillar_W", root, new Vector3(-2.2f, 2f, 4.2f), new Vector3(0.8f, 4f, 0.8f), mats.wall, true);
            CreateCube("Pillar_E", root, new Vector3(2.2f, 2f, 4.2f), new Vector3(0.8f, 4f, 0.8f), mats.wall, true);
        }

        private static void CreateRelicPrefab(RoomMaterials mats)
        {
            GameObject relic = GameObject.CreatePrimitive(PrimitiveType.Cube);
            relic.name = DungeonRules.RelicPrefabName;
            relic.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
            MeshRenderer renderer = relic.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = mats.gold;
            }

            relic.AddComponent<DungeonRelicView>();
            PrefabUtility.SaveAsPrefabAsset(relic, RoomsDir + "/" + DungeonRules.RelicPrefabName + ".prefab");
            Object.DestroyImmediate(relic);
        }

        private static GameObject CreatePad(string name, Transform parent, Vector3 localPosition, DungeonStairsDirection direction, Material material)
        {
            GameObject pad = CreateStation(name, parent, localPosition, new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 1.6f), new Vector3(1.4f, 0.5f, 1.4f), new Vector3(0f, 0.25f, 0f), material);
            pad.AddComponent<DungeonStairsView>().Configure(direction);
            return pad;
        }

        private static GameObject CreateStation(string name, Transform parent, Vector3 localPosition, Vector3 colliderCenter, Vector3 colliderSize, Vector3 bodyScale, Vector3 bodyLocalPosition, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = colliderCenter;
            box.size = colliderSize;
            CreateCube("Body", go.transform, bodyLocalPosition, bodyScale, material, false);
            return go;
        }

        private static GameObject CreateCube(string name, Transform parent, Vector3 localPosition, Vector3 localScale, Material material, bool keepCollider)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            if (!keepCollider)
            {
                Collider collider = go.GetComponent<Collider>();
                if (collider != null)
                {
                    Object.DestroyImmediate(collider);
                }
            }

            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
            }

            return go;
        }

        private static Material CreateOrUpdateMaterial(string name, Color baseColor)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError("[DungeonRoomBuilder] URP/Lit shader not found.");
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
