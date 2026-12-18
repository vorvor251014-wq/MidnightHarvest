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
    public class CombatSceneTests
    {
        private const ushort TestPort = 47949;
        private NetworkSession _session;
        private NetworkManager _nm;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private static IEnumerator LoadCoopScene()
        {
            // Earlier test classes may leave a hosted NetworkManager in DontDestroyOnLoad; a stale
            // singleton would destroy the freshly loaded scene's NetworkManager on Awake.
            foreach (NetworkManager stale in UnityEngine.Object.FindObjectsByType<NetworkManager>(FindObjectsSortMode.None))
            {
                if (stale == null) continue;
                if (stale.IsListening) stale.Shutdown();
                UnityEngine.Object.Destroy(stale.gameObject);
            }

            yield return null;
            yield return null;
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
            foreach (MonsterAgent leftover in UnityEngine.Object.FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None))
            {
                if (leftover != null) UnityEngine.Object.Destroy(leftover.gameObject);
            }

            yield return null;
        }

        [UnityTest]
        public IEnumerator Scene_HasCombatWiring_WithoutHost()
        {
            yield return LoadCoopScene();

            CombatHud hud = FindInActiveScene<CombatHud>();
            Assert.IsNotNull(hud, "CombatHud missing from Coop_Test.");
            Transform canvasTransform = hud.transform.Find("CombatCanvas");
            Assert.IsNotNull(canvasTransform, "CombatCanvas missing.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.IsFalse(canvas.enabled, "Combat HUD must stay hidden before a host starts.");
            Assert.IsNotNull(hud.transform.Find("CombatCanvas/CombatPanel/HpText").GetComponent<Text>());
            Assert.IsNotNull(hud.transform.Find("CombatCanvas/CombatPanel/StateText").GetComponent<Text>());
            Assert.IsNull(hud.BoundCombat);

            NetworkManager nm = UnityEngine.Object.FindFirstObjectByType<NetworkManager>();
            Assert.IsNotNull(nm, "NetworkManager missing from Coop_Test.");
            foreach (MonsterKind kind in new[] { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden })
            {
                string path = MonsterRules.MonsterPrefabResourcePath(kind);
                GameObject monsterPrefab = Resources.Load<GameObject>(path);
                Assert.IsNotNull(monsterPrefab, "Missing monster prefab Resources/" + path);
                bool registered = false;
                foreach (NetworkPrefab entry in nm.NetworkConfig.Prefabs.Prefabs)
                {
                    if (entry != null && entry.Prefab == monsterPrefab) registered = true;
                }

                Assert.IsTrue(registered, "Monster prefab " + path + " must be registered on NetworkManager.");
            }

            Assert.IsNotNull(Resources.Load<GameObject>(MonsterRules.PartPickupPrefabPath));
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab, "PlayerPrefab missing.");
            Assert.IsNotNull(nm.NetworkConfig.PlayerPrefab.GetComponent<PlayerCombat>(), "NetworkPlayer prefab must carry PlayerCombat.");
            Transform bodyPickup = nm.NetworkConfig.PlayerPrefab.transform.Find("BodyPickup");
            Assert.IsNotNull(bodyPickup, "NetworkPlayer prefab needs BodyPickup.");
            Assert.IsNotNull(bodyPickup.GetComponent<DungeonBodyView>());
            Assert.IsNotNull(bodyPickup.GetComponent<BoxCollider>());
            Assert.IsNotNull(Resources.Load<GameObject>("Network/DungeonManager").GetComponent<MonsterDirector>(), "DungeonManager prefab needs MonsterDirector.");
            MonsterDatabase.Reload();
            Assert.AreEqual(4, MonsterDatabase.Count);

            // Existing systems and teammate audio/lobby wiring must survive the scene rebuild.
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>(), "FarmBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>(), "EconomyBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>(), "DayNightBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DungeonBootstrap>(), "DungeonBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<LobbyBootstrap>(), "LobbyBootstrap must stay in Coop_Test.");
            Assert.IsNotNull(FindInActiveScene<DungeonRunView>(), "DungeonRunView missing from Coop_Test.");
            Assert.IsNotNull(FindInActiveScene<DungeonHud>(), "DungeonHud missing from Coop_Test.");
            Assert.IsNotNull(FindInActiveScene<PlayerHud>(), "PlayerHud missing from Coop_Test.");
            Assert.IsNotNull(FindInActiveScene<LobbyHud>(), "LobbyHud missing from Coop_Test.");
            Assert.IsNotNull(nm.GetComponent<AudioBootstrap>(), "AudioBootstrap wiring must stay on the NetworkManager object.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioManager>(), "AudioManager missing from Coop_Test.");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<AudioDirector>(), "AudioDirector missing from Coop_Test.");
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<MonsterDirector>(), "MonsterDirector must only exist after hosting starts.");
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_NightSpawnsMonsters_KillDropsPart_AndPickupAddsWeight()
        {
            yield return LoadCoopScene();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            DayNightBootstrap dayBootstrap = UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>();
            DungeonBootstrap dungeonBootstrap = UnityEngine.Object.FindFirstObjectByType<DungeonBootstrap>();
            Assert.IsNotNull(farmBootstrap);
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(dayBootstrap);
            Assert.IsNotNull(dungeonBootstrap);
            _nm = dungeonBootstrap.GetComponent<NetworkManager>();
            Assert.IsNotNull(_nm);
            _session = _nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(_session);
            _nm.SetSingleton();
            Assert.IsTrue(_session.StartHost(TestPort));
            yield return WaitUntil(
                () => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned
                    && economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned
                    && dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned
                    && dungeonBootstrap.ActiveDungeon != null && dungeonBootstrap.ActiveDungeon.IsSpawned, 5f);
            DayNightCycle cycle = dayBootstrap.ActiveCycle;
            DungeonManager dungeon = dungeonBootstrap.ActiveDungeon;
            DungeonRunView runView = dungeonBootstrap.RunView;
            Assert.IsNotNull(runView, "DungeonBootstrap.RunView missing.");
            yield return WaitUntil(() => dungeon.BoundCycle == cycle && _nm.LocalClient != null && _nm.LocalClient.PlayerObject != null, 3f);
            NetworkPlayer player = _nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            ulong host = _nm.LocalClientId;
            PlayerCombat combat = player.GetComponent<PlayerCombat>();
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            MonsterDirector director = dungeon.GetComponent<MonsterDirector>();
            Assert.IsNotNull(combat, "PlayerCombat missing on the spawned player.");
            Assert.IsNotNull(inventory);
            Assert.IsNotNull(director, "MonsterDirector missing on DungeonManager.");

            cycle.ServerConfigureDayDuration(0.4f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night && dungeon.IsActive, 4f);
            yield return WaitUntil(() => runView.IsBuilt && director.MonsterCount == 25, 5f);
            Assert.AreEqual(0, runView.PartViewCount);
            Assert.AreEqual(25, director.AliveCount);
            CombatHud hud = FindInActiveScene<CombatHud>();
            Assert.IsNotNull(hud);
            yield return null;
            yield return null;
            Assert.AreSame(combat, hud.BoundCombat);
            Assert.AreEqual("HP: 100/100", hud.HpText);

            MonsterAgent slime = null;
            for (int i = 0; i < director.MonsterCount; i++)
            {
                MonsterAgent m = director.GetMonster(i);
                if (m != null && m.Floor == 1 && m.Kind == MonsterKind.ManaSlime && m.IsAlive)
                {
                    slime = m;
                    break;
                }
            }

            Assert.IsNotNull(slime, "A floor-1 slime must spawn in the scene dungeon.");
            Assert.IsTrue(slime.ServerApplyDamage(999f, host));
            yield return null;
            Assert.AreEqual(1, dungeon.PartCount);
            yield return WaitUntil(() => runView.PartViewCount == 1, 2f);
            int dropId = dungeon.GetPart(0).DropId;
            Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerPickupPart((ushort)dropId, host));
            Assert.That(inventory.MonsterPartCount, Is.InRange(1, 2));
            Assert.That(inventory.Weight, Is.GreaterThanOrEqualTo(0.5f));

            Assert.AreEqual(DungeonActionResult.Ok, dungeon.ServerExtract(host));
            yield return null;
            yield return null;
            Assert.IsFalse(dungeon.IsActive);
            Assert.AreEqual(0, director.MonsterCount);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Assert.AreEqual(2, cycle.DayNumber);
            cycle.ServerConfigureDayDuration(10f);
            yield return StopHost(_session, _nm);
        }

        [UnityTest]
        public IEnumerator Host_InCoopScene_SoloDeath_Wipes_ReturnsToLobby_StartFreshRound()
        {
            yield return LoadCoopScene();
            FarmBootstrap farmBootstrap = UnityEngine.Object.FindFirstObjectByType<FarmBootstrap>();
            EconomyBootstrap economyBootstrap = UnityEngine.Object.FindFirstObjectByType<EconomyBootstrap>();
            DayNightBootstrap dayBootstrap = UnityEngine.Object.FindFirstObjectByType<DayNightBootstrap>();
            DungeonBootstrap dungeonBootstrap = UnityEngine.Object.FindFirstObjectByType<DungeonBootstrap>();
            LobbyBootstrap lobbyBootstrap = UnityEngine.Object.FindFirstObjectByType<LobbyBootstrap>();
            Assert.IsNotNull(farmBootstrap);
            Assert.IsNotNull(economyBootstrap);
            Assert.IsNotNull(dayBootstrap);
            Assert.IsNotNull(dungeonBootstrap);
            Assert.IsNotNull(lobbyBootstrap);
            _nm = lobbyBootstrap.GetComponent<NetworkManager>();
            Assert.IsNotNull(_nm);
            _session = _nm.GetComponent<NetworkSession>();
            Assert.IsNotNull(_session);
            _nm.SetSingleton();
            Assert.IsTrue(_session.StartHost(TestPort, true));
            yield return WaitUntil(
                () => farmBootstrap.ActiveFarm != null && farmBootstrap.ActiveFarm.IsSpawned
                    && economyBootstrap.ActiveEconomy != null && economyBootstrap.ActiveEconomy.IsSpawned
                    && dayBootstrap.ActiveCycle != null && dayBootstrap.ActiveCycle.IsSpawned
                    && dungeonBootstrap.ActiveDungeon != null && dungeonBootstrap.ActiveDungeon.IsSpawned
                    && lobbyBootstrap.ActiveLobby != null && lobbyBootstrap.ActiveLobby.IsSpawned, 5f);
            LobbyManager lobby = lobbyBootstrap.ActiveLobby;
            DayNightCycle cycle = dayBootstrap.ActiveCycle;
            EconomyManager economy = economyBootstrap.ActiveEconomy;
            DungeonManager dungeon = dungeonBootstrap.ActiveDungeon;
            yield return WaitUntil(
                () => lobby.Phase == LobbyPhase.Lobby && lobby.BoundCycle == cycle && lobby.BoundEconomy == economy && lobby.BoundDungeon == dungeon
                    && _nm.LocalClient != null && _nm.LocalClient.PlayerObject != null, 4f);
            NetworkPlayer player = _nm.LocalClient.PlayerObject.GetComponent<NetworkPlayer>();
            PlayerCombat combat = player.GetComponent<PlayerCombat>();
            PlayerInventory inventory = player.GetComponent<PlayerInventory>();
            MonsterDirector director = dungeon.GetComponent<MonsterDirector>();
            LobbyHud lobbyHud = FindInActiveScene<LobbyHud>();
            Assert.IsNotNull(combat);
            Assert.IsNotNull(inventory);
            Assert.IsNotNull(director);
            Assert.IsNotNull(lobbyHud);

            lobby.ConfigureServer(5f);
            Assert.AreEqual(LobbyActionResult.Ok, lobby.ServerStartRound());
            Assert.AreEqual(LobbyPhase.Playing, lobby.Phase);
            Assert.AreEqual(1, lobby.RoundNumber);
            cycle.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => cycle.CurrentPhase == DayNightPhase.Night && dungeon.IsActive, 4f);
            yield return WaitUntil(() => director.MonsterCount == 25, 5f);
            inventory.ServerAddRelic(1);

            Assert.AreEqual(100f, combat.ServerApplyDamage(1000f), 0.01f);
            yield return null;
            yield return null;
            Assert.IsTrue(economy.IsGameOver);
            Assert.AreEqual(GameOverReason.Wipe, economy.GameOverReason);
            Assert.AreEqual(LobbyPhase.GameOver, lobby.Phase);
            Assert.AreEqual(GameOverReason.Wipe, lobby.GameOverReason);
            Assert.AreEqual("GAME OVER - Party wiped in the dungeon", lobbyHud.GameOverTitleText);
            Assert.IsTrue(lobbyHud.IsGameOverPanelVisible);
            Assert.IsFalse(dungeon.IsActive);
            Assert.AreEqual(0, inventory.RelicCount);
            Assert.IsTrue(cycle.IsPaused);
            Assert.AreEqual(0, director.MonsterCount);

            Assert.IsTrue(lobby.ServerReturnToLobby());
            Assert.AreEqual(LobbyPhase.Lobby, lobby.Phase);
            Assert.AreEqual(LobbyActionResult.Ok, lobby.ServerStartRound());
            Assert.AreEqual(LobbyPhase.Playing, lobby.Phase);
            Assert.AreEqual(2, lobby.RoundNumber);
            Assert.AreEqual(1, cycle.DayNumber);
            Assert.AreEqual(DayNightPhase.Day, cycle.CurrentPhase);
            Assert.AreEqual(40, economy.Money);
            Assert.AreEqual(100f, combat.Hp, 0.001f);
            Assert.AreEqual(0, inventory.MonsterPartCount);
            Assert.AreEqual(0, inventory.RelicCount);
            Assert.AreEqual(ItemRules.MaxMana, inventory.Mana, 0.01f);
            cycle.ServerConfigureDayDuration(10f);
            yield return StopHost(_session, _nm);
        }
    }
}
