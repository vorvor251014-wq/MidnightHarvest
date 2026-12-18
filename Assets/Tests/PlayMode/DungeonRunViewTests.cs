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
    public class DungeonRunViewTests
    {
        private const ushort TestPort = 47921;
        private const int TestSeed = 555;
        private static readonly DungeonSides[] AllSides = { DungeonSides.North, DungeonSides.East, DungeonSides.South, DungeonSides.West };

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
        public IEnumerator View_BuildsFiveFloors_MatchingLayout_AndCleansUpOnRunEnd()
        {
            yield return StartHost();
            Assert.IsFalse(_runView.IsBuilt);
            Assert.IsTrue(_dungeon.ServerStartRun(1, TestSeed));
            yield return WaitUntil(() => _runView.IsBuilt && _runView.BuiltSeed == TestSeed && _runView.BuiltDay == 1, 3f);

            GameObject root = GameObject.Find("DungeonRun");
            Assert.IsNotNull(root);
            Assert.AreSame(root, _runView.Root);
            for (int floor = 1; floor <= 5; floor++)
            {
                Transform floorRoot = root.transform.Find("Floor_" + floor);
                Assert.IsNotNull(floorRoot, "Floor_" + floor + " missing.");
                DungeonFloorLayout layout = DungeonGenerator.GenerateFloor(TestSeed, floor);
                Assert.AreEqual(layout.CellCount, floorRoot.childCount, "Floor " + floor + " room count.");
                for (int i = 0; i < layout.CellCount; i++)
                {
                    DungeonCell cell = layout.GetCell(i);
                    Transform room = floorRoot.GetChild(i);
                    Assert.AreEqual("Cell_" + cell.X + "_" + cell.Y, room.name);
                    Vector3 expectedPos = DungeonRules.CellCenter(floor, cell.X, cell.Y);
                    Assert.AreEqual(expectedPos.x, room.position.x, 0.001f);
                    Assert.AreEqual(expectedPos.z, room.position.z, 0.001f);
                    DungeonRoomView view = room.GetComponent<DungeonRoomView>();
                    Assert.IsNotNull(view, "Rooms need DungeonRoomView.");
                    Assert.AreEqual(cell.OpenSides, view.OpenSides);
                    for (int s = 0; s < AllSides.Length; s++)
                    {
                        DungeonSides side = AllSides[s];
                        bool open = (cell.OpenSides & side) != 0;
                        Assert.AreEqual(!open, view.IsWallActive(side), room.name + " wall " + side);
                        bool expectFrame = open && (side == DungeonSides.North || side == DungeonSides.East);
                        Assert.AreEqual(expectFrame, view.IsFrameActive(side), room.name + " frame " + side);
                    }
                }
                if (floor == 5)
                {
                    Transform finale = floorRoot.GetChild(0);
                    Assert.IsNotNull(finale.GetComponentInChildren<DungeonFinaleAltarView>(), "Floor 5 must be the handmade finale room.");
                    Assert.IsNull(finale.GetComponentInChildren<DungeonExitView>());
                    Assert.IsNotNull(finale.GetComponentInChildren<DungeonStairsView>(), "Finale room needs a way back up.");
                }
            }

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerExtract(_manager.LocalClientId));
            yield return null;
            yield return null;
            Assert.IsFalse(_dungeon.IsActive);
            Assert.IsFalse(_runView.IsBuilt);
            Assert.IsNull(GameObject.Find("DungeonRun"), "RunView must destroy the DungeonRun root when the run ends.");
            Assert.IsNull(_runView.Root);
        }

        [UnityTest]
        public IEnumerator View_SpawnsRelics_HidesTakenOnes_AndProvidesMonsterSpawnPoints()
        {
            yield return StartHost();
            Assert.IsTrue(_dungeon.ServerStartRun(1, TestSeed));
            yield return WaitUntil(() => _runView.IsBuilt && _runView.RelicViewCount == _dungeon.RelicCount, 3f);
            Assert.AreEqual(_dungeon.RelicCount, _runView.RelicViewCount);
            Assert.AreEqual(_dungeon.RelicCount, UnityEngine.Object.FindObjectsByType<DungeonRelicView>(FindObjectsSortMode.None).Length);

            DungeonRelicEntry target = default(DungeonRelicEntry);
            bool found = false;
            for (int i = 0; i < _dungeon.RelicCount; i++)
            {
                DungeonRelicEntry entry = _dungeon.GetRelic(i);
                if (entry.Floor == 1 && !entry.Taken) { target = entry; found = true; break; }
            }
            Assert.IsTrue(found);
            Assert.IsTrue(_runView.TryGetRelicView(target.RelicId, out DungeonRelicView targetView));
            Assert.IsNotNull(targetView);
            Assert.IsTrue(targetView.gameObject.activeSelf);
            Assert.AreEqual(target.RelicId, targetView.RelicId);
            Assert.AreEqual(1, targetView.Floor);
            Vector3 expectedPos = DungeonRules.RelicWorldPosition(DungeonGenerator.GenerateFloor(TestSeed, 1), target.CellIndex, target.Slot);
            Assert.AreEqual(expectedPos.x, targetView.transform.position.x, 0.01f);
            Assert.AreEqual(expectedPos.y, targetView.transform.position.y, 0.01f);
            Assert.AreEqual(expectedPos.z, targetView.transform.position.z, 0.01f);
            Assert.IsNotNull(targetView.GetComponent<Collider>(), "Relic pickups need a collider for the raycast.");

            Assert.AreEqual(DungeonActionResult.Ok, _dungeon.ServerPickupRelic(target.RelicId, _manager.LocalClientId));
            yield return null;
            yield return null;
            Assert.IsTrue(_runView.TryGetRelicView(target.RelicId, out DungeonRelicView takenView));
            Assert.IsFalse(takenView.gameObject.activeSelf, "Taken relics hide on every peer.");
            Assert.AreEqual(_dungeon.RelicCount, _runView.RelicViewCount, "Hidden relic views stay pooled.");

            DungeonFloorLayout floor1 = DungeonGenerator.GenerateFloor(TestSeed, 1);
            List<Vector3> points = _runView.GetMonsterSpawnPoints(1);
            Assert.AreEqual(floor1.CellCount * DungeonRules.MonsterSpawnMarkerCount, points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                Assert.That(points[i].x, Is.InRange(DungeonRules.OriginX - 6f, DungeonRules.OriginX + 2f * DungeonRules.RoomSize + 6f));
                Assert.That(points[i].z, Is.InRange(-6f, 2f * DungeonRules.RoomSize + 6f));
                Assert.AreEqual(0f, points[i].y, 0.01f);
            }
            Assert.AreEqual(DungeonRules.MonsterSpawnMarkerCount, _runView.GetMonsterSpawnPoints(5).Count);
            Assert.AreEqual(0, _runView.GetMonsterSpawnPoints(0).Count);
            Assert.AreEqual(0, _runView.GetMonsterSpawnPoints(9).Count);
        }

        [Test]
        public void RoomPrefabs_ContainRequiredMarkersAndComponents()
        {
            for (int k = 0; k <= (int)DungeonRoomKind.Finale; k++)
            {
                DungeonRoomKind kind = (DungeonRoomKind)k;
                string path = DungeonRules.RoomsResourceFolder + "/" + DungeonRules.PrefabNameFor(kind);
                GameObject prefab = Resources.Load<GameObject>(path);
                Assert.IsNotNull(prefab, "Missing room prefab Resources/" + path);
                GameObject room = UnityEngine.Object.Instantiate(prefab);
                DungeonRoomView view = room.GetComponent<DungeonRoomView>();
                Assert.IsNotNull(view, prefab.name + " needs DungeonRoomView.");
                for (int s = 0; s < AllSides.Length; s++)
                {
                    Assert.IsTrue(view.IsWallActive(AllSides[s]), prefab.name + " prefab should ship with closed walls (" + AllSides[s] + ").");
                    Assert.IsFalse(view.IsFrameActive(AllSides[s]), prefab.name + " prefab should ship with hidden frames (" + AllSides[s] + ").");
                }
                view.ApplyOpenSides(DungeonSides.North | DungeonSides.South);
                Assert.IsFalse(view.IsWallActive(DungeonSides.North));
                Assert.IsTrue(view.IsFrameActive(DungeonSides.North));
                Assert.IsFalse(view.IsWallActive(DungeonSides.South));
                Assert.IsFalse(view.IsFrameActive(DungeonSides.South), "South open sides hide the wall only (neighbour renders the frame).");
                Assert.IsTrue(view.IsWallActive(DungeonSides.East));
                Assert.IsTrue(view.IsWallActive(DungeonSides.West));
                Assert.IsFalse(view.IsFrameActive(DungeonSides.East));

                Transform markers = room.transform.Find("Markers");
                Assert.IsNotNull(markers, prefab.name + " needs Markers.");
                for (int i = 0; i < DungeonRules.MonsterSpawnMarkerCount; i++)
                {
                    Assert.IsNotNull(markers.Find("MonsterSpawn_" + i), prefab.name + " missing MonsterSpawn_" + i);
                }
                for (int i = 0; i < DungeonRules.RelicSpotCount; i++)
                {
                    Transform spot = markers.Find("RelicSpot_" + i);
                    Assert.IsNotNull(spot, prefab.name + " missing RelicSpot_" + i);
                    Vector3 expected = DungeonRules.RelicSpotLocal(i);
                    Assert.AreEqual(expected.x, spot.localPosition.x, 0.001f);
                    Assert.AreEqual(expected.y, spot.localPosition.y, 0.001f);
                    Assert.AreEqual(expected.z, spot.localPosition.z, 0.001f);
                }
                UnityEngine.Object.DestroyImmediate(room);
            }

            // Room_Entrance: spawn, exit and six vendor stations.
            GameObject entrancePrefab = Resources.Load<GameObject>(DungeonRules.RoomsResourceFolder + "/Room_Entrance");
            GameObject entrance = UnityEngine.Object.Instantiate(entrancePrefab);
            Transform spawn = entrance.transform.Find("SpawnPoint");
            Assert.IsNotNull(spawn, "Room_Entrance needs SpawnPoint.");
            Assert.AreEqual(DungeonRules.SpawnLocal, spawn.localPosition);
            Transform exit = entrance.transform.Find("Exit");
            Assert.IsNotNull(exit, "Room_Entrance needs Exit.");
            Assert.IsNotNull(exit.GetComponent<DungeonExitView>());
            Assert.IsNotNull(exit.GetComponent<BoxCollider>());
            Transform sell = entrance.transform.Find("Vendors/Station_SellRelics");
            Assert.IsNotNull(sell, "Room_Entrance needs Vendors/Station_SellRelics.");
            DungeonVendorStationView sellView = sell.GetComponent<DungeonVendorStationView>();
            Assert.IsNotNull(sellView);
            Assert.AreEqual(DungeonVendorKind.SellRelics, sellView.Kind);
            Assert.IsNotNull(sell.GetComponent<BoxCollider>());
            string[] shopNames = { "Station_ManaPotion", "Station_WaterSprayer", "Station_StormStaff", "Station_ManaRootRing", "Station_BagUpgrade" };
            ShopOfferKind[] shopKinds = { ShopOfferKind.ManaPotion, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.Gear, ShopOfferKind.BagUpgrade };
            string[] shopIds = { "", "water_sprayer", "storm_staff", "mana_root_ring", "" };
            for (int i = 0; i < shopNames.Length; i++)
            {
                Transform station = entrance.transform.Find("Vendors/" + shopNames[i]);
                Assert.IsNotNull(station, "Room_Entrance missing Vendors/" + shopNames[i]);
                DungeonVendorStationView vendor = station.GetComponent<DungeonVendorStationView>();
                Assert.IsNotNull(vendor);
                Assert.AreEqual(DungeonVendorKind.Shop, vendor.Kind);
                Assert.AreEqual(shopKinds[i], vendor.OfferKind);
                Assert.AreEqual(shopIds[i], vendor.ItemId);
                Assert.IsNotNull(station.GetComponent<BoxCollider>());
            }
            UnityEngine.Object.DestroyImmediate(entrance);

            // Room_Start: arrival + stairs up.
            GameObject startPrefab = Resources.Load<GameObject>(DungeonRules.RoomsResourceFolder + "/Room_Start");
            GameObject startRoom = UnityEngine.Object.Instantiate(startPrefab);
            Assert.IsNotNull(startRoom.transform.Find("SpawnPoint"));
            Transform stairsUp = startRoom.transform.Find("StairsUp");
            Assert.IsNotNull(stairsUp, "Room_Start needs StairsUp.");
            Assert.AreEqual(DungeonStairsDirection.Up, stairsUp.GetComponent<DungeonStairsView>().Direction);
            Assert.IsNotNull(stairsUp.GetComponent<BoxCollider>());
            for (int c = 0; c < startRoom.transform.childCount; c++)
            {
                Transform child = startRoom.transform.GetChild(c);
                if (!child.name.StartsWith("Pillar_")) continue;
                float dx = Mathf.Abs(child.localPosition.x - stairsUp.localPosition.x);
                float dz = Mathf.Abs(child.localPosition.z - stairsUp.localPosition.z);
                Assert.IsTrue(dx > 0.9f || dz > 0.9f, "StairsUp pad must not be buried inside " + child.name + ".");
            }
            UnityEngine.Object.DestroyImmediate(startRoom);

            // Room_Stairs: stairs down.
            GameObject stairsPrefab = Resources.Load<GameObject>(DungeonRules.RoomsResourceFolder + "/Room_Stairs");
            GameObject stairsRoom = UnityEngine.Object.Instantiate(stairsPrefab);
            Transform stairsDown = stairsRoom.transform.Find("StairsDown");
            Assert.IsNotNull(stairsDown, "Room_Stairs needs StairsDown.");
            Assert.AreEqual(DungeonStairsDirection.Down, stairsDown.GetComponent<DungeonStairsView>().Direction);
            Assert.IsNotNull(stairsDown.GetComponent<BoxCollider>());
            UnityEngine.Object.DestroyImmediate(stairsRoom);

            // Room_Finale: handmade altar + way back up.
            GameObject finalePrefab = Resources.Load<GameObject>(DungeonRules.RoomsResourceFolder + "/Room_Finale");
            GameObject finaleRoom = UnityEngine.Object.Instantiate(finalePrefab);
            Assert.IsNotNull(finaleRoom.transform.Find("SpawnPoint"));
            Transform altar = finaleRoom.transform.Find("Altar");
            Assert.IsNotNull(altar, "Room_Finale needs Altar.");
            Assert.IsNotNull(altar.GetComponent<DungeonFinaleAltarView>());
            Assert.IsNotNull(altar.GetComponent<BoxCollider>());
            Transform finaleUp = finaleRoom.transform.Find("StairsUp");
            Assert.IsNotNull(finaleUp, "Room_Finale needs StairsUp.");
            Assert.AreEqual(DungeonStairsDirection.Up, finaleUp.GetComponent<DungeonStairsView>().Direction);
            UnityEngine.Object.DestroyImmediate(finaleRoom);

            // RelicPickup prefab.
            GameObject relicPrefab = Resources.Load<GameObject>(DungeonRules.RoomsResourceFolder + "/" + DungeonRules.RelicPrefabName);
            Assert.IsNotNull(relicPrefab, "Missing RelicPickup prefab.");
            GameObject relic = UnityEngine.Object.Instantiate(relicPrefab);
            Assert.IsNotNull(relic.GetComponent<DungeonRelicView>());
            Assert.IsNotNull(relic.GetComponent<Collider>());
            UnityEngine.Object.DestroyImmediate(relic);
        }
    }
}
