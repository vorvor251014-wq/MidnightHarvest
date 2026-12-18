using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

namespace ChromaDemo.EditorTools
{
    /// <summary>
    /// Builds the co-op test scene (Assets/Scenes/Coop_Test.unity): the same greybox room as
    /// Phase1_Test plus a NetworkManager configured for up to 4 players and the connection menu.
    /// Safe to run again.
    /// </summary>
    public static class CoopTestSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Coop_Test.unity";

        [MenuItem("ChromaDemo/Coop/Rebuild Coop_Test Scene")]
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkPlayerPrefabBuilder.PrefabPath);
            if (prefab == null)
            {
                prefab = NetworkPlayerPrefabBuilder.Build();
            }

            GameObject cyclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DayNightCyclePrefabBuilder.PrefabPath);
            if (cyclePrefab == null)
            {
                cyclePrefab = DayNightCyclePrefabBuilder.Build();
            }

            GameObject farmPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FarmManagerPrefabBuilder.PrefabPath);
            if (farmPrefab == null)
            {
                farmPrefab = FarmManagerPrefabBuilder.Build();
            }

            GameObject economyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EconomyManagerPrefabBuilder.PrefabPath);
            if (economyPrefab == null)
            {
                economyPrefab = EconomyManagerPrefabBuilder.Build();
            }

            GameObject audioNetPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioNetPrefabBuilder.PrefabPath);
            if (audioNetPrefab == null)
            {
                audioNetPrefab = AudioNetPrefabBuilder.Build();
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Phase1TestSceneBuilder.ConfigureLighting();
            var mats = Phase1TestSceneBuilder.CreateMaterials();
            Phase1TestSceneBuilder.BuildEnvironment(mats);
            Phase1TestSceneBuilder.BuildLights();

            // Owner decision: the home/farm zone is an OPEN-AIR area (no walls, no ceiling). Only the
            // dungeon rooms stay closed 12x12 rooms. Outdoor art prefabs (Dr.animal) + OutdoorSkyController
            // supply the grass ground, boundary, tree ring, sun/moon/stars and day/night skybox.

            var networkManagerGo = new GameObject("NetworkManager");
            NetworkManager networkManager = networkManagerGo.AddComponent<NetworkManager>();
            UnityTransport transport = networkManagerGo.AddComponent<UnityTransport>();
            NetworkSession session = networkManagerGo.AddComponent<NetworkSession>();

            if (networkManager.NetworkConfig == null)
            {
                networkManager.NetworkConfig = new NetworkConfig();
            }

            networkManager.NetworkConfig.NetworkTransport = transport;
            networkManager.NetworkConfig.PlayerPrefab = prefab;
            networkManager.NetworkConfig.ConnectionApproval = true;
            networkManager.AddNetworkPrefab(prefab);
            networkManager.AddNetworkPrefab(cyclePrefab);
            networkManager.AddNetworkPrefab(farmPrefab);
            networkManager.AddNetworkPrefab(economyPrefab);
            networkManager.AddNetworkPrefab(audioNetPrefab);

            var menuGo = new GameObject("ConnectionMenu");
            ConnectionMenu menu = menuGo.AddComponent<ConnectionMenu>();
            var menuSo = new SerializedObject(menu);
            menuSo.FindProperty("session").objectReferenceValue = session;
            menuSo.ApplyModifiedPropertiesWithoutUndo();

            var hudGo = new GameObject("DayNightHud");
            DayNightHud hud = hudGo.AddComponent<DayNightHud>();
            var bellGo = new GameObject("DayNightBell");
            DayNightBell bell = bellGo.AddComponent<DayNightBell>();
            var atmosphereGo = new GameObject("DayNightAtmosphere");
            DayNightAtmosphere atmosphere = atmosphereGo.AddComponent<DayNightAtmosphere>();

            Light ceiling = GameObject.Find("Lighting/Light_CeilingWarm")?.GetComponent<Light>();
            Light cyan = GameObject.Find("Lighting/Light_AccentCyan")?.GetComponent<Light>();
            Light ember = GameObject.Find("Lighting/Light_AccentEmber")?.GetComponent<Light>();
            if (ceiling == null || cyan == null || ember == null)
            {
                Debug.LogError("[CoopTestSceneBuilder] Missing room lights for DayNightAtmosphere.");
            }

            // Open-air lighting (sun / moon / stars / day-night skybox) lives in the Outdoor_Lighting
            // prefab (OutdoorSkyController, self-binds to DayNightCycle). DayNightAtmosphere keeps
            // driving the ambient/fog presets only, so its lights list stays empty in Coop_Test.
            var atmosphereSo = new SerializedObject(atmosphere);
            SerializedProperty lightsProp = atmosphereSo.FindProperty("lights");
            lightsProp.arraySize = 0;
            atmosphereSo.FindProperty("daySkybox").objectReferenceValue = null;
            atmosphereSo.FindProperty("nightSkybox").objectReferenceValue = null;
            atmosphereSo.ApplyModifiedPropertiesWithoutUndo();

            DayNightBootstrap bootstrap = networkManagerGo.AddComponent<DayNightBootstrap>();
            var bootstrapSo = new SerializedObject(bootstrap);
            bootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            bootstrapSo.FindProperty("cyclePrefab").objectReferenceValue = cyclePrefab;
            bootstrapSo.FindProperty("hud").objectReferenceValue = hud;
            bootstrapSo.FindProperty("bell").objectReferenceValue = bell;
            bootstrapSo.FindProperty("atmosphere").objectReferenceValue = atmosphere;
            bootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            FarmPlotView[] farmViews = FarmAreaBuilder.BuildPlots();
            // Art pass (Dr.animal v3, approved 11-field layout): Farm/Field_0..10/Plots/Plot_* with
            // checker soil, one-mesh wooden frame per cell and the lightweight moss/sign LockOverlay
            // on the 10 locked fields (Field_0 is free and has no lock art).
            FarmBoardArtBuilder.DisguiseFields();
            var farmHudGo = new GameObject("FarmHud");
            FarmHud farmHud = farmHudGo.AddComponent<FarmHud>();
            FarmBootstrap farmBootstrap = networkManagerGo.AddComponent<FarmBootstrap>();
            var farmBootstrapSo = new SerializedObject(farmBootstrap);
            farmBootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            farmBootstrapSo.FindProperty("farmPrefab").objectReferenceValue = farmPrefab;
            farmBootstrapSo.FindProperty("hud").objectReferenceValue = farmHud;
            SerializedProperty viewsProp = farmBootstrapSo.FindProperty("views");
            viewsProp.arraySize = farmViews.Length;
            for (int i = 0; i < farmViews.Length; i++)
            {
                viewsProp.GetArrayElementAtIndex(i).objectReferenceValue = farmViews[i];
            }

            farmBootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            var audioManagerGo = new GameObject("AudioManager");
            AudioManager audioManager = audioManagerGo.AddComponent<AudioManager>();
            AudioMixer audioMixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/Resources/Audio/AudioMixer.mixer");
            if (audioMixer != null)
            {
                var audioManagerSo = new SerializedObject(audioManager);
                audioManagerSo.FindProperty("mixer").objectReferenceValue = audioMixer;
                audioManagerSo.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                Debug.LogWarning("[CoopTestSceneBuilder] AudioMixer.mixer missing; AudioManager falls back to code volumes.");
            }

            var audioDirectorGo = new GameObject("AudioDirector");
            AudioDirector audioDirector = audioDirectorGo.AddComponent<AudioDirector>();
            AudioBootstrap audioBootstrap = networkManagerGo.AddComponent<AudioBootstrap>();
            var audioBootstrapSo = new SerializedObject(audioBootstrap);
            audioBootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            audioBootstrapSo.FindProperty("audioManager").objectReferenceValue = audioManager;
            audioBootstrapSo.FindProperty("director").objectReferenceValue = audioDirector;
            audioBootstrapSo.FindProperty("audioNetPrefab").objectReferenceValue = audioNetPrefab;
            audioBootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            EconomyAreaBuilder.BuildStations();
            var economyHudGo = new GameObject("EconomyHud");
            EconomyHud economyHud = economyHudGo.AddComponent<EconomyHud>();
            EconomyBootstrap economyBootstrap = networkManagerGo.AddComponent<EconomyBootstrap>();
            var economyBootstrapSo = new SerializedObject(economyBootstrap);
            economyBootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            economyBootstrapSo.FindProperty("economyPrefab").objectReferenceValue = economyPrefab;
            economyBootstrapSo.FindProperty("hud").objectReferenceValue = economyHud;
            economyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            ItemCatalogBuilder.Build();
            ItemAreaBuilder.BuildStations();
            var playerHudGo = new GameObject("PlayerHud");
            playerHudGo.AddComponent<PlayerHud>();

            GameObject dungeonPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DungeonManagerPrefabBuilder.PrefabPath);
            if (dungeonPrefab == null)
            {
                dungeonPrefab = DungeonManagerPrefabBuilder.Build();
            }

            networkManager.AddNetworkPrefab(dungeonPrefab);
            // Dungeon rooms are user-owned assets. Never regenerate them as a side effect of a
            // scene rebuild: the greybox builder overwrites the finished art and NPCs.
            var dungeonHudGo = new GameObject("DungeonHud");
            DungeonHud dungeonHud = dungeonHudGo.AddComponent<DungeonHud>();
            var dungeonRunViewGo = new GameObject("DungeonRunView");
            DungeonRunView dungeonRunView = dungeonRunViewGo.AddComponent<DungeonRunView>();
            DungeonBootstrap dungeonBootstrap = networkManagerGo.AddComponent<DungeonBootstrap>();
            var dungeonBootstrapSo = new SerializedObject(dungeonBootstrap);
            dungeonBootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            dungeonBootstrapSo.FindProperty("dungeonPrefab").objectReferenceValue = dungeonPrefab;
            dungeonBootstrapSo.FindProperty("hud").objectReferenceValue = dungeonHud;
            dungeonBootstrapSo.FindProperty("runView").objectReferenceValue = dungeonRunView;
            dungeonBootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- Plan 6.5: Lobby & Round Reset ----
            GameObject lobbyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LobbyManagerPrefabBuilder.PrefabPath);
            if (lobbyPrefab == null)
            {
                lobbyPrefab = LobbyManagerPrefabBuilder.Build();
            }

            networkManager.AddNetworkPrefab(lobbyPrefab);
            var lobbyHudGo = new GameObject("LobbyHud");
            LobbyHud lobbyHud = lobbyHudGo.AddComponent<LobbyHud>();
            var lobbyHudSo = new SerializedObject(lobbyHud);
            lobbyHudSo.FindProperty("session").objectReferenceValue = session;
            lobbyHudSo.ApplyModifiedPropertiesWithoutUndo();
            var lobbyBootstrap = networkManagerGo.AddComponent<LobbyBootstrap>();
            var lobbyBootstrapSo = new SerializedObject(lobbyBootstrap);
            lobbyBootstrapSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            lobbyBootstrapSo.FindProperty("lobbyPrefab").objectReferenceValue = lobbyPrefab;
            lobbyBootstrapSo.FindProperty("economyHud").objectReferenceValue = economyHud;
            lobbyBootstrapSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- Plan 7: Monsters, Combat, Downed & Revive ----
            MonsterCatalogBuilder.Build();
            MonsterPrefabBuilder.BuildAll();
            foreach (MonsterKind monsterKind in new[] { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden })
            {
                GameObject monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.PrefabPathFor(monsterKind));
                if (monsterPrefab != null)
                {
                    networkManager.AddNetworkPrefab(monsterPrefab);
                }
                else
                {
                    Debug.LogError("[CoopTestSceneBuilder] Missing monster prefab for " + monsterKind);
                }
            }

            var combatHudGo = new GameObject("CombatHud");
            combatHudGo.AddComponent<CombatHud>();
            // Keep the shared default prefab list linked on NetworkConfig (AddNetworkPrefab persists
            // registrations into Assets/DefaultNetworkPrefabs.asset; the scene must reference it).
            NetworkPrefabsList defaultPrefabs = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>("Assets/DefaultNetworkPrefabs.asset");
            if (defaultPrefabs != null)
            {
                if (networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists == null)
                {
                    networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists = new List<NetworkPrefabsList>();
                }

                if (!networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Contains(defaultPrefabs))
                {
                    networkManager.NetworkConfig.Prefabs.NetworkPrefabsLists.Add(defaultPrefabs);
                }
            }
            else
            {
                Debug.LogError("[CoopTestSceneBuilder] Missing Assets/DefaultNetworkPrefabs.asset");
            }

            // ---- Plan 8: CraftingTable (home workbench) ----
            // Standalone prefab instance (not parented under NetworkManager). Needs
            // CraftingTableView + CraftingStationController + BoxCollider on the root to work.
            GameObject craftingTablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(Plan8PrefabBuilder.CraftingTablePrefabPath);
            if (craftingTablePrefab == null)
            {
                Debug.LogError("[CoopTestSceneBuilder] Missing " + Plan8PrefabBuilder.CraftingTablePrefabPath + " (run ChromaDemo/Plan8/Rebuild Plan 8 Prefabs).");
            }
            else
            {
                GameObject craftingTable = (GameObject)PrefabUtility.InstantiatePrefab(craftingTablePrefab, scene);
                craftingTable.name = Plan8PrefabBuilder.CraftingTableRootName;
                craftingTable.transform.position = CraftingTablePosition;
                craftingTable.transform.rotation = Quaternion.Euler(0f, CraftingTableYaw, 0f);
                if (craftingTable.GetComponent<CraftingTableView>() == null
                    || craftingTable.GetComponent<CraftingStationController>() == null
                    || craftingTable.GetComponent<BoxCollider>() == null)
                {
                    Debug.LogError("[CoopTestSceneBuilder] CraftingTable prefab is missing CraftingTableView/CraftingStationController/BoxCollider.");
                }
            }

            // ---- Plan 9: SaveManager ("Save Manager") on the NetworkManager object ----
            SaveManager saveManager = networkManagerGo.AddComponent<SaveManager>();
            var saveManagerSo = new SerializedObject(saveManager);
            saveManagerSo.FindProperty("networkManager").objectReferenceValue = networkManager;
            saveManagerSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- Art pass (Dr.animal): fence enclosure around the farm plots + Barn_01 home zone ----
            BuildArtEnvironment(scene);
            ApplyOpenAirHomeZone();
            BuildOutdoor(scene);
            if (!VillageSceneInstaller.Install(scene, true))
            {
                Debug.LogError("[CoopTestSceneBuilder] Village installation failed.");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[CoopTestSceneBuilder] Built " + ScenePath);
        }

        // ---- Plan 8 / Plan 9 / Art pass layout constants (docs/SceneEditingGuide.md) ----
        public static readonly Vector3 CraftingTablePosition = new Vector3(8.0f, 0f, 3.0f);
        public const float CraftingTableYaw = 90f;

        // Barn_01 home zone (Dr.animal layout, nudged 0.2 m north): footprint x -9.2..-1.2,
        // z 0.6..6.8; front door (-Z) opens toward the south wall, 0.8 m clear of the west wall,
        // 1.45 m walkway to the item shop. The +0.2 m keeps the front-window sill/frame (which
        // protrude ~0.18 m from the front wall) clear of the PlayerSlots slot-0 spawn capsule.
        // z-fight guard: Barn_01.prefab (rebuilt 20:24:44) already lifts its six top-level groups
        // (Structure, Trim, Roof, Door, Windows, Details) by 2 mm, so the Foundation_Slab top sits
        // at y = 0.002 above the room floor (y = 0) with the barn placed at y = 0. Do NOT add an
        // extra y offset here unless the prefab's built-in lift is removed.
        public static readonly Vector3 BarnPosition = new Vector3(-5.2f, 0f, 3.6f);
        public const float BarnYaw = 0f;
        public const string BarnPrefabPath = "Assets/Art/Environment/Barn_01.prefab";

        // Fence_FarmEnclosure is authored for the current FarmAreaBuilder plots:
        // X -0.5..8.5, Z -9.8..-5.8, north gate opening X 1.5..3.5.
        // Fence_Field0Enclosure (Dr.animal, FieldEnclosureBuilder) encloses the free 4x6 Field_0
        // at its centre (-14, 0, -36): 13x10 m, gate on the EAST side facing the village road.
        public const string FenceEnclosurePrefabPath = "Assets/Art/Environment/Fence_Field0Enclosure.prefab";
        public static readonly Vector3 FenceEnclosurePosition = new Vector3(-14f, 0f, -36f);
        public const float FenceEnclosureYaw = 0f;

        // King's castle (Castle_Front, Dr.animal): 27.4 m wide x 6.9 m tall facade with an open 2.8 m
        // gate passage, front = +Z. Placed on the far side of the home meadow facing the yard
        // (yaw 180 so the gate faces -Z / the homestead); gate axis is x = 0, front face at z = 43.5.
        public const string CastlePrefabPath = "Assets/Art/Environment/Castle/Castle_Front.prefab";
        public const string CastleRootName = "Castle_Front";
        public static readonly Vector3 CastlePosition = new Vector3(0f, 0f, 45f);
        public const float CastleYaw = 180f;

        // Castle guard NPC (NPC_CastleGuard, Dr.animal): stands just in front of the right gate pier,
        // facing the yard. Tax payment moved here from the old Station_TaxCollector: a child
        // "TaxStation" (BoxCollider + EconomyStationView Kind=TaxCollector) lets E on the guard open
        // the tax ShopWindow. The guard root itself stays collider-free/script-free like the merchants.
        public const string CastleGuardPrefabPath = "Assets/Art/Characters/NPC_CastleGuard.prefab";
        public const string CastleGuardName = "Villager_CastleGuard";
        public const string TaxStationChildName = "TaxStation";
        public static readonly Vector3 CastleGuardPosition = new Vector3(2.2f, 0f, 43.2f);
        public const float CastleGuardYaw = 180f;

        // Greybox decor that would sit inside the Barn_01 volume. SceneEditingGuide 1.2 allows
        // moving/hiding Environment/Pillars and Environment/Props; the objects stay in the
        // hierarchy, only deactivated. Nothing here is a system/HUD/station/plot object.
        private static readonly string[] GreyboxPropsUnderBarn =
        {
            "Environment/Pillars/Pillar_NW",
            "Environment/Props/Crate_Big",
            "Environment/Props/Crate_Small_OnTop",
            "Environment/Props/Step_Low_1",
        };

        public const string PropsDir = "Assets/Art/Environment/Props";
        public const string HomesteadPropsRootName = "HomesteadProps";

        // Homestead dressing placement spec from Dr.animal (rounds 1+2, approved by Belon):
        // world position + yaw; every prefab root sits at floor level (y = 0) except stacked props.
        private struct ArtPropPlacement
        {
            public readonly string Prefab;
            public readonly float X, Y, Z, Yaw;

            public ArtPropPlacement(string prefab, float x, float y, float z, float yaw)
            {
                Prefab = prefab;
                X = x;
                Y = y;
                Z = z;
                Yaw = yaw;
            }
        }

        private static readonly ArtPropPlacement[] HomesteadProps =
        {
            // Round 1: yard, barn front and path to the farm gate
            new ArtPropPlacement("Prop_FarmDirtPatch", 4.000f, 0.004f, -7.550f, 0f),
            new ArtPropPlacement("Prop_PathStone_A", -5.15f, 0f, 0.02f, 10f),
            new ArtPropPlacement("Prop_PathStone_B", -4.95f, 0f, -0.85f, 15f),
            new ArtPropPlacement("Prop_PathStone_A", -4.45f, 0f, -1.65f, 40f),
            new ArtPropPlacement("Prop_PathStone_C", -3.65f, 0f, -2.25f, 0f),
            new ArtPropPlacement("Prop_PathStone_B", -2.70f, 0f, -2.80f, -20f),
            new ArtPropPlacement("Prop_PathStone_A", -1.70f, 0f, -3.25f, 15f),
            new ArtPropPlacement("Prop_PathStone_C", -0.65f, 0f, -3.65f, 0f),
            new ArtPropPlacement("Prop_PathStone_B", 0.40f, 0f, -4.05f, 25f),
            new ArtPropPlacement("Prop_PathStone_A", 1.35f, 0f, -4.55f, 0f),
            // Aligned with the rebuilt north gate (GateX = 1.5).
            new ArtPropPlacement("Prop_PathStone_C", 1.40f, 0f, -5.15f, 0f),
            new ArtPropPlacement("Prop_PathStone_B", 1.50f, 0f, -5.85f, 0f),
            // (Dr.animal revision 3: off the slot-0 spawn capsule at (-8.2, 0); z = 6.90 so the
            // bale sits on the back foundation ledge, outside the back wall z 6.35..6.60)
            new ArtPropPlacement("Prop_HayBale", -8.30f, 0f, 6.90f, 0f),
            new ArtPropPlacement("Prop_Crate", -2.95f, 0f, 0.02f, 8f),
            new ArtPropPlacement("Prop_Crate", -2.95f, 0.75f, 0.02f, -11f),
            new ArtPropPlacement("Prop_Barrel", -1.95f, 0f, 0.07f, 0f),
            new ArtPropPlacement("Prop_Barrel", -0.80f, 0f, 0.06f, 20f),
            // Moved from (-6.62, 0, 0.17): the pot blocked the slot-0 (+X) walk lane z -0.35..0.35.
            new ArtPropPlacement("Prop_FlowerPot", -6.62f, 0f, -0.68f, 0f),
            new ArtPropPlacement("Prop_FlowerPot", -3.80f, 0f, 0.17f, 0f),
            new ArtPropPlacement("Prop_HayBale", -0.70f, 0f, 1.05f, 90f),
            new ArtPropPlacement("Prop_HayBale", -0.70f, 0f, 2.00f, 90f),
            new ArtPropPlacement("Prop_HayBale", -0.70f, 0.50f, 1.52f, 90f),
            new ArtPropPlacement("Prop_WaterTrough", -0.72f, 0f, 3.30f, 90f),
            new ArtPropPlacement("Prop_LanternPost", -4.35f, 0f, -2.95f, 0f),
            // Moved from (0.75, 0, -5.25) so it no longer overlaps the sign post.
            new ArtPropPlacement("Prop_LanternPost", 0.45f, 0f, -5.25f, 0f),
            // Moved off the FarmSceneTests raycast spot (player capsule at (1.4, 0.03, -5.4), r 0.35)
            // and out of the north gate approach corridor.
            new ArtPropPlacement("Prop_SignPost", 3.72f, 0f, -5.05f, 90f),
            new ArtPropPlacement("Prop_Scarecrow", -1.35f, 0f, -7.00f, 90f),

            // Round 2: porch, lane, wainscot and extra yard dressing
            new ArtPropPlacement("Prop_BarnPorch", -5.20f, 0.001f, -0.30f, 0f),
            new ArtPropPlacement("Prop_YardLane", 0f, 0f, 0f, 0f),
            new ArtPropPlacement("Prop_Bench", 6.40f, 0f, -5.40f, 180f),
            new ArtPropPlacement("Prop_HandCart", 1.05f, 0f, 5.00f, 8f),
            new ArtPropPlacement("Prop_PottedTree", -0.15f, 0f, -5.15f, 0f),
            new ArtPropPlacement("Prop_PottedTree", 4.15f, 0f, -5.15f, 45f),
            new ArtPropPlacement("Prop_PottedTree", 9.20f, 0f, 1.90f, 0f),
            // Moved from (-8.75, 0, 0.03) so it no longer overlaps the slot-0 spawn capsule.
            new ArtPropPlacement("Prop_WoodStack", -8.90f, 0f, -2.60f, 0f),
            // (Open-air home zone: the three Prop_WallWainscot_4m wall trims were removed with the walls.)
            // Wayfinding arrow signs pointing to the real farm entrance (west opening), synced from
            // Dr.animal's HomesteadEnvironmentBuilder (added after the 38-point spec).
            new ArtPropPlacement("Prop_FarmSignArrow", 3.05f, 0f, -5.35f, 0f),
            new ArtPropPlacement("Prop_FarmSignArrow", -1.45f, 0f, -6.20f, 0f),
        };

        public const string ForestPropsDir = "Assets/Art/Environment/Forest/Prefabs";
        public const string ForestPropsRootName = "ForestProps";

        // Supercyan Free Forest Sample integration (Dr.animal / HomesteadEnvironmentBuilder
        // ForestPlacings): 28 placements, prefab roots sit at floor level (y = 0).
        private static readonly ArtPropPlacement[] ForestPlacements =
        {
            // trees (wall corners, canopies kept clear of walls/ceiling)
            new ArtPropPlacement("Forest_Tree_FirTall", -8.70f, 0f, 8.65f, 20f),
            new ArtPropPlacement("Forest_Tree_Leaf", 8.85f, 0f, 8.45f, 0f),
            new ArtPropPlacement("Forest_Tree_FirTall", -8.85f, 0f, -8.60f, 70f),
            new ArtPropPlacement("Forest_Tree_Leaf", 5.80f, 0f, 8.55f, 250f),
            // stumps
            new ArtPropPlacement("Forest_TreeStump", 9.25f, 0f, -8.85f, 0f),
            new ArtPropPlacement("Forest_TreeStump", 7.05f, 0f, 0.95f, 35f),
            // stones
            new ArtPropPlacement("Forest_Stone_Large", 8.95f, 0f, 6.55f, 15f),
            new ArtPropPlacement("Forest_Stone_Medium", -9.50f, 0f, -1.15f, 0f),
            new ArtPropPlacement("Forest_Stone_Medium", 2.35f, 0f, 9.45f, 60f),
            new ArtPropPlacement("Forest_Stone_Medium", 9.35f, 0f, -4.60f, 130f),
            // road sign
            new ArtPropPlacement("Forest_RoadSign", 8.85f, 0f, 4.75f, 200f),
            // grass patches (no collider)
            new ArtPropPlacement("Forest_GrassPatch_A", -9.55f, 0f, 8.20f, 0f),
            new ArtPropPlacement("Forest_GrassPatch_B", -7.90f, 0f, 9.40f, 40f),
            new ArtPropPlacement("Forest_GrassPatch_A", 9.55f, 0f, 7.60f, 15f),
            new ArtPropPlacement("Forest_GrassPatch_B", 0.90f, 0f, 9.50f, 80f),
            new ArtPropPlacement("Forest_GrassPatch_A", 4.20f, 0f, 9.45f, 20f),
            new ArtPropPlacement("Forest_GrassPatch_B", 6.60f, 0f, 9.30f, 130f),
            new ArtPropPlacement("Forest_GrassPatch_A", 9.50f, 0f, -7.60f, 60f),
            new ArtPropPlacement("Forest_GrassPatch_B", 9.30f, 0f, -6.20f, 0f),
            new ArtPropPlacement("Forest_GrassPatch_A", 8.95f, 0f, -9.55f, 30f),
            new ArtPropPlacement("Forest_GrassPatch_B", -9.50f, 0f, -7.30f, 110f),
            new ArtPropPlacement("Forest_GrassPatch_A", -9.35f, 0f, -5.60f, 45f),
            // mushrooms (no collider)
            new ArtPropPlacement("Forest_Mushroom_RedSmall", 9.50f, 0f, -7.90f, 0f),
            new ArtPropPlacement("Forest_Mushroom_BlueBig", 8.78f, 0f, -9.45f, 0f),
            new ArtPropPlacement("Forest_Mushroom_RedSmall", -9.55f, 0f, -3.90f, 0f),
            new ArtPropPlacement("Forest_Mushroom_RedSmall", -9.40f, 0f, 7.75f, 0f),
            new ArtPropPlacement("Forest_Mushroom_BlueBig", 8.70f, 0f, 9.50f, 0f),
            new ArtPropPlacement("Forest_Mushroom_RedSmall", 3.40f, 0f, 9.60f, 0f),
        };

        private static void BuildArtEnvironment(Scene scene)
        {
            // Home palette (Dr.animal): swap sharedMaterial on the existing Environment objects
            // (floor/ceiling/walls/pillars + greybox props) — names, transforms and colliders stay.
            ApplyHomePalette();

            // Art pass (Dr.animal): disguise the greybox crates in Environment/Props (adds visible-only
            // CrateArt children; names, transforms and BoxColliders stay identical). Must run AFTER the
            // home palette because that pass overwrites the crate materials with M_HomeCrate*.
            CrateArtBuilder.DisguiseProps();

            // Art pass (Dr.animal): disguise the 8 greybox shop stations (+ workbench) while keeping
            // their names, transforms and BoxColliders intact.
            StationArtBuilder.DisguiseStations();

            InstantiateArtPrefab(scene, FenceEnclosurePrefabPath, "Fence_Field0Enclosure", FenceEnclosurePosition, FenceEnclosureYaw);

            GameObject barn = InstantiateArtPrefab(scene, BarnPrefabPath, "Barn_01", BarnPosition, BarnYaw);
            InstantiateArtPrefab(scene, CastlePrefabPath, CastleRootName, CastlePosition, CastleYaw);
            if (barn != null)
            {
                foreach (string path in GreyboxPropsUnderBarn)
                {
                    GameObject prop = GameObject.Find(path);
                    if (prop != null)
                    {
                        prop.SetActive(false);
                    }
                    else
                    {
                        Debug.LogWarning("[CoopTestSceneBuilder] Greybox object under the barn not found: " + path);
                    }
                }
            }

            BuildHomesteadProps(scene);
            BuildForestProps(scene);
            BuildVillagers(scene);
        }

        public const string VillagerPrefabPath = "Assets/Art/Characters/Character_Villager_Baked.prefab";
        // Owner decision: station shopkeepers use the warm-palette merchant model (hat, moustache,
        // overalls, gloves) so they read as merchants and differ from the player (OriginalColors).
        public const string MerchantPrefabPath = "Assets/Art/Characters/Character_PlayerModel.prefab";
        public const string VillagersRootName = "Villagers";

        // NPCs (static, decorative) behind the stations stand as shopkeepers, facing the customer
        // side: south-wall stations face +Z (yaw 0), north-wall stations face -Z (yaw 180).
        // Station centres sit at |z| = 8.9 and the wall inner face is at |z| = 10.05, so the
        // back offset per prefab is (10.05 - 8.9 - margin) - prefabHalfDepth, which keeps the
        // back of every NPC just clear of the wall; the stall body hides the small overlap at the
        // front (all NPC prefabs have no colliders, so movement and E-raycasts are unchanged).
        public const float VillagerWallInnerZ = 10.05f;
        public const float StationRowAbsZ = 8.9f;
        public const float VillagerWallMargin = 0.02f;
        public const float VillagerBackOffset = 0.62f; // legacy villager prefab (half-depth 0.505) reference value

        private struct VillagerPlacement
        {
            public readonly string Name;
            public readonly string[] StationPaths;
            public readonly string PrefabPath;
            public readonly float Yaw;
            public readonly float X;
            public readonly float Z;
            public readonly bool ExplicitPosition;

            // One merchant serving one or more stations: placed behind the centroid of those stations.
            // (stationPaths are hierarchy paths such as "Economy/Stations/Station_SeedShop".)
            public VillagerPlacement(string name, string prefabPath, float yaw, params string[] stationPaths)
            {
                Name = name;
                StationPaths = stationPaths;
                PrefabPath = prefabPath;
                Yaw = yaw;
                X = 0f;
                Z = 0f;
                ExplicitPosition = false;
            }

            public VillagerPlacement(string name, string prefabPath, float x, float z, float yaw)
            {
                Name = name;
                StationPaths = new string[0];
                PrefabPath = prefabPath;
                Yaw = yaw;
                X = x;
                Z = z;
                ExplicitPosition = true;
            }
        }

        private static readonly VillagerPlacement[] Villagers =
        {
            // Economy stalls along the south wall (Station_* at z = -8.9, customers stand north of them).
            // Seed seller remains at the home stall; the rice buyer moves to the village.
            new VillagerPlacement("Villager_SeedAndRiceMerchant", MerchantPrefabPath, 0f,
                "Economy/Stations/Station_SeedShop"),
            // Owner decision: tax payment moved from the old Station_TaxCollector stall to the
            // castle guard NPC at the King's castle gate (explicit position in front of the right pier).
            new VillagerPlacement(CastleGuardName, CastleGuardPrefabPath, CastleGuardPosition.x, CastleGuardPosition.z, CastleGuardYaw),
            // Item shop stalls along the north wall (Station_* at z = 8.9, customers stand south of them).
            // Owner decision: all five item stalls share ONE merchant standing at the row centre
            // (x = -4.0, behind the middle StormStaff stall) serving all five counters.
            new VillagerPlacement("Villager_ItemMerchant", MerchantPrefabPath, 180f,
                "ItemShop/Stations/Station_ManaPotion", "ItemShop/Stations/Station_WaterSprayer",
                "ItemShop/Stations/Station_StormStaff", "ItemShop/Stations/Station_ManaRootRing",
                "ItemShop/Stations/Station_BagUpgrade"),
            // Owner decision: the villager model is the PLAYER character, so the freestanding
            // villager (NPC_Villager_Station) was removed from the home zone; the old tax collector
            // merchant is replaced by the castle guard above.
        };

        public static int VillagerCount => Villagers.Length;

        private static float MeasureHalfDepth(GameObject instance)
        {
            instance.transform.position = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            Physics.SyncTransforms();
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return 0f;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return Mathf.Max(Mathf.Abs(bounds.min.z), Mathf.Abs(bounds.max.z));
        }

        private static void BuildVillagers(Scene scene)
        {
            GameObject existing = GameObject.Find(VillagersRootName);
            if (existing != null)
            {
                Object.DestroyImmediate(existing);
            }

            var rootGo = new GameObject(VillagersRootName);
            Transform root = rootGo.transform;
            foreach (VillagerPlacement placement in Villagers)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(placement.PrefabPath);
                if (prefab == null)
                {
                    Debug.LogError("[CoopTestSceneBuilder] Missing villager prefab " + placement.PrefabPath);
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Vector3 position;
                if (placement.ExplicitPosition)
                {
                    position = new Vector3(placement.X, 0f, placement.Z);
                }
                else
                {
                    Vector3 anchor = Vector3.zero;
                    int found = 0;
                    bool missing = false;
                    for (int i = 0; i < placement.StationPaths.Length; i++)
                    {
                        string stationPath = placement.StationPaths[i];
                        GameObject station = GameObject.Find(stationPath);
                        if (station == null)
                        {
                            Debug.LogError("[CoopTestSceneBuilder] Station not found for villager " + placement.Name + ": " + stationPath);
                            missing = true;
                            break;
                        }

                        anchor += station.transform.position;
                        found++;
                    }

                    if (missing || found == 0)
                    {
                        if (found == 0 && !missing)
                        {
                            Debug.LogError("[CoopTestSceneBuilder] No station paths for villager " + placement.Name);
                        }

                        Object.DestroyImmediate(instance);
                        continue;
                    }

                    anchor /= found;
                    float halfDepth = MeasureHalfDepth(instance);
                    float backOffset = (VillagerWallInnerZ - StationRowAbsZ - VillagerWallMargin) - halfDepth;
                    Vector3 forward = Quaternion.Euler(0f, placement.Yaw, 0f) * Vector3.forward;
                    position = anchor - forward * backOffset;
                    position.y = 0f;
                }

                instance.name = placement.Name;
                instance.transform.SetParent(root, true);
                instance.transform.position = position;
                instance.transform.rotation = Quaternion.Euler(0f, placement.Yaw, 0f);
                foreach (Collider collider in instance.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(collider);
                }

                if (placement.Name == CastleGuardName)
                {
                    AttachTaxStation(instance);
                }
            }
        }

        /// <summary>
        /// Adds the "TaxStation" interact box to the castle guard: a BoxCollider + EconomyStationView
        /// (Kind = TaxCollector) so EconomyInteractor's E-raycast hits the guard and opens the tax
        /// ShopWindow (same server-authoritative ServerPayTax flow as the old stall). This child
        /// carries the only collider/script; the guard root stays decoration like the merchants.
        /// </summary>
        private static void AttachTaxStation(GameObject guard)
        {
            var stationGo = new GameObject(TaxStationChildName);
            stationGo.transform.SetParent(guard.transform, false);
            stationGo.transform.localPosition = new Vector3(0f, 1.0f, 0f);
            BoxCollider box = stationGo.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = new Vector3(0.9f, 2.0f, 0.7f);
            EconomyStationView view = stationGo.AddComponent<EconomyStationView>();
            var viewSo = new SerializedObject(view);
            viewSo.FindProperty("kind").enumValueIndex = (int)EconomyStationKind.TaxCollector;
            viewSo.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// Editor helper: adds the villager NPCs to the existing Coop_Test scene without rebuilding
        /// the whole scene (replaces an existing "Villagers" root). The same block runs at the end
        /// of Build(), so a full rebuild produces the identical result.
        /// </summary>
        [MenuItem("ChromaDemo/Art/Place Villagers In Coop_Test")]
        public static void PlaceVillagersInExistingScene()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BuildVillagers(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[CoopTestSceneBuilder] Placed " + Villagers.Length + " villagers into " + ScenePath);
        }

        public const string EnvironmentMaterialsDir = "Assets/Materials/Environment";
        public const string SkyDayMaterialPath = EnvironmentMaterialsDir + "/Sky_Day.mat";
        public const string SkyNightMaterialPath = EnvironmentMaterialsDir + "/Sky_Night.mat";
        public const string GroundMaterialPath = EnvironmentMaterialsDir + "/M_GroundGrass.mat";
        public const float OpenAirGroundSize = 160f;
        public static readonly Vector3 SunEuler = new Vector3(48f, -35f, 0f);

        /// <summary>
        /// Open-air home zone: procedural day/night skybox materials, a directional sun light and
        /// a large grass ground material. The skybox switches with the day/night phase via
        /// DayNightAtmosphere (daySkybox/nightSkybox fields).
        /// </summary>
        private static Light BuildOpenAirLightingAndSky()
        {
            Directory.CreateDirectory(EnvironmentMaterialsDir);
            AssetDatabase.Refresh();

            GameObject lightingRoot = GameObject.Find("Lighting");
            var sunGo = new GameObject("Light_Sun");
            if (lightingRoot != null)
            {
                sunGo.transform.SetParent(lightingRoot.transform, false);
            }

            sunGo.transform.rotation = Quaternion.Euler(SunEuler);
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.86f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;

            Material skyDay = CreateOrUpdateEnvironmentMaterial(SkyDayMaterialPath, "Skybox/Procedural", mat =>
            {
                mat.SetFloat("_SunSize", 0.04f);
                mat.SetFloat("_AtmosphereThickness", 1.1f);
                mat.SetColor("_SkyTint", new Color(0.45f, 0.6f, 0.9f));
                mat.SetColor("_GroundColor", new Color(0.42f, 0.4f, 0.32f));
                mat.SetFloat("_Exposure", 1.15f);
            });
            CreateOrUpdateEnvironmentMaterial(SkyNightMaterialPath, "Skybox/Procedural", mat =>
            {
                mat.SetFloat("_SunSize", 0.02f);
                mat.SetFloat("_AtmosphereThickness", 0.55f);
                mat.SetColor("_SkyTint", new Color(0.08f, 0.1f, 0.24f));
                mat.SetColor("_GroundColor", new Color(0.04f, 0.045f, 0.07f));
                mat.SetFloat("_Exposure", 0.35f);
            });
            CreateOrUpdateEnvironmentMaterial(GroundMaterialPath, "Universal Render Pipeline/Lit", mat =>
            {
                mat.SetColor("_BaseColor", new Color(0.24f, 0.36f, 0.17f, 1f));
                mat.SetFloat("_Smoothness", 0.05f);
                mat.SetFloat("_Metallic", 0f);
            });
            RenderSettings.skybox = skyDay; // day preset baseline; DayNightAtmosphere swaps to night when night falls
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            return sun;
        }

        private static Material CreateOrUpdateEnvironmentMaterial(string path, string shaderName, System.Action<Material> configure)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogError("[CoopTestSceneBuilder] Shader not found: " + shaderName);
                shader = Shader.Find("Standard");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }

            configure(mat);
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        /// <summary>
        /// Converts the greybox room into an open-air home zone: removes the ceiling and the four
        /// walls of Environment/Structure, enlarges the Floor into a big ground plane (same top
        /// surface y = 0, so every gameplay transform stays identical) and paints it grass-green.
        /// The dungeon rooms are separate prefabs and stay closed 12x12 rooms.
        /// </summary>
        private static void ApplyOpenAirHomeZone()
        {
            GameObject structure = GameObject.Find("Environment/Structure");
            if (structure == null)
            {
                Debug.LogWarning("[CoopTestSceneBuilder] Environment/Structure not found; open-air conversion skipped.");
                return;
            }

            foreach (string shellName in new[] { "Ceiling", "Wall_North", "Wall_South", "Wall_East", "Wall_West" })
            {
                Transform shell = structure.transform.Find(shellName);
                if (shell != null)
                {
                    Object.DestroyImmediate(shell.gameObject);
                }
            }

            Transform floor = structure.transform.Find("Floor");
            if (floor != null)
            {
                // Keep the top surface at y = 0 (position.y = -0.25, height 0.5): only widen the ground.
                floor.localScale = new Vector3(OpenAirGroundSize, 0.5f, OpenAirGroundSize);
                Renderer floorRenderer = floor.GetComponent<Renderer>();
                Material grass = AssetDatabase.LoadAssetAtPath<Material>(GroundMaterialPath);
                if (floorRenderer != null && grass != null)
                {
                    floorRenderer.sharedMaterial = grass;
                }
            }
        }

        /// <summary>
        /// Editor helper: converts the already-built Coop_Test scene to open air without a full
        /// rebuild (removes ceiling/walls, widens the floor and adds sky/sun if missing). The same
        /// steps run inside Build(), so a full rebuild produces the identical result.
        /// </summary>
        [MenuItem("ChromaDemo/Coop/Convert Coop_Test Home Zone To Open Air")]
        public static void ConvertExistingSceneToOpenAir()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            ApplyOpenAirHomeZone();
            foreach (string wainscotName in new[] { "Prop_WallWainscot_4m_01", "Prop_WallWainscot_4m_02", "Prop_WallWainscot_4m_03" })
            {
                GameObject wainscot = GameObject.Find("HomesteadProps/" + wainscotName);
                if (wainscot != null)
                {
                    Object.DestroyImmediate(wainscot);
                }
            }

            CrateArtBuilder.DisguiseProps();
            StationArtBuilder.DisguiseStations();
            BuildOutdoor(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[CoopTestSceneBuilder] Converted " + ScenePath + " home zone to open air (outdoor prefabs + sky controller).");
        }

        public const string OutdoorDir = "Assets/Art/Environment/Outdoor";
        public static readonly string[] OutdoorPrefabs = { "Outdoor_Ground", "Outdoor_Boundary", "Outdoor_TreeRing", "Outdoor_ForestBelt", "Outdoor_Lighting", "Outdoor_Walkways" };

        /// <summary>
        /// Outdoor art pass (Dr.animal): instantiates the four outdoor prefabs under a root "Outdoor"
        /// at the origin (grass ground 120x120, invisible boundary colliders at the old wall lines
        /// ±10.25, tree ring beyond r ≥ 11.9, and the Sun/Moon/Stars + OutdoorSkyController rig),
        /// switches the three old room point lights off (objects stay) and deactivates the old
        /// pillars (children off; the Pillars root stays for CoopIntegrationSceneTests). The dungeon
        /// rooms are separate prefabs and stay closed 12x12 rooms.
        /// </summary>
        private static void BuildOutdoor(Scene scene)
        {
            foreach (string lightName in new[] { "Lighting/Light_CeilingWarm", "Lighting/Light_AccentCyan", "Lighting/Light_AccentEmber" })
            {
                GameObject lightGo = GameObject.Find(lightName);
                Light roomLight = lightGo != null ? lightGo.GetComponent<Light>() : null;
                if (roomLight != null)
                {
                    roomLight.enabled = false;
                }
            }

            GameObject pillars = GameObject.Find("Environment/Pillars");
            if (pillars != null)
            {
                foreach (Transform pillar in pillars.transform)
                {
                    pillar.gameObject.SetActive(false);
                }
            }

            // Clean up the temporary open-air sun from the first conversion, if present.
            GameObject tempSun = GameObject.Find("Lighting/Light_Sun");
            if (tempSun != null)
            {
                Object.DestroyImmediate(tempSun);
            }

            GameObject previous = GameObject.Find("Outdoor");
            if (previous != null)
            {
                Object.DestroyImmediate(previous);
            }

            var rootGo = new GameObject("Outdoor");
            foreach (string prefabName in OutdoorPrefabs)
            {
                string assetPath = OutdoorDir + "/" + prefabName + ".prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null)
                {
                    Debug.LogError("[CoopTestSceneBuilder] Missing outdoor prefab " + assetPath);
                    continue;
                }

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = prefabName;
                instance.transform.SetParent(rootGo.transform, true);
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;
            }

            // DayNightAtmosphere drives ambient/fog presets only; sky/sun/moon/stars are OutdoorSkyController's.
            DayNightAtmosphere atmosphere = Object.FindFirstObjectByType<DayNightAtmosphere>();
            if (atmosphere != null)
            {
                var so = new SerializedObject(atmosphere);
                SerializedProperty lightsProp = so.FindProperty("lights");
                if (lightsProp != null)
                {
                    lightsProp.arraySize = 0;
                }

                SerializedProperty day = so.FindProperty("daySkybox");
                if (day != null)
                {
                    day.objectReferenceValue = null;
                }

                SerializedProperty night = so.FindProperty("nightSkybox");
                if (night != null)
                {
                    night.objectReferenceValue = null;
                }

                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ApplyHomePalette()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(HomeZoneMaterialBuilder.FloorMat) == null
                || AssetDatabase.LoadAssetAtPath<Material>(HomeZoneMaterialBuilder.WallMat) == null
                || AssetDatabase.LoadAssetAtPath<Material>(HomeZoneMaterialBuilder.CeilingMat) == null
                || AssetDatabase.LoadAssetAtPath<Material>(HomeZoneMaterialBuilder.PillarMat) == null)
            {
                HomeZoneMaterialBuilder.BuildMaterials();
            }

            HomeZoneMaterialBuilder.ApplyToCoopRoom(GameObject.Find("Environment"));
        }

        private static void BuildHomesteadProps(Scene scene)
        {
            PlaceArtProps(scene, PropsDir, HomesteadPropsRootName, HomesteadProps);
        }

        private static void BuildForestProps(Scene scene)
        {
            PlaceArtProps(scene, ForestPropsDir, ForestPropsRootName, ForestPlacements);
        }

        private static void PlaceArtProps(Scene scene, string prefabDir, string rootName, ArtPropPlacement[] placements)
        {
            var rootGo = new GameObject(rootName);
            Transform root = rootGo.transform;
            var placed = new Dictionary<string, int>();
            foreach (ArtPropPlacement placement in placements)
            {
                string assetPath = prefabDir + "/" + placement.Prefab + ".prefab";
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab == null)
                {
                    Debug.LogError("[CoopTestSceneBuilder] Missing prop prefab " + assetPath);
                    continue;
                }

                placed.TryGetValue(placement.Prefab, out int index);
                index++;
                placed[placement.Prefab] = index;

                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                instance.name = placement.Prefab + "_" + index.ToString("00");
                instance.transform.SetParent(root, true);
                instance.transform.position = new Vector3(placement.X, placement.Y, placement.Z);
                instance.transform.rotation = Quaternion.Euler(0f, placement.Yaw, 0f);
            }
        }

        private static GameObject InstantiateArtPrefab(Scene scene, string assetPath, string name, Vector3 position, float yaw)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (prefab == null)
            {
                Debug.LogError("[CoopTestSceneBuilder] Missing art prefab " + assetPath);
                return null;
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = name;
            instance.transform.position = position;
            instance.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return instance;
        }

        private static void RegisterSceneInBuildSettings()
        {
            var list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
            {
                if (entry.path == ScenePath)
                {
                    continue;
                }

                list.Add(entry);
            }

            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
