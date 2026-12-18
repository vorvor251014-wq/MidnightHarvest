using System;
using System.Collections;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ChromaDemo.Tests
{
    public class CombatHudTests
    {
        private const ushort TestPort = 47946;
        private GameObject _managerGo;
        private GameObject _cycleGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private GameObject _floorGo;
        private GameObject _runViewGo;
        private GameObject _hudGo;
        private NetworkManager _manager;
        private DayNightCycle _cycle;
        private EconomyManager _economy;
        private DungeonManager _dungeon;
        private MonsterDirector _director;
        private DungeonRunView _runView;
        private NetworkPlayer _player;
        private PlayerInventory _inventory;
        private DungeonAgent _agent;
        private CombatHud _hud;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost(bool withRunViewAndMonsters)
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
            if (withRunViewAndMonsters)
            {
                foreach (MonsterKind kind in new[] { MonsterKind.ManaSlime, MonsterKind.StormBird, MonsterKind.WaterCrab, MonsterKind.RoyalWarden })
                {
                    GameObject monsterPrefab = Resources.Load<GameObject>(MonsterRules.MonsterPrefabResourcePath(kind));
                    Assert.IsNotNull(monsterPrefab, "Missing monster prefab for " + kind);
                    _manager.AddNetworkPrefab(monsterPrefab);
                }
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
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            if (withRunViewAndMonsters)
            {
                _runViewGo = new GameObject("DungeonRunView");
                _runView = _runViewGo.AddComponent<DungeonRunView>();
                _runView.Bind(_dungeon);
            }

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

            // Remove any CombatHud left over from a previously loaded scene so PlayerCombat.EnsureHud
            // binds the HUD created by this test.
            foreach (CombatHud existing in UnityEngine.Object.FindObjectsByType<CombatHud>(FindObjectsSortMode.None))
            {
                if (existing != null)
                {
                    UnityEngine.Object.Destroy(existing.gameObject);
                }
            }

            yield return null;
            _hudGo = new GameObject("CombatHud");
            _hud = _hudGo.AddComponent<CombatHud>();
        }

        private IEnumerator EnterNight()
        {
            _cycle.ServerConfigureDayDuration(0.35f);
            yield return WaitUntil(() => _cycle.CurrentPhase == DayNightPhase.Night && _dungeon.IsActive, 4f);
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
            if (_hudGo != null) UnityEngine.Object.Destroy(_hudGo);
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

        [UnityTest]
        public IEnumerator Hud_BuildsUi_HiddenUntilBound()
        {
            _hudGo = new GameObject("CombatHud");
            _hud = _hudGo.AddComponent<CombatHud>();
            yield return null;

            Transform canvasTransform = _hudGo.transform.Find("CombatCanvas");
            Assert.IsNotNull(canvasTransform, "CombatCanvas must be a child of CombatHud.");
            Canvas canvas = canvasTransform.GetComponent<Canvas>();
            Assert.IsNotNull(canvas);
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.IsFalse(canvas.enabled, "Combat HUD must stay hidden until bound.");
            Assert.IsNotNull(_hudGo.transform.Find("CombatCanvas/CombatPanel/HpText").GetComponent<Text>());
            Assert.IsNotNull(_hudGo.transform.Find("CombatCanvas/CombatPanel/StateText").GetComponent<Text>());
            Assert.IsNull(_hud.BoundCombat);
            Assert.IsFalse(_hud.IsBound);
            Assert.AreEqual(string.Empty, _hud.HpText);
            Assert.AreEqual(string.Empty, _hud.StateText);
            Assert.AreEqual("HP: 75/100", CombatHud.FormatHp(75f, 100f));
            Assert.AreEqual("Mana Slime Lv 2: HP 12/12", CombatHud.FormatMonsterTarget("Mana Slime", 2, 12f, 12f));
        }

        [UnityTest]
        public IEnumerator Hud_Bound_ShowsHp_AndUpdates()
        {
            yield return StartHost(false);
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            Assert.IsFalse(_hudGo.transform.Find("CombatCanvas").GetComponent<Canvas>().enabled);
            yield return EnterNight();
            yield return null;
            yield return null;

            Canvas canvas = _hudGo.transform.Find("CombatCanvas").GetComponent<Canvas>();
            Assert.IsTrue(canvas.enabled, "PlayerCombat.EnsureHud binds the scene CombatHud.");
            Assert.AreSame(combat, _hud.BoundCombat);
            Assert.IsTrue(_hud.IsBound);
            Assert.AreEqual("HP: 100/100", _hud.HpText);
            Assert.AreEqual(string.Empty, _hud.StateText);

            Assert.AreEqual(30f, combat.ServerApplyDamage(30f), 0.0001f);
            yield return null;
            Assert.AreEqual("HP: 70/100", _hud.HpText);

            _hud.Unbind();
            Assert.IsFalse(canvas.enabled, "Unbind hides the canvas synchronously.");
            Assert.IsNull(_hud.BoundCombat);
            Assert.AreEqual(string.Empty, _hud.HpText);
            Assert.AreEqual(string.Empty, _hud.StateText);
            yield return null;
            yield return null;
            Assert.AreSame(combat, _hud.BoundCombat, "PlayerCombat re-binds after Unbind while alive.");
            Assert.IsTrue(canvas.enabled);
            Assert.AreEqual("HP: 70/100", _hud.HpText);
        }

        [UnityTest]
        public IEnumerator Hud_ShowsDowned_AndCarryHint()
        {
            yield return StartHost(false);
            ulong host = _manager.LocalClientId;
            PlayerCombat combat = _player.GetComponent<PlayerCombat>();
            yield return EnterNight();
            yield return null;
            yield return null;
            Assert.AreSame(combat, _hud.BoundCombat);
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(7UL));
            Assert.IsTrue(_dungeon.ServerAddTestParticipant(8UL));

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerMarkDead(7UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(7UL, host));
            yield return null;
            Assert.AreEqual("Carrying Player 2's body - [E] Drop", _hud.StateText);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerDropBody(host));
            yield return null;
            Assert.AreEqual(string.Empty, _hud.StateText);

            Assert.AreEqual(100f, combat.ServerApplyDamage(500f), 0.0001f);
            yield return null;
            yield return null;
            Assert.AreEqual(CombatRules.DownedText, _hud.StateText, "Downed text wins over everything else.");
            Assert.AreEqual("HP: 0/100", _hud.HpText);
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupBody(host, 8UL));
            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerReviveCarriedBody(8UL));
            yield return null;
            yield return null;
            Assert.AreEqual(string.Empty, _hud.StateText);
            Assert.AreEqual("HP: 50/100", _hud.HpText);
        }

        [UnityTest]
        public IEnumerator Hud_ShowsMonsterTargetHp_WhenLookingAtMonster()
        {
            yield return StartHost(true);
            ulong host = _manager.LocalClientId;
            yield return EnterNight();
            yield return WaitUntil(() => _runView.IsBuilt && _director.MonsterCount == 25, 5f);
            yield return null;
            yield return null;
            Assert.AreEqual("HP: 100/100", _hud.HpText);

            MonsterAgent slime = null;
            for (int i = 0; i < _director.MonsterCount; i++)
            {
                MonsterAgent m = _director.GetMonster(i);
                if (m != null && m.Floor == 1 && m.Kind == MonsterKind.ManaSlime && m.IsAlive)
                {
                    slime = m;
                    break;
                }
            }

            Assert.IsNotNull(slime);
            Vector3 dir = slime.transform.position - _player.transform.position;
            dir.y = 0f;
            dir.Normalize();
            Vector3 spot = slime.transform.position - dir * 2.5f;
            spot.y = 0.05f;
            _player.transform.position = spot;
            _player.transform.rotation = Quaternion.LookRotation(dir);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreEqual("Mana Slime Lv 2: HP 12/12", _hud.StateText);

            Assert.AreEqual(AttackResult.Ok, _director.ServerMeleeAttack(host, dir));
            yield return null;
            Assert.AreEqual("Mana Slime Lv 2: HP 6/12", _hud.StateText);

            _player.transform.rotation = Quaternion.LookRotation(-dir);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.AreEqual(string.Empty, _hud.StateText);
        }
    }
}
