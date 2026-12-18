using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class DungeonSceneTests
    {
        private const ushort TestPort = 47922;
        private NetworkSession _session;
        private NetworkManager _nm;
        private FarmManager _farm;
        private EconomyManager _economy;
        private DayNightCycle _cycle;
        private DungeonManager _dungeon;
        private DungeonBootstrap _dungeonBootstrap;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            yield return SceneManager.LoadSceneAsync("Coop_Test", LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        private static IEnumerator StopHost(NetworkSession session, NetworkManager nm)
        {
            session.Leave();
            float deadline = Time.realtimeSinceStartup + 5f;
            while (nm.IsListening && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            yield return null;
        }

        private static float FlatDistance(Vector3 a, Vector3 b)
        {
            return Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        }

        private static T FindInActiveScene<T>() where T : Component
        {
            Scene active = SceneManager.GetActiveScene();
            T[] all = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].gameObject.scene == active)
                {
                    return all[i];
                }
            }

            return null;
        }

        private static T FindBootstrapByHud<THud, T>(THud hud) where THud : Component where T : Component
        {
            if (hud == null)
            {
                return null;
            }

            T[] all = UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
            {
                // NetworkManagers live in DontDestroyOnLoad after hosting, so match bootstraps by their scene HUD.
                System.Reflection.PropertyInfo hudProperty = typeof(T).GetProperty("Hud");
                if (hudProperty != null && ReferenceEquals(hudProperty.GetValue(all[i]), hud))
                {
                    return all[i];
                }
            }

            return null;
        }

        private static int FirstRelicOnFloor(DungeonManager dungeon, int floor)
        {
            for (int i = 0; i < dungeon.RelicCount; i++)
            {
                DungeonRelicEntry entry = dungeon.GetRelic(i);
                if (entry.Floor == floor && !entry.Taken) return entry.RelicId;
            }
            Assert.Fail("No relic on floor " + floor);
            return -1;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null && candidate.IsListening) candidate.Shutdown();
            }
            yield return null;
            yield return null;
            foreach (NetworkManager candidate in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (candidate != null) UnityEngine.Object.Destroy(candidate.gameObject);
            }
            yield return null;
            yield return null;
            GameObject leftoverRoot = GameObject.Find("DungeonRun");
            if (leftoverRoot != null) UnityEngine.Object.Destroy(leftoverRoot);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasDungeonWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            DungeonHud hud = FindInActiveScene<DungeonHud>();
            Assert.IsNotNull(hud, "DungeonHud missing from Coop_Test.");
            DungeonBootstrap bootstrap = FindBootstrapByHud<DungeonHud, DungeonBootstrap>(hud);
            Assert.IsNotNull(bootstrap, "DungeonBootstrap missing from Coop_Test.");
            NetworkManager nm = bootstrap.GetComponent<NetworkManager>();
            Assert.IsNotNull(nm, "DungeonBootstrap must sit on the NetworkManager object.");
            Assert.AreSame(hud, bootstrap.Hud);
            Assert.IsNull(bootstrap.ActiveDungeon);

            Transform canvasTransform = hud.transform.Find("DungeonCanvas");
            Assert.IsNotNull(canvasTransform, "DungeonCanvas missing.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.IsFalse(canvas.enabled, "Dungeon HUD must stay hidden before a host starts.");
            Assert.IsNull(hud.BoundManager);
            Assert.IsNotNull(hud.transform.Find("DungeonCanvas/DungeonPanel/FloorText").GetComponent<Text>());
            Assert.IsNotNull(hud.transform.Find("DungeonCanvas/DungeonPanel/StatusText").GetComponent<Text>());
            Transform promptPanel = hud.transform.Find("DungeonCanvas/DungeonPromptPanel");
            Assert.IsNotNull(promptPanel);
            Assert.IsNotNull(promptPanel.Find("PromptText").GetComponent<Text>());
            Assert.IsFalse(promptPanel.gameObject.activeSelf, "Dungeon prompt panel starts hidden.");

            DungeonRunView runView = FindInActiveScene<DungeonRunView>();
            Assert.IsNotNull(runView, "DungeonRunView missing from Coop_Test.");
            Assert.IsFalse(runView.IsBuilt);
            Assert.IsNull(GameObject.Find("DungeonRun"));
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DungeonManager>(), "DungeonManager must only exist after hosting starts.");

            bool dungeonPrefabRegistered = false;
            foreach (NetworkPrefab entry in nm.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry.Prefab != null && entry.Prefab.GetComponent<DungeonManager>() != null) dungeonPrefabRegistered = true;
            }
            Assert.IsTrue(dungeonPrefabRegistered, "DungeonManager prefab must be registered on NetworkManager.");

            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab, "PlayerPrefab missing.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<DungeonAgent>(), "NetworkPlayer prefab must carry DungeonAgent.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<DungeonInteractor>(), "NetworkPlayer prefab must carry DungeonInteractor.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<PlayerInventory>(), "NetworkPlayer prefab must keep PlayerInventory.");

            for (int k = 0; k <= (int)DungeonRoomKind.Finale; k++)
            {
                string path = DungeonRules.RoomsResourceFolder + "/" + DungeonRules.PrefabNameFor((DungeonRoomKind)k);
                Assert.IsNotNull(Resources.Load<GameObject>(path), "Missing room prefab Resources/" + path);
            }
            Assert.IsNotNull(Resources.Load<GameObject>(DungeonRules.RoomsResourceFolder + "/" + DungeonRules.RelicPrefabName));

            // Existing systems and teammate audio wiring must survive the scene rebuild.
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>(), "FarmBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>(), "EconomyBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>(), "DayNightBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(nm.GetComponent<AudioBootstrap>(), "AudioBootstrap wiring must stay on the NetworkManager object.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioManager>(), "AudioManager missing from Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioDirector>(), "AudioDirector missing from Coop_Test.");
        }

        private IEnumerator StartSceneHost()
        {
            yield return LoadCoopScene();
            FarmBootstrap farmBootstrap = FindBootstrapByHud<FarmHud, FarmBootstrap>(FindInActiveScene<FarmHud>());
            EconomyBootstrap economyBootstrap = FindBootstrapByHud<EconomyHud, EconomyBootstrap>(FindInActiveScene<EconomyHud>());
            DayNightBootstrap dayBootstrap = FindBootstrapByHud<DayNightHud, DayNightBootstrap>(FindInActiveScene<DayNightHud>());
            _dungeonBootstrap = FindBootstrapByHud<DungeonHud, DungeonBootstrap>(FindInActiveScene<DungeonHud>());
            Assert.IsNotNull(farmBootstrap);
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(dayBootstrap);
            Assert.IsNotNull(_dungeonBootstrap);
            _nm = _dungeonBootstrap.GetComponent<NetworkManager>();
            Assert.IsNotNull(_nm);
            _session = _nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(_session);
            _nm.SetSingleton();
            Assert.IsTrue(_session.StartHost(TestPort));
            yield return WaitUntil(() =>
                farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned
                && economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned
                && dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned
                && _dungeonBootstrap.ActiveDungeon != null && _dungeonBootstrap.ActiveDungeon.IsSpawned, 5f);
            _farm = farmBootstrap.ActiveFarm;
            _economy = economyBootstrap.ActiveEconomy;
            _cycle = dayBootstrap.ActiveCycle;
            _dungeon = _dungeonBootstrap.ActiveDungeon;
            yield return WaitUntil(() => _dungeon.BoundCycle == _cycle && _dungeon.BoundEconomy == _economy
                && _economy.BoundCycle == _cycle && _economy.BoundFarm == _farm, 3f);
            NetworkPlayer player = FindInActiveScene<NetworkPlayer>();
            if (player == null) player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            Assert.IsNotNull(player, "Host player was not spawned.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_NightStartsDungeon_TeleportsHost_AndBuildsFloors()
        {
            yield return StartSceneHost();
            NetworkSession session = _session;
            NetworkManager nm = _nm;
            FarmManager farm = _farm;
            EconomyManager economy = _economy;
            DayNightCycle cycle = _cycle;
            DungeonManager dungeon = _dungeon;
            DungeonBootstrap dungeonBootstrap = _dungeonBootstrap;
            Assert.IsNotNull(dungeonBootstrap, "DungeonBootstrap reference is null.");
            Assert.IsNotNull(dungeonBootstrap.Hud, "DungeonBootstrap.Hud is null on " + dungeonBootstrap.gameObject.name + ".");
            DungeonHud hud = dungeonBootstrap.Hud;
            Transform canvasTransform = hud.transform.Find("DungeonCanvas");
            Assert.IsNotNull(canvasTransform, "DungeonCanvas missing under " + hud.name + ".");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Text floorText = GameObject.Find("DungeonCanvas/DungeonPanel/FloorText").GetComponent<Text>();
            Text statusText = GameObject.Find("DungeonCanvas/DungeonPanel/StatusText").GetComponent<Text>();

            Assert.IsTrue(canvas.enabled);
            Assert.IsFalse(dungeon.IsActive);
            Assert.IsFalse(economy.InDungeon);
            Assert.AreEqual("Floor: -", floorText.text);
            Assert.AreEqual("Not in dungeon", statusText.text);
            Assert.IsNull(GameObject.Find("DungeonRun"));

            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night && dungeon.IsActive, 4f);
            yield return null;
            yield return null;

            Assert.IsTrue(economy.InDungeon);
            Assert.IsFalse(farm.IsFarmOpen, "The farm stays closed once night falls.");
            Assert.AreEqual("Floor: 1/5", floorText.text);
            Assert.AreEqual("In dungeon", statusText.text);

            NetworkPlayer player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            Assert.IsNotNull(player);
            Assert.IsTrue(player.IsOwner);
            Assert.IsNotNull(player.GetComponent<DungeonAgent>());
            Assert.IsNotNull(player.GetComponent<DungeonInteractor>());
            Vector3 spawn = DungeonRules.StartSpawnPosition(DungeonGenerator.GenerateFloor(dungeon.RunSeed, 1));
            yield return WaitUntil(() => FlatDistance(player.transform.position, spawn) < 0.75f, 3f);

            GameObject runRoot = GameObject.Find("DungeonRun");
            Assert.IsNotNull(runRoot, "DungeonRunView must build the 5-floor greybox run at night.");
            for (int floor = 1; floor <= 5; floor++)
            {
                Assert.IsNotNull(runRoot.transform.Find("Floor_" + floor), "Floor_" + floor + " missing under DungeonRun.");
            }
            Assert.AreEqual(24, dungeon.RelicCount);

            yield return StopHost(session, nm);
            yield return null;
            Assert.IsFalse(canvas.enabled, "Dungeon HUD must hide after the host leaves.");
            Assert.IsNull(dungeonBootstrap.ActiveDungeon);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<DungeonManager>());
            Assert.IsNull(GameObject.Find("DungeonRun"), "DungeonRun root must be destroyed when the manager despawns.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_RelicVendorLoop_DescendExtract_NextDay()
        {
            yield return StartSceneHost();
            NetworkSession session = _session;
            NetworkManager nm = _nm;
            FarmManager farm = _farm;
            EconomyManager economy = _economy;
            DayNightCycle cycle = _cycle;
            DungeonManager dungeon = _dungeon;
            Text floorText = GameObject.Find("DungeonCanvas/DungeonPanel/FloorText").GetComponent<Text>();
            Text statusText = GameObject.Find("DungeonCanvas/DungeonPanel/StatusText").GetComponent<Text>();
            NetworkPlayer player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            DungeonAgent agent = player.GetComponent<DungeonAgent>();
            Assert.IsNotNull(inventory);
            Assert.IsNotNull(agent);

            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night && dungeon.IsActive, 4f);
            yield return null;
            yield return null;
            ulong host = nm.LocalClientId;
            int seed = dungeon.RunSeed;

            ushort relicId = (ushort)FirstRelicOnFloor(dungeon, 1);
            Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerPickupRelic(relicId, host));
            Assert.AreEqual(1, inventory.RelicCount);
            Assert.AreEqual(30, inventory.RelicValue);
            Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerSellRelics(host));
            Assert.AreEqual(30, economy.SpecialMoney);
            Assert.AreEqual(0, inventory.RelicCount);
            Assert.AreEqual(40, economy.Money, "Relic sales pay special money only.");

            Assert.AreEqual(ItemActionResult.Ok, inventory.ServerBuyWithSpecialMoney(ShopOfferKind.ManaPotion));
            Assert.AreEqual(20, economy.SpecialMoney);
            Assert.AreEqual(1, inventory.ManaPotions);
            Assert.AreEqual(40, economy.Money);

            Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerDescend(host));
            Assert.AreEqual(2, dungeon.LocalFloor);
            Assert.AreEqual(DungeonActionResult.NotOnFloor, dungeon.ServerExtract(host));
            yield return null;
            Assert.AreEqual("Floor: 2/5", floorText.text);
            Vector3 floor2Spawn = DungeonRules.StartSpawnPosition(DungeonGenerator.GenerateFloor(seed, 2));
            Assert.AreEqual(floor2Spawn.x, agent.LastTeleportPosition.x, 0.01f);
            Assert.AreEqual(floor2Spawn.z, agent.LastTeleportPosition.z, 0.01f);

            Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerAscend(host));
            Assert.AreEqual(1, dungeon.LocalFloor);
            Vector3 returnPos = DungeonRules.StairsReturnPosition(DungeonGenerator.GenerateFloor(seed, 1));
            Assert.AreEqual(returnPos.x, agent.LastTeleportPosition.x, 0.01f);
            Assert.AreEqual(returnPos.z, agent.LastTeleportPosition.z, 0.01f);

            Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerExtract(host));
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Assert.AreEqual(2, cycle.DayNumber);
            cycle.ServerConfigureDayDuration(10f);
            Assert.IsFalse(dungeon.IsActive);
            Assert.IsFalse(economy.InDungeon);
            Assert.IsTrue(farm.IsFarmOpen);
            Assert.AreEqual(20, economy.SpecialMoney, "Special money survives the night and the dungeon run.");
            yield return null;
            yield return null;
            Assert.AreEqual("Floor: -", floorText.text);
            Assert.AreEqual("Not in dungeon", statusText.text);
            Assert.IsNull(GameObject.Find("DungeonRun"));
            Vector3 home = PlayerSlots.SpawnPosition(0);
            yield return WaitUntil(() => FlatDistance(player.transform.position, home) < 0.75f, 3f);
            Assert.AreEqual(1, inventory.ManaPotions);
            Assert.AreEqual(20, economy.SpecialMoney);

            yield return StopHost(session, nm);
        }
    }
}

