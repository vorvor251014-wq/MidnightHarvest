using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

namespace ChromaDemo.Tests
{
    public class CombatRunViewTests
    {
        private const ushort TestPort = 47948;
        private const int TestSeed = 777;
        private GameObject _managerGo;
        private GameObject _economyGo;
        private GameObject _dungeonGo;
        private GameObject _floorGo;
        private GameObject _viewGo;
        private NetworkManager _manager;
        private EconomyManager _economy;
        private DungeonManager _dungeon;
        private DungeonRunView _runView;

        private static IEnumerator WaitUntil(Func<bool> condition, float timeoutSeconds = 5f)
        {
            float deadline = Time.realtimeSinceStartup + timeoutSeconds;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.IsTrue(condition(), "Condition not met within " + timeoutSeconds + "s.");
        }

        private IEnumerator StartHost()
        {
            GameObject playerPrefab = Resources.Load<GameObject>("Network/NetworkPlayer");
            GameObject economyPrefab = Resources.Load<GameObject>("Network/EconomyManager");
            GameObject dungeonPrefab = Resources.Load<GameObject>("Network/DungeonManager");
            Assert.IsNotNull(playerPrefab, "Missing Resources/Network/NetworkPlayer.prefab");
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
            _manager.AddNetworkPrefab(economyPrefab);
            _manager.AddNetworkPrefab(dungeonPrefab);
            transport.SetConnectionData("127.0.0.1", TestPort, "0.0.0.0");
            _manager.SetSingleton();
            Assert.IsTrue(_manager.StartHost());

            _economyGo = UnityEngine.Object.Instantiate(economyPrefab);
            _economy = _economyGo.GetComponent<EconomyManager>();
            _economyGo.GetComponent<NetworkObject>().Spawn(true);

            _dungeonGo = UnityEngine.Object.Instantiate(dungeonPrefab);
            _dungeon = _dungeonGo.GetComponent<DungeonManager>();
            _dungeonGo.GetComponent<NetworkObject>().Spawn(true);

            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<NetworkPlayer>() != null && _dungeon.IsSpawned, 5f);

            _viewGo = new GameObject("DungeonRunView");
            _runView = _viewGo.AddComponent<DungeonRunView>();
            _runView.Bind(_dungeon);
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator CleanupAfterTest()
        {
            if (_runView != null) _runView.Clear();
            if (_manager != null && _manager.IsListening) _manager.Shutdown();
            if (_economyGo != null) UnityEngine.Object.Destroy(_economyGo);
            if (_dungeonGo != null) UnityEngine.Object.Destroy(_dungeonGo);
            if (_managerGo != null) UnityEngine.Object.Destroy(_managerGo);
            if (_floorGo != null) UnityEngine.Object.Destroy(_floorGo);
            if (_viewGo != null) UnityEngine.Object.Destroy(_viewGo);
            yield return null;
            yield return null;
            foreach (DungeonManager leftover in UnityEngine.Object.FindObjectsByType<DungeonManager>(FindObjectsSortMode.None)) UnityEngine.Object.Destroy(leftover.gameObject);
            EconomyManager leftoverEconomy = UnityEngine.Object.FindFirstObjectByType<EconomyManager>();
            if (leftoverEconomy != null) UnityEngine.Object.Destroy(leftoverEconomy.gameObject);
            GameObject leftoverRoot = GameObject.Find("DungeonRun");
            if (leftoverRoot != null) UnityEngine.Object.Destroy(leftoverRoot);
            yield return null;
        }

        [UnityTest]
        public IEnumerator View_SpawnsPartViewsForDrops_HidesTaken_AndClears()
        {
            yield return StartHost();
            Assert.IsTrue(_dungeon.ServerStartRun(1, TestSeed));
            yield return WaitUntil(() => _runView.IsBuilt && _runView.BuiltSeed == TestSeed, 3f);
            Assert.AreEqual(0, _runView.PartViewCount);

            int dropId = _dungeon.ServerAddPartDrop(MonsterPartKind.WaterCrabShell, 2, 1, new Vector3(301f, 0.3f, 2f));
            Assert.AreEqual(0, dropId);
            yield return null;
            Assert.AreEqual(1, _runView.PartViewCount);
            Assert.IsTrue(_runView.TryGetPartView((ushort)dropId, out DungeonPartView view));
            Assert.AreEqual((ushort)dropId, view.DropId);
            Assert.AreEqual(MonsterPartKind.WaterCrabShell, view.PartKind);
            Assert.AreEqual(2, view.Count);
            Assert.AreEqual("PartDrop_0", view.gameObject.name);
            GameObject root = GameObject.Find("DungeonRun");
            Assert.IsNotNull(root);
            Assert.AreSame(root.transform, view.transform.parent);
            Assert.IsTrue(view.gameObject.activeSelf);

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupPart((ushort)dropId, _manager.LocalClientId));
            yield return null;
            Assert.IsFalse(view.gameObject.activeSelf);
            Assert.AreEqual(1, _runView.PartViewCount, "Hidden views stay pooled.");

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(_manager.LocalClientId));
            yield return null;
            yield return null;
            Assert.IsFalse(_runView.IsBuilt);
            Assert.AreEqual(0, _runView.PartViewCount);
            Assert.IsNull(GameObject.Find("PartDrop_0"));
            Assert.IsFalse(_runView.TryGetPartView((ushort)dropId, out _));
        }

        [UnityTest]
        public IEnumerator View_MonsterSpawnPoints_Order_IsCellThenSlot()
        {
            yield return StartHost();
            Assert.IsTrue(_dungeon.ServerStartRun(1, TestSeed));
            yield return WaitUntil(() => _runView.IsBuilt && _runView.BuiltSeed == TestSeed, 3f);
            Vector3[] locals =
            {
                new Vector3(-2f, 0f, 2f), new Vector3(2f, 0f, 0f), new Vector3(0f, 0f, -2f),
            };
            for (int floor = 1; floor <= 5; floor++)
            {
                DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(TestSeed, floor);
                List<Vector3> points = _runView.GetMonsterSpawnPoints(floor);
                Assert.AreEqual(layout.CellCount * DungeonRules.MonsterSpawnMarkerCount, points.Count, "floor " + floor);
                for (int cellIndex = 0; cellIndex < layout.CellCount; cellIndex++)
                {
                    DungeonCell cell = layout.GetCell(cellIndex);
                    Vector3 center = DungeonRules.CellCenter(floor, cell.X, cell.Y);
                    for (int slot = 0; slot < DungeonRules.MonsterSpawnMarkerCount; slot++)
                    {
                        Vector3 expected = center + locals[slot];
                        Vector3 actual = points[cellIndex * DungeonRules.MonsterSpawnMarkerCount + slot];
                        Assert.AreEqual(expected.x, actual.x, 0.05f, "floor " + floor + " cell " + cellIndex + " slot " + slot);
                        Assert.AreEqual(expected.z, actual.z, 0.05f, "floor " + floor + " cell " + cellIndex + " slot " + slot);
                        Assert.AreEqual(expected.y, actual.y, 0.05f, "floor " + floor + " cell " + cellIndex + " slot " + slot);
                    }
                }
            }
        }
    }
}
