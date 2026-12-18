using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    // Dr.animal environment pass for the Plan 6 dungeon rooms (Midnight Harvest).
    // Rebuilds the 7 prefabs under Assets/Resources/Dungeon/Rooms/ with the same contract as
    // DungeonRoomBuilder (root y=0, 12x12 m, Sides/Wall_N|E|S|W + Sides/Frame_N|E|S|W bound to
    // DungeonRoomView.walls/frames [N,E,S,W], Markers/MonsterSpawn_0..2 + RelicSpot_0..2,
    // SpawnPoint, Exit(DungeonExitView), StairsUp/StairsDown(DungeonStairsView), Vendors/
    // Station_SellRelics + Station_{ManaPotion,WaterSprayer,StormStaff,ManaRootRing,BagUpgrade}
    // (DungeonVendorStationView), Altar(DungeonFinaleAltarView), RelicPickup(DungeonRelicView)).
    // Station/marker local positions come from DungeonRoomBuilder/DungeonRules so they stay in sync.
    // Only interior, materials and lighting change. Cindy's DungeonRoomBuilder.cs is not touched.
    // Preview scene: Assets/Scenes/Art/Dungeon_Preview.unity; screenshots via CapturePreviewViews().
    public static class DungeonRoomEnvironmentBuilder
    {
        private const string RoomsDir = DungeonRoomBuilder.RoomsDir; // Assets/Resources/Dungeon/Rooms
        private const string MaterialsDir = "Assets/Materials/Dungeon/Env";
        public const string PreviewScenePath = "Assets/Scenes/Art/Dungeon_Preview.unity";
        private const string ShotDir = "Screenshots";

        private const float Room = DungeonRules.RoomSize;        // 12
        private const float WallH = DungeonRules.RoomWallHeight; // 4.2
        private const float WallT = 0.5f;
        private const float CeilY = DungeonRoomBuilder.CeilingY; // 4.25
        private const float DoorW = DungeonRoomBuilder.DoorWidth;   // 2.5
        private const float DoorH = DungeonRoomBuilder.DoorHeight;  // 2.3
        private const float RoomSpacing = 16f;
        private const float PreviewBaseX = 2000f; // far from Coop_Test (x~0) and dungeon floors (x~300..650)
        // Vendor NPC visual (nested prefab instance of the warm-palette character model; no colliders
        // -> never blocks interaction raycasts). Swapped from Character_Villager_Baked on user request
        // (shop vendors now use the shopkeeper model, same as the home-zone NPCs).
        public const string VendorNpcPrefabPath = "Assets/Art/Characters/Character_PlayerModel.prefab";

        // ------------------------------------------------------------------ material palette

        private sealed class Mats
        {
            public Material floor, wall, ceiling, pillar, pillarDark, trim, beam, carpet, carpetGold, gold, iron, wood,
                vendor, vendorAccent, crystal, flame, flameCool, gem, altarStone, altarCore, pit, rune;
        }

        private static Mats CreateMaterials()
        {
            Directory.CreateDirectory(MaterialsDir);
            AssetDatabase.Refresh();
            return new Mats
            {
                floor = Mat("M_DungeonEnv_Floor", new Color(0.15f, 0.155f, 0.185f), 0.10f),
                wall = Mat("M_DungeonEnv_Wall", new Color(0.24f, 0.24f, 0.27f), 0.05f),
                ceiling = Mat("M_DungeonEnv_Ceiling", new Color(0.06f, 0.06f, 0.08f), 0f),
                pillar = Mat("M_DungeonEnv_Pillar", new Color(0.29f, 0.28f, 0.27f), 0.06f),
                pillarDark = Mat("M_DungeonEnv_PillarDark", new Color(0.17f, 0.17f, 0.185f), 0.05f),
                trim = Mat("M_DungeonEnv_Trim", new Color(0.36f, 0.34f, 0.31f), 0.06f),
                beam = Mat("M_DungeonEnv_Beam", new Color(0.14f, 0.095f, 0.065f), 0.03f),
                carpet = Mat("M_DungeonEnv_Carpet", new Color(0.40f, 0.075f, 0.095f), 0.02f),
                carpetGold = Mat("M_DungeonEnv_CarpetGold", new Color(0.62f, 0.47f, 0.16f), 0.3f, 0.4f),
                gold = Mat("M_DungeonEnv_Gold", new Color(0.85f, 0.68f, 0.22f), 0.55f, 0.75f),
                iron = Mat("M_DungeonEnv_Iron", new Color(0.15f, 0.16f, 0.185f), 0.4f, 0.8f),
                wood = Mat("M_DungeonEnv_Wood", new Color(0.36f, 0.23f, 0.125f), 0.04f),
                vendor = Mat("M_DungeonEnv_Vendor", new Color(0.30f, 0.20f, 0.47f), 0.05f),
                vendorAccent = Mat("M_DungeonEnv_VendorAccent", new Color(0.56f, 0.30f, 0.15f), 0.05f),
                crystal = Mat("M_DungeonEnv_Crystal", new Color(0.30f, 0.85f, 0.78f), 0.2f, 0f, new Color(0.25f, 0.95f, 0.85f)),
                flame = Mat("M_DungeonEnv_Flame", new Color(1.0f, 0.72f, 0.34f), 0.1f, 0f, new Color(2.0f, 1.05f, 0.35f)),
                flameCool = Mat("M_DungeonEnv_FlameCool", new Color(0.55f, 0.82f, 1.0f), 0.1f, 0f, new Color(0.5f, 1.1f, 1.6f)),
                gem = Mat("M_DungeonEnv_RelicGem", new Color(0.98f, 0.80f, 0.35f), 0.3f, 0f, new Color(1.5f, 1.0f, 0.35f)),
                altarStone = Mat("M_DungeonEnv_AltarStone", new Color(0.20f, 0.125f, 0.14f), 0.10f),
                altarCore = Mat("M_DungeonEnv_AltarCore", new Color(0.9f, 0.22f, 0.25f), 0.2f, 0f, new Color(1.3f, 0.18f, 0.22f)),
                pit = Mat("M_DungeonEnv_Pit", new Color(0.02f, 0.02f, 0.03f), 0f),
                rune = Mat("M_DungeonEnv_Rune", new Color(0.18f, 0.55f, 0.5f), 0.1f, 0f, new Color(0.15f, 0.7f, 0.6f)),
            };
        }

        private static Material Mat(string name, Color baseColor, float smoothness, float metallic = 0f, Color? emission = null)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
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
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // ------------------------------------------------------------------ menu entries

        [MenuItem("ChromaDemo/Dungeon/Environment/Rebuild Dungeon Room Prefabs (Env)")]
        public static void BuildAll()
        {
            Mats m = CreateMaterials();
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                SaveRoom(DungeonRoomKind.Entrance, m);
                SaveRoom(DungeonRoomKind.Start, m);
                SaveRoom(DungeonRoomKind.Combat, m);
                SaveRoom(DungeonRoomKind.Treasure, m);
                SaveRoom(DungeonRoomKind.Stairs, m);
                SaveRoom(DungeonRoomKind.Finale, m);
                SaveRelic(m);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DungeonRoomEnvironmentBuilder] Built dungeon room prefabs in " + RoomsDir);
        }

        [MenuItem("ChromaDemo/Dungeon/Environment/Rebuild Dungeon Preview Scene")]
        public static void BuildPreviewScene()
        {
            Scene prev = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(scene);
            try
            {
                ConfigurePreviewAmbient();
                AddPreviewContent(scene);
                EditorSceneManager.SaveScene(scene, PreviewScenePath);
                Debug.Log("[DungeonRoomEnvironmentBuilder] Built " + PreviewScenePath);
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(scene, true);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        [MenuItem("ChromaDemo/Dungeon/Environment/Capture Dungeon Preview Views")]
        public static void CapturePreviewViews()
        {
            Directory.CreateDirectory(ShotDir);
            Scene prev = SceneManager.GetActiveScene();
            Scene temp = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            EditorSceneManager.SetActiveScene(temp);
            try
            {
                ConfigurePreviewAmbient();
                AddPreviewContent(temp);
                const int w = 1280, h = 720;
                for (int i = 0; i < Shots.Length; i++)
                {
                    Camera cam = null;
                    foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    {
                        if (c.name == Shots[i].camera) { cam = c; break; }
                    }

                    if (cam == null) { Debug.LogError("[DungeonRoomEnvironmentBuilder] No camera " + Shots[i].camera); continue; }
                    RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
                    RenderTexture prevActive = RenderTexture.active;
                    RenderTexture prevTarget = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                    tex.Apply();
                    RenderTexture.active = prevActive;
                    cam.targetTexture = prevTarget;
                    File.WriteAllBytes(ShotDir + "/" + Shots[i].file, tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Debug.Log("[DungeonRoomEnvironmentBuilder] Captured " + ShotDir + "/" + Shots[i].file);
                }
            }
            finally
            {
                EditorSceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(temp, true);
            }
        }

        // ------------------------------------------------------------------ preview

        private struct Shot
        {
            public string camera, file;
            public int roomIndex;
            public Vector3 pos, target;
            public float fov;
        }

        private static readonly DungeonRoomKind[] PreviewKinds =
        {
            DungeonRoomKind.Entrance, DungeonRoomKind.Start, DungeonRoomKind.Combat,
            DungeonRoomKind.Treasure, DungeonRoomKind.Stairs, DungeonRoomKind.Finale,
        };

        private static readonly Shot[] Shots =
        {
            new Shot { camera = "Preview_Camera_Entrance", file = "Dungeon_01_Entrance.png", roomIndex = 0, pos = new Vector3(0.7f, 1.65f, -4.9f), target = new Vector3(-0.6f, 1.1f, 2.8f), fov = 66f },
            new Shot { camera = "Preview_Camera_Start", file = "Dungeon_02_Start.png", roomIndex = 1, pos = new Vector3(1.9f, 1.65f, -4.9f), target = new Vector3(-0.3f, 1.0f, 2.6f), fov = 66f },
            new Shot { camera = "Preview_Camera_Combat", file = "Dungeon_03_Combat.png", roomIndex = 2, pos = new Vector3(-0.8f, 1.75f, -4.9f), target = new Vector3(0.3f, 0.8f, 1.6f), fov = 66f },
            new Shot { camera = "Preview_Camera_Treasure", file = "Dungeon_04_Treasure.png", roomIndex = 3, pos = new Vector3(3.6f, 1.8f, -4.9f), target = new Vector3(0f, 0.8f, 0.8f), fov = 66f },
            new Shot { camera = "Preview_Camera_Stairs", file = "Dungeon_05_Stairs.png", roomIndex = 4, pos = new Vector3(1.9f, 1.65f, -1.2f), target = new Vector3(-0.1f, 0.35f, 3.0f), fov = 62f },
            new Shot { camera = "Preview_Camera_Finale", file = "Dungeon_06_Finale.png", roomIndex = 5, pos = new Vector3(0f, 1.75f, -5.1f), target = new Vector3(0f, 1.35f, 4.2f), fov = 72f },
        };

        private static void ConfigurePreviewAmbient()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.09f, 0.095f, 0.12f);
            RenderSettings.fog = false;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 0.1f;
        }

        private static void AddPreviewContent(Scene scene)
        {
            for (int i = 0; i < PreviewKinds.Length; i++)
            {
                float ox = PreviewBaseX + i * RoomSpacing;
                string prefabName = DungeonRules.PrefabNameFor(PreviewKinds[i]);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoomsDir + "/" + prefabName + ".prefab");
                if (prefab == null)
                {
                    Debug.LogError("[DungeonRoomEnvironmentBuilder] Missing prefab " + prefabName);
                    continue;
                }

                GameObject room = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                room.name = "Preview_" + prefabName;
                room.transform.position = new Vector3(ox, 0f, 0f);
            }

            // One relic pickup floating over the middle plinth of the treasure room (preview only).
            GameObject relic = AssetDatabase.LoadAssetAtPath<GameObject>(RoomsDir + "/" + DungeonRules.RelicPrefabName + ".prefab");
            if (relic != null)
            {
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(relic, scene);
                go.name = "Preview_RelicPickup";
                go.transform.position = new Vector3(PreviewBaseX + 3 * RoomSpacing + DungeonRules.RelicSpotLocal(0).x, DungeonRules.RelicSpotLocal(0).y, 0f);
            }

            for (int i = 0; i < Shots.Length; i++)
            {
                float ox = PreviewBaseX + Shots[i].roomIndex * RoomSpacing;
                var camGo = new GameObject(Shots[i].camera);
                camGo.transform.position = new Vector3(ox + Shots[i].pos.x, Shots[i].pos.y, Shots[i].pos.z);
                camGo.transform.LookAt(new Vector3(ox + Shots[i].target.x, Shots[i].target.y, Shots[i].target.z));
                Camera cam = camGo.AddComponent<Camera>();
                cam.fieldOfView = Shots[i].fov;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 60f;
                cam.depth = -10f - i;
            }
        }

        // ------------------------------------------------------------------ low-level helpers

        private static Transform Group(string name, Transform parent, Vector3 localPos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static Transform Marker(string name, Transform parent, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            return go.transform;
        }

        private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat,
            bool collider = false, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static GameObject Disc(string name, Transform parent, Vector3 pos, float diameter, float thickness, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(diameter, thickness * 0.5f, diameter);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        private static void Save(string path, GameObject root)
        {
            bool ok;
            GameObject asset = PrefabUtility.SaveAsPrefabAsset(root, path, out ok);
            if (ok && asset != null) Debug.Log("[DungeonRoomEnvironmentBuilder] Built " + path);
            else Debug.LogError("[DungeonRoomEnvironmentBuilder] Failed to save " + path);
            Object.DestroyImmediate(root);
        }

        private static GameObject Station(string name, Transform parent, Vector3 localPos, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            return go;
        }

        private static void PointLight(Transform parent, string name, Vector3 localPos, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
        }

        // ------------------------------------------------------------------ shared shell

        private static void BuildShell(GameObject root, Mats m, int[] bannerSides, bool coolFlames)
        {
            Transform t = root.transform;
            var structure = Group("Structure", t);
            Box("Floor", structure, new Vector3(0f, -0.25f, 0f), new Vector3(Room, 0.5f, Room), m.floor, true);
            Box("Ceiling", structure, new Vector3(0f, CeilY + 0.15f, 0f), new Vector3(Room, 0.3f, Room), m.ceiling, true);

            // floor border + ceiling beams (decor, no colliders)
            var decor = Group("Decor", structure);
            Box("Floor_Border_N", decor, new Vector3(0f, 0.006f, 5.42f), new Vector3(11.2f, 0.012f, 0.28f), m.pillarDark);
            Box("Floor_Border_S", decor, new Vector3(0f, 0.006f, -5.42f), new Vector3(11.2f, 0.012f, 0.28f), m.pillarDark);
            Box("Floor_Border_E", decor, new Vector3(5.42f, 0.006f, 0f), new Vector3(0.28f, 0.012f, 11.2f), m.pillarDark);
            Box("Floor_Border_W", decor, new Vector3(-5.42f, 0.006f, 0f), new Vector3(0.28f, 0.012f, 11.2f), m.pillarDark);

            var beams = Group("Ceiling_Beams", structure);
            for (int i = -2; i <= 2; i++)
            {
                Box("Beam_X_" + (i + 3), beams, new Vector3(0f, CeilY - 0.08f, i * 2.2f), new Vector3(11.6f, 0.16f, 0.26f), m.beam);
            }

            Box("Beam_Z", beams, new Vector3(0f, CeilY - 0.17f, 0f), new Vector3(0.26f, 0.16f, 11.6f), m.beam);

            var sides = new GameObject("Sides").transform;
            sides.SetParent(t, false);
            string[] names = { "N", "E", "S", "W" };
            Vector3[] positions = { new Vector3(0f, 0f, 6f), new Vector3(6f, 0f, 0f), new Vector3(0f, 0f, -6f), new Vector3(-6f, 0f, 0f) };
            Vector3[] eulers = { new Vector3(0f, 0f, 0f), new Vector3(0f, 90f, 0f), new Vector3(0f, 180f, 0f), new Vector3(0f, 270f, 0f) };
            float jambW = (Room - DoorW) * 0.5f;
            float jambOff = DoorW * 0.5f + jambW * 0.5f;
            float lintelH = WallH - DoorH;

            for (int d = 0; d < 4; d++)
            {
                Transform wall = Group("Wall_" + names[d], sides, positions[d]);
                wall.localEulerAngles = eulers[d];
                Box("Panel", wall, new Vector3(0f, 2f, 0f), new Vector3(Room, WallH, WallT), m.wall, true);
                DecorateWall(wall, m, System.Array.IndexOf(bannerSides, d) >= 0, coolFlames);

                Transform frame = Group("Frame_" + names[d], sides, positions[d]);
                frame.localEulerAngles = eulers[d];
                Box("Jamb_L", frame, new Vector3(-jambOff, 2f, 0f), new Vector3(jambW, WallH, 0.6f), m.trim, true);
                Box("Jamb_R", frame, new Vector3(jambOff, 2f, 0f), new Vector3(jambW, WallH, 0.6f), m.trim, true);
                Box("Lintel", frame, new Vector3(0f, DoorH + lintelH * 0.5f - 0.1f, 0f), new Vector3(DoorW, lintelH, 0.6f), m.trim, true);
                Box("Portal_Header", frame, new Vector3(0f, 2.19f, 0f), new Vector3(DoorW + 0.34f, 0.2f, 0.72f), m.beam);
                Box("Portal_Gem_L", frame, new Vector3(-DoorW * 0.5f + 0.08f, 2.19f, -0.34f), new Vector3(0.12f, 0.12f, 0.1f), m.carpetGold);
                Box("Portal_Gem_R", frame, new Vector3(DoorW * 0.5f - 0.08f, 2.19f, -0.34f), new Vector3(0.12f, 0.12f, 0.1f), m.carpetGold);
                frame.gameObject.SetActive(false);
            }

            GameObject[] walls =
            {
                sides.Find("Wall_N").gameObject, sides.Find("Wall_E").gameObject, sides.Find("Wall_S").gameObject, sides.Find("Wall_W").gameObject,
            };
            GameObject[] frames =
            {
                sides.Find("Frame_N").gameObject, sides.Find("Frame_E").gameObject, sides.Find("Frame_S").gameObject, sides.Find("Frame_W").gameObject,
            };
            root.AddComponent<DungeonRoomView>().Configure(walls, frames);
        }

        private static void DecorateWall(Transform wall, Mats m, bool banner, bool coolFlame)
        {
            Box("Trim_Cornice", wall, new Vector3(0f, 4.06f, -0.30f), new Vector3(11.5f, 0.16f, 0.12f), m.trim);
            Box("Trim_Baseboard", wall, new Vector3(0f, 0.16f, -0.30f), new Vector3(11.5f, 0.32f, 0.10f), m.pillarDark);
            Box("Trim_Course_A", wall, new Vector3(0f, 1.05f, -0.262f), new Vector3(11.5f, 0.06f, 0.024f), m.pillarDark);
            Box("Trim_Course_B", wall, new Vector3(0f, 3.1f, -0.262f), new Vector3(11.5f, 0.06f, 0.024f), m.pillarDark);

            for (int s = 0; s < 2; s++)
            {
                float x = s == 0 ? -4.55f : 4.55f;
                Transform torch = Group(s == 0 ? "Torch_L" : "Torch_R", wall, new Vector3(x, 0f, 0f));
                Box("Bracket", torch, new Vector3(0f, 2.45f, -0.31f), new Vector3(0.18f, 0.42f, 0.09f), m.iron);
                Box("Cup", torch, new Vector3(0f, 2.68f, -0.38f), new Vector3(0.24f, 0.08f, 0.24f), m.iron);
                Box("Flame", torch, new Vector3(0f, 2.85f, -0.38f), new Vector3(0.15f, 0.26f, 0.15f), coolFlame ? m.flameCool : m.flame);
            }

            if (banner)
            {
                Transform b = Group("Banner", wall);
                Box("Rod", b, new Vector3(0f, 3.62f, -0.30f), new Vector3(1.72f, 0.09f, 0.09f), m.carpetGold);
                Box("Cloth", b, new Vector3(0f, 2.55f, -0.285f), new Vector3(1.4f, 2.0f, 0.05f), m.carpet);
                Box("Emblem", b, new Vector3(0f, 2.66f, -0.32f), new Vector3(0.42f, 0.42f, 0.04f), m.carpetGold, false, new Vector3(0f, 0f, 45f));
            }
        }

        private static void BuildMarkers(Transform root)
        {
            var markers = Group("Markers", root);
            for (int i = 0; i < DungeonRules.MonsterSpawnMarkerCount; i++)
            {
                Marker("MonsterSpawn_" + i, markers, DungeonRoomBuilder.MonsterSpawnLocals[i]);
            }

            for (int i = 0; i < DungeonRules.RelicSpotCount; i++)
            {
                Marker("RelicSpot_" + i, markers, DungeonRules.RelicSpotLocal(i));
            }
        }

        private static void SaveRoom(DungeonRoomKind kind, Mats m)
        {
            string prefabName = DungeonRules.PrefabNameFor(kind);
            var root = new GameObject(prefabName);
            switch (kind)
            {
                case DungeonRoomKind.Entrance:
                    BuildShell(root, m, new[] { 1, 3 }, false);
                    BuildMarkers(root.transform);
                    PointLight(root.transform, "Light", new Vector3(0f, 3.4f, 0f), new Color(1f, 0.78f, 0.55f), 9.0f, 15f);
                    PointLight(root.transform, "Light_Fill", new Vector3(0f, 3.0f, -3.2f), new Color(1f, 0.80f, 0.60f), 3.0f, 9f);
                    BuildEntrance(root, m);
                    break;
                case DungeonRoomKind.Start:
                    BuildShell(root, m, new[] { 0, 2 }, false);
                    BuildMarkers(root.transform);
                    PointLight(root.transform, "Light", new Vector3(0f, 3.4f, 0f), new Color(1f, 0.82f, 0.62f), 8.4f, 14f);
                    PointLight(root.transform, "Light_Fill", new Vector3(0f, 3.0f, -3.2f), new Color(1f, 0.84f, 0.66f), 3.0f, 9f);
                    BuildStart(root, m);
                    break;
                case DungeonRoomKind.Combat:
                    BuildShell(root, m, new[] { 0, 2 }, false);
                    BuildMarkers(root.transform);
                    PointLight(root.transform, "Light", new Vector3(0f, 3.4f, 0f), new Color(1f, 0.68f, 0.48f), 9.0f, 15f);
                    PointLight(root.transform, "Light_Fill", new Vector3(0f, 3.0f, -3.2f), new Color(1f, 0.72f, 0.52f), 3.2f, 9f);
                    BuildCombat(root, m);
                    break;
                case DungeonRoomKind.Treasure:
                    BuildShell(root, m, new[] { 0, 2 }, false);
                    BuildMarkers(root.transform);
                    PointLight(root.transform, "Light", new Vector3(0f, 3.4f, 0f), new Color(1f, 0.84f, 0.52f), 9.0f, 14f);
                    PointLight(root.transform, "Light_Fill", new Vector3(0f, 3.0f, -3.2f), new Color(1f, 0.82f, 0.55f), 3.2f, 9f);
                    PointLight(root.transform, "Light_Accent", new Vector3(0f, 2.9f, 1.4f), new Color(0.45f, 0.9f, 0.8f), 3.4f, 7f);
                    BuildTreasure(root, m);
                    break;
                case DungeonRoomKind.Stairs:
                    BuildShell(root, m, new[] { 2 }, true);
                    BuildMarkers(root.transform);
                    PointLight(root.transform, "Light", new Vector3(0f, 3.4f, 0f), new Color(0.82f, 0.90f, 1f), 9.5f, 15f);
                    PointLight(root.transform, "Light_Fill", new Vector3(0f, 3.0f, -3.2f), new Color(0.62f, 0.78f, 1f), 3.2f, 9f);
                    PointLight(root.transform, "Light_Stairs", new Vector3(0f, 2.2f, 3.0f), new Color(0.50f, 0.78f, 1f), 5.2f, 8f);
                    BuildStairs(root, m);
                    break;
                case DungeonRoomKind.Finale:
                    BuildShell(root, m, new[] { 0, 1, 3 }, false);
                    BuildMarkers(root.transform);
                    PointLight(root.transform, "Light", new Vector3(0f, 3.4f, 0f), new Color(1f, 0.66f, 0.45f), 9.5f, 16f);
                    PointLight(root.transform, "Light_Fill", new Vector3(0f, 3.0f, -3.4f), new Color(1f, 0.68f, 0.50f), 3.2f, 9f);
                    PointLight(root.transform, "Light_Altar", new Vector3(0f, 2.6f, 4.4f), new Color(1f, 0.36f, 0.30f), 4.0f, 8f);
                    BuildFinale(root, m);
                    break;
            }

            Save(RoomsDir + "/" + prefabName + ".prefab", root);
        }

        // ------------------------------------------------------------------ shared props

        private static void Pillar(Transform parent, string name, Vector3 pos, float w, float h, float d, Mats m)
        {
            Transform p = Group(name, parent, pos);
            Box("Shaft", p, Vector3.zero, new Vector3(w, h, d), m.pillar, true);
            Box("Base", p, new Vector3(0f, -h * 0.5f + 0.12f, 0f), new Vector3(w + 0.18f, 0.24f, d + 0.18f), m.pillarDark);
            Box("Cap", p, new Vector3(0f, h * 0.5f - 0.11f, 0f), new Vector3(w + 0.18f, 0.22f, d + 0.18f), m.trim);
        }

        private static void Brazier(Transform parent, string name, Vector3 pos, Mats m, bool golden)
        {
            Transform g = Group(name, parent, pos);
            BoxCollider box = g.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0.45f, 0f);
            box.size = new Vector3(0.52f, 0.9f, 0.52f);
            Material metal = golden ? m.gold : m.iron;
            Box("Base", g, new Vector3(0f, 0.07f, 0f), new Vector3(0.48f, 0.14f, 0.48f), m.pillarDark);
            Box("Stem", g, new Vector3(0f, 0.36f, 0f), new Vector3(0.16f, 0.44f, 0.16f), metal);
            Box("Bowl", g, new Vector3(0f, 0.62f, 0f), new Vector3(0.56f, 0.16f, 0.56f), metal);
            Box("Coals", g, new Vector3(0f, 0.715f, 0f), new Vector3(0.4f, 0.1f, 0.4f), m.flame);
        }

        private static void Chandelier(Transform parent, string name, Vector3 hubPos, Mats m, float hub)
        {
            Transform g = Group(name, parent, hubPos);
            float chainLen = Mathf.Max(0.2f, CeilY - hubPos.y);
            Box("Chain", g, new Vector3(0f, chainLen * 0.5f, 0f), new Vector3(0.06f, chainLen, 0.06f), m.iron);
            Box("Hub", g, Vector3.zero, new Vector3(hub, 0.12f, hub), m.iron);
            Box("Ring", g, new Vector3(0f, -0.02f, 0f), new Vector3(hub * 1.4f, 0.1f, hub * 1.4f), m.beam);
            float r = hub * 0.56f;
            for (int i = 0; i < 4; i++)
            {
                float x = (i == 0 || i == 3) ? -r : r;
                float z = (i < 2) ? -r : r;
                Box("Candle_" + i, g, new Vector3(x, 0.16f, z), new Vector3(0.09f, 0.2f, 0.09f), m.flame);
            }
        }

        private static void RelicRune(Transform parent, string name, Vector3 pos, Mats m, bool withPlinth)
        {
            Transform g = Group(name, parent, pos);
            if (withPlinth)
            {
                BoxCollider box = g.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.19f, 0f);
                box.size = new Vector3(0.62f, 0.38f, 0.62f);
                Box("Plinth_Base", g, new Vector3(0f, 0.05f, 0f), new Vector3(0.62f, 0.1f, 0.62f), m.pillarDark);
                Box("Plinth_Column", g, new Vector3(0f, 0.2f, 0f), new Vector3(0.44f, 0.2f, 0.44f), m.pillar);
                Box("Plinth_Top", g, new Vector3(0f, 0.335f, 0f), new Vector3(0.58f, 0.07f, 0.58f), m.trim);
                Box("Plinth_Glow", g, new Vector3(0f, 0.374f, 0f), new Vector3(0.36f, 0.012f, 0.36f), m.rune);
            }

            Box("Rune_Floor", g, new Vector3(0f, 0.012f, 0f), new Vector3(0.86f, 0.022f, 0.86f), m.rune);
        }

        private static void StairsPadVisual(Transform pad, Mats m, bool ascending)
        {
            // visual only; the root BoxCollider (0, 0.3, 0) size (1.6, 0.6, 1.6) stays as the blocker
            Box("Side_Rail_L", pad, new Vector3(-0.8f, 0.62f, 0f), new Vector3(0.1f, 0.5f, 1.5f), m.trim);
            Box("Side_Rail_R", pad, new Vector3(0.8f, 0.62f, 0f), new Vector3(0.1f, 0.5f, 1.5f), m.trim);
            Box("Newel_L", pad, new Vector3(-0.8f, 0.55f, -0.74f), new Vector3(0.14f, 0.92f, 0.14f), m.pillarDark);
            Box("Newel_R", pad, new Vector3(0.8f, 0.55f, -0.74f), new Vector3(0.14f, 0.92f, 0.14f), m.pillarDark);
            Box("NewelCap_L", pad, new Vector3(-0.8f, 1.03f, -0.74f), new Vector3(0.2f, 0.07f, 0.2f), m.gold);
            Box("NewelCap_R", pad, new Vector3(0.8f, 1.03f, -0.74f), new Vector3(0.2f, 0.07f, 0.2f), m.gold);
            if (ascending)
            {
                Box("Step_1", pad, new Vector3(0f, 0.08f, -0.24f), new Vector3(1.4f, 0.16f, 1.0f), m.pillar);
                Box("Step_2", pad, new Vector3(0f, 0.24f, 0.1f), new Vector3(1.24f, 0.16f, 0.8f), m.trim);
                Box("Step_3", pad, new Vector3(0f, 0.4f, 0.38f), new Vector3(1.08f, 0.16f, 0.56f), m.pillar);
                Box("Rune_Glow", pad, new Vector3(0f, 0.49f, 0.38f), new Vector3(0.8f, 0.018f, 0.34f), m.rune);
            }
            else
            {
                Box("Pit", pad, new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.5f, 1.5f), m.pit);
                Material[] stepMats = { m.pillar, m.pillarDark, m.pillarDark, m.pit };
                for (int i = 0; i < 4; i++)
                {
                    Box("Pit_Step_" + (i + 1), pad, new Vector3(0f, 0.512f, -0.56f + i * 0.37f), new Vector3(1.4f, 0.012f, 0.35f), i == 0 ? m.trim : stepMats[i]);
                }

                Box("Pit_Rim_N", pad, new Vector3(0f, 0.505f, 0.73f), new Vector3(1.58f, 0.04f, 0.1f), m.trim);
                Box("Pit_Rim_S", pad, new Vector3(0f, 0.505f, -0.73f), new Vector3(1.58f, 0.04f, 0.1f), m.trim);
                Box("Pit_Rim_E", pad, new Vector3(0.73f, 0.505f, 0f), new Vector3(0.1f, 0.04f, 1.58f), m.trim);
                Box("Pit_Rim_W", pad, new Vector3(-0.73f, 0.505f, 0f), new Vector3(0.1f, 0.04f, 1.58f), m.trim);
            }
        }

        // ------------------------------------------------------------------ rooms

        private static void BuildEntrance(GameObject root, Mats m)
        {
            Transform t = root.transform;
            Marker("SpawnPoint", t, DungeonRules.SpawnLocal);
            Transform decor = Group("Decor", t);

            Box("Carpet_Runner", decor, new Vector3(0f, 0.012f, 0.1f), new Vector3(2.2f, 0.024f, 8.4f), m.carpet);
            Box("Carpet_Border_L", decor, new Vector3(-1.06f, 0.014f, 0.1f), new Vector3(0.16f, 0.028f, 8.4f), m.carpetGold);
            Box("Carpet_Border_R", decor, new Vector3(1.06f, 0.014f, 0.1f), new Vector3(0.16f, 0.028f, 8.4f), m.carpetGold);

            // Exit portal (root BoxCollider + DungeonExitView keep the contract)
            GameObject exit = Station("Exit", t, DungeonRoomBuilder.ExitLocal, new Vector3(0f, 1.1f, 0f), new Vector3(1.8f, 2.2f, 0.8f));
            Transform ex = exit.transform;
            Box("Plinth", ex, new Vector3(0f, 0.09f, 0f), new Vector3(1.8f, 0.18f, 0.72f), m.trim);
            Box("Column_L", ex, new Vector3(-0.72f, 1.1f, 0f), new Vector3(0.28f, 2.0f, 0.56f), m.trim);
            Box("Column_R", ex, new Vector3(0.72f, 1.1f, 0f), new Vector3(0.28f, 2.0f, 0.56f), m.trim);
            Box("Header", ex, new Vector3(0f, 2.06f, 0f), new Vector3(1.8f, 0.28f, 0.62f), m.trim);
            Box("Keystone", ex, new Vector3(0f, 2.06f, -0.33f), new Vector3(0.34f, 0.34f, 0.08f), m.gold);
            Box("Portal_Glow", ex, new Vector3(0f, 1.0f, 0.02f), new Vector3(0.92f, 1.6f, 0.12f), m.gem);
            Box("Portal_Sill", ex, new Vector3(0f, 0.24f, -0.02f), new Vector3(1.16f, 0.08f, 0.5f), m.carpetGold);
            exit.AddComponent<DungeonExitView>();

            var vendors = Group("Vendors", t);
            // Relic appraiser counter
            GameObject sell = Station("Station_SellRelics", vendors, DungeonRoomBuilder.SellRelicsLocal, new Vector3(0f, 0.8f, 0f), new Vector3(1.4f, 1.6f, 0.8f));
            Transform sv = sell.transform;
            Box("Counter", sv, new Vector3(0f, 0.6f, 0f), new Vector3(1.3f, 1.2f, 0.6f), m.vendor);
            Box("CounterTop", sv, new Vector3(0f, 1.25f, 0f), new Vector3(1.5f, 0.1f, 0.7f), m.gold);
            Box("Relic_Display_1", sv, new Vector3(-0.32f, 1.45f, 0f), new Vector3(0.24f, 0.24f, 0.24f), m.gem, false, new Vector3(35f, 45f, 0f));
            Box("Relic_Display_2", sv, new Vector3(0.04f, 1.41f, 0.06f), new Vector3(0.2f, 0.2f, 0.2f), m.crystal, false, new Vector3(35f, 45f, 0f));
            Box("Sign_Post", sv, new Vector3(0f, 1.62f, 0.2f), new Vector3(0.08f, 0.5f, 0.08f), m.beam);
            Box("Sign_Board", sv, new Vector3(0f, 1.92f, 0.2f), new Vector3(0.92f, 0.36f, 0.08f), m.wood);
            Box("Sign_Trim", sv, new Vector3(0f, 2.1f, 0.2f), new Vector3(0.98f, 0.05f, 0.1f), m.carpetGold);
            sell.AddComponent<DungeonVendorStationView>().Configure(DungeonVendorKind.SellRelics);

            for (int i = 0; i < DungeonRoomBuilder.VendorShopNames.Length; i++)
            {
                Material bodyMat = i % 2 == 0 ? m.vendor : m.vendorAccent;
                GameObject station = Station(DungeonRoomBuilder.VendorShopNames[i], vendors, DungeonRoomBuilder.VendorShopLocal(i), new Vector3(0f, 0.6f, 0f), new Vector3(0.8f, 1.2f, 0.8f));
                Transform st = station.transform;
                Box("Stall_Body", st, new Vector3(0f, 0.5f, 0f), new Vector3(0.66f, 1.0f, 0.66f), bodyMat);
                Box("Stall_Shelf", st, new Vector3(0f, 1.02f, 0f), new Vector3(0.8f, 0.08f, 0.8f), m.wood);
                Box("Stall_Canopy", st, new Vector3(0f, 1.12f, 0f), new Vector3(0.94f, 0.08f, 0.94f), i % 2 == 0 ? m.carpet : m.carpetGold);
                Box("Stall_Post_L", st, new Vector3(-0.38f, 0.95f, 0.38f), new Vector3(0.06f, 0.9f, 0.06f), m.beam);
                Box("Stall_Post_R", st, new Vector3(0.38f, 0.95f, 0.38f), new Vector3(0.06f, 0.9f, 0.06f), m.beam);
                Box("Stall_Goods", st, new Vector3(0f, 1.3f, 0f), new Vector3(0.24f, 0.24f, 0.24f), i % 2 == 0 ? m.crystal : m.gem, false, new Vector3(35f, 45f, 0f));
                station.AddComponent<DungeonVendorStationView>().Configure(DungeonVendorKind.Shop, DungeonRoomBuilder.VendorShopKinds[i], DungeonRoomBuilder.VendorShopItemIds[i]);
            }

            // Villager NPCs standing beside the vendor stations (visual only; prefab has no colliders).
            AddVillagerNpcs(t);

            Pillar(decor, "Pillar_NW", new Vector3(-4.9f, 2.1f, 4.9f), 0.7f, 4.2f, 0.7f, m);
            Pillar(decor, "Pillar_NE", new Vector3(4.9f, 2.1f, 4.9f), 0.7f, 4.2f, 0.7f, m);
            Pillar(decor, "Pillar_SW", new Vector3(-4.9f, 2.1f, -4.9f), 0.7f, 4.2f, 0.7f, m);
            Pillar(decor, "Pillar_SE", new Vector3(4.9f, 2.1f, -4.9f), 0.7f, 4.2f, 0.7f, m);
            Chandelier(decor, "Chandelier", new Vector3(0f, 3.25f, 0.2f), m, 0.9f);
        }

        /// <summary>
        /// Adds the vendor NPC visuals (nested instances of Character_PlayerModel.prefab, the
        /// shopkeeper model: straw hat + moustache + overalls + gloves, warm palette) under "NPCs"
        /// in Room_Entrance, beside the vendor stations. The prefab has no collider/script, so the
        /// NPCs cannot block interaction raycasts or player movement. Footprint is 1.52 x 1.49 m
        /// (half 0.758 x 0.744), so positions leave clearance from every station collider, pillar
        /// and marker:
        ///  - NPC_Villager_Shopkeeper  (-4.02, 0, 3.32) yaw 90  -> at the north end of the 5-stall row,
        ///    facing +X into the room; clear of Station_BagUpgrade (x -5.7..-4.9) by 0.136 m and
        ///    SellRelics (z>=4.2) by 0.122 m.
        ///  - NPC_Villager_RelicAppraiser (-1.88, 0, 4.83) yaw 180 -> beside Station_SellRelics counter
        ///    (x -4.2..-2.8, z 4.2..5.0), facing -Z toward the room; 0.162 m right of the counter,
        ///    0.176 m from the north wall.
        /// </summary>
        private static void AddVillagerNpcs(Transform root)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VendorNpcPrefabPath);
            if (prefab == null)
            {
                Debug.LogWarning("[DungeonRoomEnvironmentBuilder] Vendor NPC prefab not found: " + VendorNpcPrefabPath);
                return;
            }
            Transform npcs = Group("NPCs", root);
            PlaceNpc(npcs, prefab, "NPC_Villager_Shopkeeper", new Vector3(-4.02f, 0f, 3.32f), 90f);
            PlaceNpc(npcs, prefab, "NPC_Villager_RelicAppraiser", new Vector3(-1.88f, 0f, 4.83f), 180f);
        }

        private static void PlaceNpc(Transform parent, GameObject prefab, string name, Vector3 localPos, float yaw)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one;
        }

        private static void BuildStart(GameObject root, Mats m)
        {
            Transform t = root.transform;
            Marker("SpawnPoint", t, DungeonRules.SpawnLocal);
            Transform decor = Group("Decor", t);

            Box("Carpet_Runner", decor, new Vector3(0f, 0.012f, -0.05f), new Vector3(1.8f, 0.024f, 5.4f), m.carpet);
            Box("Carpet_Edge_L", decor, new Vector3(-0.86f, 0.014f, -0.05f), new Vector3(0.12f, 0.028f, 5.4f), m.carpetGold);
            Box("Carpet_Edge_R", decor, new Vector3(0.86f, 0.014f, -0.05f), new Vector3(0.12f, 0.028f, 5.4f), m.carpetGold);

            GameObject stairsUp = Station("StairsUp", t, DungeonRoomBuilder.StairsUpLocal, new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 1.6f));
            StairsPadVisual(stairsUp.transform, m, true);
            stairsUp.AddComponent<DungeonStairsView>().Configure(DungeonStairsDirection.Up);

            Pillar(t, "Pillar_NW", new Vector3(-3.5f, 2f, 3.5f), 1f, 4f, 1f, m);
            Pillar(t, "Pillar_NE", new Vector3(3.5f, 2f, 3.5f), 1f, 4f, 1f, m);
            Pillar(t, "Pillar_SW", new Vector3(-3.5f, 2f, -3.5f), 1f, 4f, 1f, m);
            Pillar(t, "Pillar_SE", new Vector3(3.5f, 2f, -3.5f), 1f, 4f, 1f, m);

            Brazier(decor, "Brazier_L", new Vector3(-4.7f, 0f, 0f), m, false);
            Brazier(decor, "Brazier_R", new Vector3(4.7f, 0f, 0f), m, false);
            Chandelier(decor, "Chandelier", new Vector3(0f, 3.3f, -0.4f), m, 0.85f);
        }

        private static void BuildCombat(GameObject root, Mats m)
        {
            Transform t = root.transform;
            Transform decor = Group("Decor", t);

            // arena ring
            Disc("Arena_Ring_Outer", decor, new Vector3(0f, 0.011f, 0f), 5.4f, 0.02f, m.carpet);
            Disc("Arena_Ring_Inner", decor, new Vector3(0f, 0.022f, 0f), 4.7f, 0.02f, m.floor);

            Pillar(t, "Pillar_NW", new Vector3(-3.6f, 2f, 3.6f), 1f, 4f, 1f, m);
            Pillar(t, "Pillar_NE", new Vector3(3.6f, 2f, 3.6f), 1f, 4f, 1f, m);
            Pillar(t, "Pillar_SW", new Vector3(-3.6f, 2f, -3.6f), 1f, 4f, 1f, m);
            Pillar(t, "Pillar_SE", new Vector3(3.6f, 2f, -3.6f), 1f, 4f, 1f, m);

            Box("Crate_A", t, new Vector3(1.8f, 0.5f, -1.8f), new Vector3(1.2f, 1f, 1.2f), m.wood, true, new Vector3(0f, 15f, 0f));
            Box("Crate_B", t, new Vector3(-1.8f, 0.5f, 1.8f), new Vector3(1.2f, 1f, 1.2f), m.wood, true, new Vector3(0f, -12f, 0f));
            Box("Crate_A_Trim", decor, new Vector3(1.8f, 0.98f, -1.8f), new Vector3(1.26f, 0.07f, 1.26f), m.iron, false, new Vector3(0f, 15f, 0f));
            Box("Crate_B_Trim", decor, new Vector3(-1.8f, 0.98f, 1.8f), new Vector3(1.26f, 0.07f, 1.26f), m.iron, false, new Vector3(0f, -12f, 0f));
            Box("Crate_C", decor, new Vector3(3.6f, 0.38f, -0.6f), new Vector3(0.76f, 0.76f, 0.76f), m.wood, true);
            Box("Crate_D", decor, new Vector3(-3.2f, 0.35f, -0.4f), new Vector3(0.7f, 0.7f, 0.7f), m.wood, true, new Vector3(0f, 20f, 0f));

            RelicRune(decor, "RelicSpot_Rune_0", new Vector3(DungeonRules.RelicSpotLocal(0).x, 0f, DungeonRules.RelicSpotLocal(0).z), m, false);

            Brazier(decor, "Brazier_NW", new Vector3(-4.85f, 0f, 4.85f), m, false);
            Brazier(decor, "Brazier_NE", new Vector3(4.85f, 0f, 4.85f), m, false);
            Brazier(decor, "Brazier_SW", new Vector3(-4.85f, 0f, -4.85f), m, false);
            Brazier(decor, "Brazier_SE", new Vector3(4.85f, 0f, -4.85f), m, false);

            // weapon rack on the south wall (child of Wall_S so it hides when the wall opens)
            Transform south = root.transform.Find("Sides/Wall_S");
            if (south != null)
            {
                Transform rack = Group("WeaponRack", south, new Vector3(2.6f, 0f, 0f));
                Box("Post_L", rack, new Vector3(-0.6f, 1.05f, -0.31f), new Vector3(0.08f, 1.5f, 0.08f), m.beam);
                Box("Post_R", rack, new Vector3(0.6f, 1.05f, -0.31f), new Vector3(0.08f, 1.5f, 0.08f), m.beam);
                Box("Bar", rack, new Vector3(0f, 1.55f, -0.31f), new Vector3(1.32f, 0.09f, 0.09f), m.beam);
                Box("Blade_1", rack, new Vector3(-0.34f, 1.42f, -0.36f), new Vector3(0.06f, 1.1f, 0.03f), m.trim);
                Box("Blade_2", rack, new Vector3(0f, 1.42f, -0.36f), new Vector3(0.06f, 1.2f, 0.03f), m.iron);
                Box("Blade_3", rack, new Vector3(0.34f, 1.42f, -0.36f), new Vector3(0.06f, 1.1f, 0.03f), m.trim);
            }

            Chandelier(decor, "Chandelier", new Vector3(0f, 3.35f, 0f), m, 0.9f);
        }

        private static void BuildTreasure(GameObject root, Mats m)
        {
            Transform t = root.transform;
            Transform decor = Group("Decor", t);

            Disc("Rune_Circle", decor, new Vector3(0f, 0.008f, 0f), 4.0f, 0.016f, m.pillarDark);
            Disc("Rune_Circle_Inner", decor, new Vector3(0f, 0.02f, 0f), 2.9f, 0.016f, m.rune);

            // Pedestal + Chest keep their original names/positions/colliders
            Transform ped = Group("Pedestal", t, new Vector3(0f, 0.4f, 0f));
            Box("Base", ped, Vector3.zero, new Vector3(1.8f, 0.8f, 1.8f), m.trim, true);
            Box("Top", ped, new Vector3(0f, 0.37f, 0f), new Vector3(1.98f, 0.08f, 1.98f), m.gold);
            Box("Band_L", ped, new Vector3(-0.72f, 0.0f, 0f), new Vector3(0.08f, 0.7f, 1.84f), m.gold);
            Box("Band_R", ped, new Vector3(0.72f, 0.0f, 0f), new Vector3(0.08f, 0.7f, 1.84f), m.gold);

            Transform chest = Group("Chest", t, new Vector3(0f, 1.15f, 0f));
            Box("Body", chest, new Vector3(0f, -0.08f, 0f), new Vector3(1.0f, 0.5f, 0.9f), m.wood, true);
            Box("Lid", chest, new Vector3(0f, 0.25f, 0f), new Vector3(1.06f, 0.24f, 0.96f), m.gold);
            Box("Lock", chest, new Vector3(0f, 0.0f, -0.5f), new Vector3(0.16f, 0.2f, 0.08f), m.gold);
            Box("Strap_L", chest, new Vector3(-0.34f, 0.0f, 0f), new Vector3(0.08f, 0.62f, 0.94f), m.gold);
            Box("Strap_R", chest, new Vector3(0.34f, 0.0f, 0f), new Vector3(0.08f, 0.62f, 0.94f), m.gold);

            Pillar(t, "Pillar_NW", new Vector3(-4.5f, 2f, 4.5f), 0.8f, 4f, 0.8f, m);
            Pillar(t, "Pillar_NE", new Vector3(4.5f, 2f, 4.5f), 0.8f, 4f, 0.8f, m);
            Pillar(t, "Pillar_SW", new Vector3(-4.5f, 2f, -4.5f), 0.8f, 4f, 0.8f, m);
            Pillar(t, "Pillar_SE", new Vector3(4.5f, 2f, -4.5f), 0.8f, 4f, 0.8f, m);

            for (int i = 0; i < DungeonRules.RelicSpotCount; i++)
            {
                Vector3 spot = DungeonRules.RelicSpotLocal(i);
                RelicRune(decor, "RelicPlinth_" + i, new Vector3(spot.x, 0f, spot.z), m, true);
            }

            // coin piles + scattered gems (decor only)
            Vector3[] coins =
            {
                new Vector3(1.45f, 0.03f, 0.95f), new Vector3(1.62f, 0.035f, 0.62f), new Vector3(-1.4f, 0.03f, -0.95f),
                new Vector3(-1.66f, 0.03f, -0.6f), new Vector3(0.95f, 0.03f, -1.55f), new Vector3(-1.1f, 0.03f, 1.45f),
            };
            for (int i = 0; i < coins.Length; i++)
            {
                Box("Coin_" + i, decor, coins[i], new Vector3(0.24f, 0.06f, 0.24f), m.gold, false, new Vector3(0f, i * 23f, 0f));
            }

            Brazier(decor, "Brazier_L", new Vector3(-4.95f, 0f, 0f), m, true);
            Brazier(decor, "Brazier_R", new Vector3(4.95f, 0f, 0f), m, true);
            Box("Crystal_Shard_L", decor, new Vector3(-3.3f, 0.6f, 2.9f), new Vector3(0.26f, 1.2f, 0.26f), m.crystal, false, new Vector3(0f, 0f, 12f));
            Box("Crystal_Shard_R", decor, new Vector3(3.3f, 0.6f, 2.9f), new Vector3(0.26f, 1.2f, 0.26f), m.crystal, false, new Vector3(0f, 0f, -12f));
            Chandelier(decor, "Chandelier", new Vector3(0f, 3.4f, 0f), m, 1.0f);
        }

        private static void BuildStairs(GameObject root, Mats m)
        {
            Transform t = root.transform;
            Transform decor = Group("Decor", t);

            GameObject stairsDown = Station("StairsDown", t, DungeonRoomBuilder.StairsDownPadLocal, new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 1.6f));
            StairsPadVisual(stairsDown.transform, m, false);
            stairsDown.AddComponent<DungeonStairsView>().Configure(DungeonStairsDirection.Down);

            Pillar(t, "Pillar_W", new Vector3(-3.5f, 2f, 3f), 1f, 4f, 1f, m);
            Pillar(t, "Pillar_E", new Vector3(3.5f, 2f, 3f), 1f, 4f, 1f, m);

            // hanging chains near the stairwell
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0) ? -1.7f : 1.7f;
                float z = i < 2 ? 4.4f : 3.4f;
                float len = i < 2 ? 1.2f : 0.8f;
                Box("Chain_" + (i + 1), decor, new Vector3(x, CeilY - len * 0.5f, z), new Vector3(0.05f, len, 0.05f), m.iron);
                Box("ChainRing_" + (i + 1), decor, new Vector3(x, CeilY - len - 0.08f, z), new Vector3(0.16f, 0.16f, 0.05f), m.iron);
            }

            Brazier(decor, "Brazier_L", new Vector3(-4.7f, 0f, -0.4f), m, false);
            Brazier(decor, "Brazier_R", new Vector3(4.7f, 0f, -0.4f), m, false);
            Chandelier(decor, "Chandelier", new Vector3(0f, 3.3f, -0.6f), m, 0.85f);
        }

        private static void BuildFinale(GameObject root, Mats m)
        {
            Transform t = root.transform;
            Marker("SpawnPoint", t, DungeonRules.SpawnLocal);
            Transform decor = Group("Decor", t);

            // grand runner toward the altar
            Box("Carpet_Runner", decor, new Vector3(0f, 0.012f, -0.5f), new Vector3(2.6f, 0.024f, 7.6f), m.carpet);
            Box("Carpet_Border_L", decor, new Vector3(-1.24f, 0.014f, -0.5f), new Vector3(0.16f, 0.028f, 7.6f), m.carpetGold);
            Box("Carpet_Border_R", decor, new Vector3(1.24f, 0.014f, -0.5f), new Vector3(0.16f, 0.028f, 7.6f), m.carpetGold);

            // Altar (root BoxCollider + DungeonFinaleAltarView keep the contract)
            GameObject altar = Station("Altar", t, DungeonRoomBuilder.AltarLocal, new Vector3(0f, 0.8f, 0f), new Vector3(2.4f, 1.6f, 1.2f));
            Transform al = altar.transform;
            Box("Dais_Lower", al, new Vector3(0f, 0.07f, 0f), new Vector3(3.4f, 0.14f, 2.0f), m.pillarDark);
            Box("Dais_Upper", al, new Vector3(0f, 0.21f, 0f), new Vector3(2.8f, 0.14f, 1.5f), m.pillar);
            Box("Altar_Body", al, new Vector3(0f, 0.7f, 0f), new Vector3(2.0f, 0.85f, 0.9f), m.altarStone);
            Box("Altar_Top", al, new Vector3(0f, 1.175f, 0f), new Vector3(2.3f, 0.1f, 1.05f), m.gold);
            Box("Altar_Trim_L", al, new Vector3(-0.86f, 0.7f, 0f), new Vector3(0.1f, 0.72f, 0.96f), m.gold);
            Box("Altar_Trim_R", al, new Vector3(0.86f, 0.7f, 0f), new Vector3(0.1f, 0.72f, 0.96f), m.gold);
            Box("Altar_Core", al, new Vector3(0f, 1.53f, 0f), new Vector3(0.44f, 0.56f, 0.44f), m.altarCore, false, new Vector3(0f, 45f, 0f));
            Box("Candlestick_L", al, new Vector3(-0.72f, 1.3f, 0f), new Vector3(0.1f, 0.16f, 0.1f), m.gold);
            Box("Candlestick_R", al, new Vector3(0.72f, 1.3f, 0f), new Vector3(0.1f, 0.16f, 0.1f), m.gold);
            Box("Candle_L", al, new Vector3(-0.72f, 1.46f, 0f), new Vector3(0.07f, 0.2f, 0.07f), m.flame);
            Box("Candle_R", al, new Vector3(0.72f, 1.46f, 0f), new Vector3(0.07f, 0.2f, 0.07f), m.flame);
            Box("Altar_Step_Front", al, new Vector3(0f, 0.06f, -1.25f), new Vector3(1.8f, 0.12f, 0.6f), m.pillar);
            altar.AddComponent<DungeonFinaleAltarView>();

            GameObject stairsUp = Station("StairsUp", t, new Vector3(-3.8f, 0f, -3.8f), new Vector3(0f, 0.3f, 0f), new Vector3(1.6f, 0.6f, 1.6f));
            StairsPadVisual(stairsUp.transform, m, true);
            stairsUp.AddComponent<DungeonStairsView>().Configure(DungeonStairsDirection.Up);

            Pillar(t, "Pillar_W", new Vector3(-2.2f, 2f, 4.2f), 0.8f, 4f, 0.8f, m);
            Pillar(t, "Pillar_E", new Vector3(2.2f, 2f, 4.2f), 0.8f, 4f, 0.8f, m);
            Pillar(decor, "Column_L1", new Vector3(-3.6f, 2.1f, 0.6f), 0.9f, 4.2f, 0.9f, m);
            Pillar(decor, "Column_L2", new Vector3(-3.6f, 2.1f, 4.6f), 0.9f, 4.2f, 0.9f, m);
            Pillar(decor, "Column_R1", new Vector3(3.6f, 2.1f, 0.6f), 0.9f, 4.2f, 0.9f, m);
            Pillar(decor, "Column_R2", new Vector3(3.6f, 2.1f, 4.6f), 0.9f, 4.2f, 0.9f, m);

            // throne drape on the north wall (child of Wall_N so it hides if that side opens)
            Transform north = root.transform.Find("Sides/Wall_N");
            if (north != null)
            {
                Transform drape = Group("Altar_Drape", north);
                Box("Cloth", drape, new Vector3(0f, 2.6f, -0.29f), new Vector3(3.6f, 3.0f, 0.08f), m.carpet);
                Box("Gold_Top", drape, new Vector3(0f, 4.12f, -0.31f), new Vector3(3.9f, 0.14f, 0.1f), m.carpetGold);
                Box("Gold_Emblem", drape, new Vector3(0f, 3.15f, -0.35f), new Vector3(0.7f, 0.7f, 0.05f), m.carpetGold, false, new Vector3(0f, 0f, 45f));
                Box("Post_L", drape, new Vector3(-1.92f, 2.6f, -0.32f), new Vector3(0.14f, 3.1f, 0.14f), m.beam);
                Box("Post_R", drape, new Vector3(1.92f, 2.6f, -0.32f), new Vector3(0.14f, 3.1f, 0.14f), m.beam);
            }

            Brazier(decor, "Brazier_Altar_L", new Vector3(-2.2f, 0f, 5.15f), m, true);
            Brazier(decor, "Brazier_Altar_R", new Vector3(2.2f, 0f, 5.15f), m, true);
            Brazier(decor, "Brazier_Front_L", new Vector3(-2.6f, 0f, -4.6f), m, true);
            Brazier(decor, "Brazier_Front_R", new Vector3(2.6f, 0f, -4.6f), m, true);
            Chandelier(decor, "Chandelier", new Vector3(0f, 3.15f, 0.2f), m, 1.2f);
        }

        private static void SaveRelic(Mats m)
        {
            var root = new GameObject(DungeonRules.RelicPrefabName);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(0.5f, 0.55f, 0.5f);
            Box("Gem", root.transform, Vector3.zero, new Vector3(0.34f, 0.44f, 0.34f), m.gem, false, new Vector3(35f, 45f, 0f));
            Box("Halo", root.transform, new Vector3(0f, -0.2f, 0f), new Vector3(0.58f, 0.024f, 0.58f), m.rune);
            root.AddComponent<DungeonRelicView>();
            Save(RoomsDir + "/" + DungeonRules.RelicPrefabName + ".prefab", root);
        }
    }
}
