using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class MonsterDirectorTests
    {
        private const ushort TestPort = 47945;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private GameObject _floorGo;
        private GameObject _runViewGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private DungeonManager _dungeon;
        private MonsterDirector _director;
        private DungeonRunView _runView;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private DungeonAgent _agent;

        private static readonly MonsterKind[] AllKinds =
        {
            MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden,
        };

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject cyclePrefab = Resources.Load<GameObject>("Network/DayNightCycle");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
            Assert.IsNotNull(cyclePrefab, "Missing Resources/Network/DayNightCycle.prefab");
            Assert.IsNotNull(economyPrefab, "Missing Resources/Network/EconomyManager.prefab");
            Assert.IsNotNull(dungeonPrefab, "Missing Resources/Network/DungeonManager.prefab");

            _floorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _floorGo.name = "TestFloor";
            _floorGo.transform.position = new Vector3(0f, -0.25f, 0f);
            _floorGo.transform.localScale = new Vector3(2000f, 0.5f, 2000f);

            _managerGo = new GameObject("NetworkManager");
            _managerGo.SetActive(false);
            _manager = _managerGo.AddComponent<NetworkManager>();
            UnityTransport transport = _managerGo.AddComponent<UnityTransport>();
            _manager.NetworkConfig = new NetworkConfig();
            _manager.NetworkConfig.NetworkTransport = transport;
            _manager.NetworkConfig.PlayerPrefab = playerPrefab;
            _managerGo.SetActive(true);
            _manager.AddNetworkPrefab(playerPrefab);
            _manager.AddNetworkPrefab(cyclePrefab);
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            foreach (MonsterKind kind in AllKinds)
            {
                GameObject monsterPrefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind));
                Assert.IsNotNull(monsterPrefab, "Missing monster prefab for " + kind);
                _manager.AddNetworkPrefab(monsterPrefab);
            }

            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _cycleGo = UnityEngine.Object.Instantiate(cyclePrefab);
            _cycle = _cycleGo.GetComponent<DayNightCycle>();
            _cycleGo.GetComponent<NetworkObject>().Spawn(true);

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economy.ConfigureServer(40, EconomyRules.DebtCeiling, EconomyRules.MaxOverdueRounds);
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _dungeon = _dungeonGo.GetComponent<DungeonManager>();
            _director = _dungeonGo.GetComponent<MonsterDirector>();
            Assert.IsNotNull(_director, "DungeonManager prefab needs MonsterDirector (rebuild it).");
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            _runViewGo = new GameObject("DungeonRunView");
            _runView = _runViewGo.AddComponent<DungeonRunView>();
            _runView.Bind(_dungeon);

            float deadline = Time.realtimeSinceStartup + 5f;
            while ((_player == null || _agent == null || _inventory == null) && Time.realtimeSinceStartup < deadline)
            {
                _player = UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>();
                if (_player != null)
                {
                    _agent = _player.GetComponent<DungeonAgent>();
                    _inventory = _player.GetComponent<PlayerInventory>();
                }
                if (_player == null || _agent == null || _inventory == null) yield return null;
            }
            Assert.IsNotNull(_player, "Host player was not spawned.");
            Assert.IsNotNull(_agent, "DungeonAgent missing on NetworkPlayer prefab.");
            Assert.IsNotNull(_inventory, "PlayerInventory missing on NetworkPlayer prefab.");
            yield return WaitUntil(() => _inventory.IsSpawned && _dungeon.BoundCycle == _cycle && _dungeon.BoundEconomy == _economy, 3f);
        }

        private IEnumerator EnterNight()
        {
            _cycle.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 4f);
            yield return WaitForMonsters(25);
        }

        private IEnumerator WaitForMonsters(int expected)
        {
            yield return WaitUntil(() => _runView.IsBuilt && _director.MonsterCount == expected, 5f);
        }

        private void PlacePlayer(Vector3 position)
        {
            _player.transform.position = position;
            Physics.SyncTransforms();
        }

        private MonsterAgent FirstMonsterOnFloor(int floor, MonsterKind kind)
        {
            for (int i = 0; i < _director.MonsterCount; i++)
            {
                MonsterAgent m = _director.GetMonster(i);
                if (m != null && m.Floor == floor && m.Kind == kind && m.IsAlive)
                {
                    return m;
                }
            }

            Assert.Fail("No " + kind + " on floor " + floor);
            return null;
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_cycleGo != null) UnityEngine.Object.Destroy(_cycleGo);
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_runViewGo != null) UnityEngine.Object.Destroy(_runViewGo);
            yield return null;
            yield return null;
            foreach (MonsterAgent leftover in UnityEngine.Object.FindObjectsByType<MonsterAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (PlayerInventory leftover in UnityEngine.Object.FindObjectsByType<PlayerInventory>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            foreach (DungeonAgent leftover in UnityEngine.Object.FindObjectsByType<DungeonAgent>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            DayNightCycle leftoverCycle = UnityEngine.Object.FindFirstObjectByType<DayNightCycle>();
            if (leftoverCycle != null) UnityEngine.Object.Destroy(leftoverCycle.gameObject);
            GameObject runRoot = GameObject.Find("DungeonRun");
            if (runRoot != null) UnityEngine.Object.Destroy(runRoot);
            yield return null;
        }

        [Test]
        public void Prefabs_MonsterPrefabs_AndPartPickup_ExistWithContract()
        {
            foreach (MonsterKind kind in AllKinds)
            {
                string path = MonsterRules.MonsterPrefabResourcePath(kind);
                GameObject prefab = Resources.Load<GameObject>(path);
                Assert.IsNotNull(prefab, "Missing Resources/" + path);
                Assert.AreEqual(MonsterRules.MonsterPrefabNameFor(kind), prefab.name, "Prefab name " + prefab.name);
                NetworkObject no = prefab.GetComponent<NetworkObject>();
                Assert.IsNotNull(no, path + " needs NetworkObject");
                Assert.AreNotEqual(0u, no.PrefabIdHash, path + " needs a valid NetworkObject hash");
                NetworkTransform nt = prefab.GetComponent<NetworkTransform>();
                Assert.IsNotNull(nt, path + " needs NetworkTransform");
                Assert.AreEqual(NetworkTransform.AuthorityModes.Server, nt.AuthorityMode);
                Assert.IsTrue(nt.Interpolate);
                MonsterAgent agent = prefab.GetComponent<MonsterAgent>();
                Assert.IsNotNull(agent, path + " needs MonsterAgent");
                Assert.AreEqual(kind, agent.Kind);
                Assert.IsNotNull(prefab.transform.Find("Body"), path + " needs a Body visual child");
                Assert.IsNull(prefab.GetComponentInChildren<Collider>(true), "Monsters do not need physics colliders in the greybox.");
            }

            GameObject pickup = Resources.Load<GameObject>(MonsterRules.PartPickupPrefabPath);
            Assert.IsNotNull(pickup, "Missing Resources/" + MonsterRules.PartPickupPrefabPath);
            Assert.IsNotNull(pickup.GetComponent<DungeonPartView>());
            BoxCollider box = pickup.GetComponent<BoxCollider>();
            Assert.IsNotNull(box);
            Assert.IsFalse(box.isTrigger);

            GameObject managerPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            Assert.IsNotNull(managerPrefab.GetComponent<MonsterDirector>(), "DungeonManager prefab needs MonsterDirector (rebuild it).");
            MonsterDatabase.Reload();
            Assert.AreEqual(4, MonsterDatabase.Count);
        }

        [UnityTest]
        public IEnumerator Host_RunStart_SpawnsMonsters_ByRoomKindAndLevel()
        {
            yield return StartHost();
            yield return EnterNight();
            Assert.IsNotNull(_director);
            Assert.AreEqual(25, _director.AliveCount);
            int seed = _dungeon.RunSeed;
            int nextId = 0;
            int expectedByFloor = 0;
            for (int floor = 1; floor <= 5; floor++)
            {
                DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(seed, floor);
                List<Vector3> points = _runView.GetMonsterSpawnPoints(floor);
                int level = DungeonRules.MonsterLevelForFloor(floor);
                int floorCount = 0;
                for (int cellIndex = 0; cellIndex < layout.CellCount; cellIndex++)
                {
                    DungeonCell cell = layout.GetCell(cellIndex);
                    int count = MonsterRules.MonsterCountForRoom(cell.Kind);
                    for (int slot = 0; slot < count; slot++)
                    {
                        MonsterAgent agent = _director.FindMonster(nextId);
                        Assert.IsNotNull(agent, "Missing monster id " + nextId);
                        MonsterKind expectedKind = cell.Kind == DungeonRoomKind.Finale ? MonsterKind.RoyalWarden : MonsterRules.MonsterKindForSpawn(floor, slot);
                        Assert.AreEqual(expectedKind, agent.Kind, "monster " + nextId);
                        Assert.AreEqual(level, agent.Level, "monster " + nextId);
                        Assert.AreEqual(floor, agent.Floor, "monster " + nextId);
                        MonsterDefinition def = MonsterDatabase.Find(expectedKind);
                        Assert.AreEqual(MonsterRules.MaxHp(def, level), agent.MaxHp, 0.001f);
                        Assert.AreEqual(agent.MaxHp, agent.Hp, 0.001f);
                        Assert.AreEqual(MonsterAiState.Patrol, agent.State);
                        Vector3 expectedPos = points[cellIndex * DungeonRules.MonsterSpawnMarkerCount + slot];
                        Assert.AreEqual(expectedPos.x, agent.transform.position.x, 0.05f, "spawn x id " + nextId);
                        Assert.AreEqual(expectedPos.z, agent.transform.position.z, 0.05f, "spawn z id " + nextId);
                        nextId++;
                        floorCount++;
                        expectedByFloor++;
                    }
                }

                if (floor == 1) Assert.AreEqual(4, floorCount, "Floor 1: 2 combat rooms x 2.");
                if (floor == 2) Assert.AreEqual(6, floorCount);
                if (floor == 3) Assert.AreEqual(6, floorCount);
                if (floor == 4) Assert.AreEqual(8, floorCount);
                if (floor == 5) Assert.AreEqual(1, floorCount, "Floor 5 has exactly one boss.");
            }

            Assert.AreEqual(25, expectedByFloor);
            Vector3 floor1Spawn = DungeonRules.StartSpawnPosition(DungeonGenerator.GenerateFloor(seed, 1));
            for (int i = 0; i < _director.MonsterCount; i++)
            {
                MonsterAgent m = _director.GetMonster(i);
                if (m.Floor == 1)
                {
                    Assert.Greater(MonsterRules.HorizontalDistance(m.transform.position, floor1Spawn), 7.5f, "Entry room must stay monster-free so spawn campers are safe.");
                }
            }

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(_manager.LocalClientId));
            yield return null;
            yield return null;
            Assert.AreEqual(0, _director.MonsterCount, "Run end despawns every monster.");
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_Slime_Chases_Attacks_DrainsMana_AndLeashesBack()
        {
            yield return StartHost();
            yield return EnterNight();
            MonsterAgent slime = FirstMonsterOnFloor(1, MonsterKind.ManaSlime);
            Assert.IsNotNull(slime);
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            PlayerInventory inventory = _player.GetComponent<PlayerInventory>();
            float manaBefore = inventory.Mana;

            // Stand 1.2 m from the slime (inside attack range 1.8): it winds up (0.25 s) and bites for 7.
            Vector3 attackSpot = slime.transform.position + new Vector3(0f, 0.05f, 1.2f);
            PlacePlayer(attackSpot);
            yield return WaitUntil(() => slime.State == MonsterAiState.Chase || slime.State == MonsterAiState.Attack, 2f);
            yield return WaitUntil(() => combat.Hp < 100f, 4f);
            Assert.AreEqual(100f - 7f, combat.Hp, 0.01f, "Level 2 slime bite deals 7.");
            Assert.That(inventory.Mana, Is.LessThan(manaBefore - 5f), "Mana Bite drains 10 mana.");

            // Walk far away: the slime disengages, returns to spawn and then patrols.
            PlacePlayer(new Vector3(0f, 0.05f, 0f));
            yield return WaitUntil(() => slime.State == MonsterAiState.Return || slime.State == MonsterAiState.Patrol, 3f);
            yield return WaitUntil(() => slime.State == MonsterAiState.Patrol, 6f);
            Assert.LessOrEqual(MonsterRules.HorizontalDistance(slime.transform.position, slime.SpawnPosition), 0.3f, "Returned to spawn before patrolling.");
            Vector3 patrolStart = slime.transform.position;
            yield return WaitUntil(() => MonsterRules.HorizontalDistance(slime.transform.position, patrolStart) > 0.2f, 5f);
            Assert.AreEqual(MonsterAiState.Patrol, slime.State);
            Assert.AreEqual(100f - 7f, combat.Hp, 0.01f, "Stayed out of aggro after leaving.");
        }

        [UnityTest]
        public IEnumerator Host_DeeperMonsters_UseTheirSkills_OnPlayer()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            for (int i = 0; i < 3; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(4, _dungeon.LocalFloor);

            MonsterAgent bird = FirstMonsterOnFloor(4, MonsterKind.StormBird);
            Assert.IsNotNull(bird);
            Assert.AreEqual(8, bird.Level);
            int birdHits = 0;
            MonsterSkillKind birdSkill = MonsterSkillKind.None;
            float birdDamage = 0f;
            bird.AttackHit += (m, skill, target, damage) => { birdHits++; birdSkill = skill; birdDamage = damage; };
            PlacePlayer(bird.transform.position + new Vector3(0f, 0.05f, 4.5f));
            yield return WaitUntil(() => birdHits > 0, 4f);
            Assert.AreEqual(MonsterSkillKind.GustBolt, birdSkill);
            Assert.AreEqual(12f, birdDamage, 0.01f, "Level 8 Gust Bolt deals 12.");
            Assert.AreEqual(100f - 12f, combat.Hp, 0.01f);

            combat.ServerResetHp();
            PlacePlayer(new Vector3(0f, 0.05f, 0f));
            yield return new WaitForSeconds(0.25f);
            MonsterAgent crab = FirstMonsterOnFloor(4, MonsterKind.WaterCrab);
            Assert.IsNotNull(crab);
            Assert.AreEqual(8, crab.Level);
            int crabHits = 0;
            MonsterSkillKind crabSkill = MonsterSkillKind.None;
            float crabDamage = 0f;
            crab.AttackHit += (m, skill, target, damage) => { crabHits++; crabSkill = skill; crabDamage = damage; };
            PlacePlayer(crab.transform.position + new Vector3(0f, 0.05f, 3.5f));
            yield return WaitUntil(() => crabHits > 0, 5f);
            Assert.AreEqual(MonsterSkillKind.WaterJet, crabSkill);
            Assert.AreEqual(14f, crabDamage, 0.01f, "Level 8 Water Jet deals 14.");
            Assert.Less(combat.Hp, 100f);
            combat.ServerResetHp();
            PlacePlayer(new Vector3(0f, 0.05f, 0f));
        }

        [UnityTest]
        public IEnumerator Host_Boss_UsesSlamAndNova_AndDyingUnlocksAltar()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            for (int i = 0; i < 4; i++) Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDescend(host));
            Assert.AreEqual(5, _dungeon.LocalFloor);
            MonsterAgent boss = FirstMonsterOnFloor(5, MonsterKind.RoyalWarden);
            Assert.IsNotNull(boss);
            Assert.AreEqual(10, boss.Level);
            Assert.AreEqual(120f, boss.MaxHp, 0.001f);
            var hits = new List<(MonsterSkillKind skill, float damage)>();
            boss.AttackHit += (m, skill, target, damage) => hits.Add((skill, damage));

            // Spawn point is 5.39 m from the boss spawn: inside BloodNova range (5.5), outside slam (2.8).
            yield return WaitUntil(() => hits.Count >= 1, 4f);
            Assert.AreEqual(MonsterSkillKind.BloodNova, hits[0].skill);
            Assert.AreEqual(28.5f, hits[0].damage, 0.01f, "Blood Nova at level 10 deals 28.5.");
            Assert.AreEqual(100f - 28.5f, combat.Hp, 0.01f);
            combat.ServerResetHp();

            // Step next to the boss: Royal Slam (19) with its 0.5 s windup.
            Vector3 slamSpot = boss.transform.position + new Vector3(0f, 0.05f, 2.2f);
            PlacePlayer(slamSpot);
            yield return WaitUntil(() => hits.Count >= 2, 5f);
            Assert.AreEqual(MonsterSkillKind.RoyalSlam, hits[1].skill);
            Assert.AreEqual(19f, hits[1].damage, 0.01f, "Royal Slam at level 10 deals 19.");
            Assert.Less(combat.Hp, 100f);
            combat.ServerResetHp();
            PlacePlayer(new Vector3(0f, 0.05f, 0f));
            yield return null;

            int bossDied = 0;
            ushort bossDiedId = 0;
            ulong bossKiller = ulong.MaxValue;
            boss.Died += (m, killer) => { bossDied++; bossDiedId = (ushort)m.MonsterId; bossKiller = killer; };
            int bossEvent = 0;
            _dungeon.BossDefeatedEvent += () => bossEvent++;
            int before = _dungeon.PartCount;
            ushort expectedBossId = (ushort)boss.MonsterId;
            Assert.IsTrue(boss.ServerApplyDamage(500f, host));
            Assert.IsFalse(boss.IsAlive);
            Assert.IsTrue(_dungeon.BossDefeated);
            Assert.AreEqual(1, bossDied);
            Assert.AreEqual(expectedBossId, bossDiedId);
            Assert.AreEqual(host, bossKiller);
            Assert.AreEqual(1, bossEvent);
            Assert.AreEqual(before + 1, _dungeon.PartCount, "Boss always drops a Warden Crown Shard stack.");
            DungeonPartEntry drop = _dungeon.GetPart(before);
            Assert.AreEqual(MonsterPartKind.WardenCrownShard, drop.PartKind);
            Assert.That(drop.Count, Is.InRange(1, 2));
            Assert.AreEqual((byte)5, drop.Floor);
            Assert.AreEqual(24, _director.MonsterCount);
            Assert.IsNull(_director.FindMonster(24));
            Assert.AreEqual("The royal altar hums, waiting for the royal blade.", DungeonRules.ResolveFinaleAltarPrompt(true, 5, _dungeon.BossDefeated).Text);
            _cycle.ServerConfigureDayDuration(10f);
        }

        [UnityTest]
        public IEnumerator Host_PlayerMelee_KillsLowLevelMonster_DropsPart_AndPickupWorks()
        {
            yield return StartHost();
            yield return EnterNight();
            ulong host = _manager.LocalClientId;
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            MonsterAgent slime = FirstMonsterOnFloor(1, MonsterKind.ManaSlime);
            Assert.IsNotNull(slime);
            Vector3 aim = slime.transform.position - _player.transform.position;
            aim.y = 0f;
            aim.Normalize();
            Vector3 spot = slime.transform.position - aim * 1.6f;
            spot.y = 0.05f;
            PlacePlayer(spot);
            Assert.AreEqual(AttackResult.NotAllowed, _director.ServerMeleeAttack(host, new Vector3(float.NaN, 0f, 0f)), "Non-finite aim must be rejected.");
            Assert.AreEqual(AttackResult.NotAllowed, _director.ServerMeleeAttack(host, new Vector3(float.PositiveInfinity, 0f, 0f)), "Infinite aim must be rejected.");
            Assert.AreEqual(AttackResult.Ok, _director.ServerMeleeAttack(host, aim));
            Assert.AreEqual(6f, slime.Hp, 0.01f, "Light hit deals 6; Lv2 slime has 12.");
            Assert.AreEqual(AttackResult.OnCooldown, _director.ServerMeleeAttack(host, aim));
            yield return new WaitForSeconds(CombatRules.AttackCooldownSeconds + 0.08f);
            Assert.AreEqual(AttackResult.Miss, _director.ServerMeleeAttack(host, -aim), "Swinging away misses.");
            yield return new WaitForSeconds(CombatRules.AttackCooldownSeconds + 0.08f);
            int monsterDied = 0;
            ushort diedId = 0;
            ulong killer = ulong.MaxValue;
            Vector3 diedPos = Vector3.zero;
            _director.MonsterDied += (id, kind, floor, kil, pos) => { monsterDied++; diedId = id; killer = kil; diedPos = pos; };
            ushort slimeId = (ushort)slime.MonsterId;
            Assert.AreEqual(AttackResult.Ok, _director.ServerMeleeAttack(host, aim));
            Assert.AreEqual(1, monsterDied);
            Assert.AreEqual(slimeId, diedId);
            Assert.AreEqual(host, killer);
            Assert.Greater(diedPos.y, -1f);
            Assert.AreEqual(24, _director.MonsterCount);
            Assert.AreEqual(1, _dungeon.PartCount);
            DungeonPartEntry drop = _dungeon.GetPart(0);
            Assert.AreEqual(MonsterPartKind.ManaSlimeGel, drop.PartKind);
            Assert.That(drop.Count, Is.InRange(1, 2));
            Assert.AreEqual((byte)1, drop.Floor);
            Assert.AreEqual(0.3f, drop.Position.y, 0.01f);
            Assert.AreEqual(AttackResult.NotAllowed, _director.ServerMeleeAttack(999UL, aim));

            Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(7UL, host));
            yield return new WaitForSeconds(CombatRules.AttackCooldownSeconds + 0.08f);
            Assert.AreEqual(AttackResult.CarryingBody, _director.ServerMeleeAttack(host, aim));
            Assert.AreEqual(DungeonActionResult.CarryingBody, _dungeon.ServerExtract(host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDropBody(host));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(host));
            _cycle.ServerConfigureDayDuration(10f);
        }
    }
}
