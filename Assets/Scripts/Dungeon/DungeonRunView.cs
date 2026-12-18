using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Local presenter that builds the five-floor greybox dungeon from the active DungeonManager
    /// (Plan 6). Every peer derives the same rooms from the replicated RunSeed and loads room
    /// prefabs from Resources/Dungeon/Rooms. Relic pickup views are spawned/hidden from the
    /// replicated relic list; the whole root is destroyed when the run ends or the manager despawns.
    /// </summary>
    public sealed class DungeonRunView : MonoBehaviour
    {
        private readonly Dictionary<ushort, DungeonRelicView> _relicViews = new Dictionary<ushort, DungeonRelicView>();
        private readonly Dictionary<ushort, DungeonPartView> _partViews = new Dictionary<ushort, DungeonPartView>();
        private DungeonRunLayout _runLayout;
        private GameObject _root;
        private GameObject _relicPrefab;
        private GameObject _partPrefab;
        private DungeonManager _manager;

        public bool IsBuilt { get; private set; }

        public int BuiltDay { get; private set; }

        public int BuiltSeed { get; private set; }

        public GameObject Root => _root;

        public int RelicViewCount => _relicViews.Count;

        public int PartViewCount => _partViews.Count;

        public DungeonManager BoundManager => _manager;

        /// <summary>
        /// Binds this presenter to the active DungeonManager (called by DungeonBootstrap when the
        /// networked manager spawns/despawns, or directly by tests). The view only reacts to its
        /// bound manager so stray views from another scene/session never build a second dungeon.
        /// </summary>
        public void Bind(DungeonManager manager)
        {
            if (_manager == manager)
            {
                return;
            }

            if (IsBuilt)
            {
                Clear();
            }

            _manager = manager;
            if (_manager != null && _manager.IsSpawned && _manager.IsActive)
            {
                BuildFor(_manager);
            }
        }

        private void Update()
        {
            if (_manager == null)
            {
                if (IsBuilt)
                {
                    Clear();
                }

                return;
            }

            if (!_manager.IsSpawned)
            {
                Clear();
                _manager = null;
                return;
            }

            if (!_manager.IsActive)
            {
                if (IsBuilt)
                {
                    Clear();
                }

                return;
            }

            if (!IsBuilt || BuiltSeed != _manager.RunSeed || BuiltDay != _manager.RunDay)
            {
                BuildFor(_manager);
            }
            else
            {
                SyncRelicViews(_manager);
                SyncPartViews(_manager);
            }

            SyncRelicVisibility(_manager);
            SyncPartVisibility(_manager);
        }

        public void BuildFor(DungeonManager manager)
        {
            Clear();
            if (manager == null)
            {
                return;
            }

            _runLayout = DungeonGenerator.GenerateRun(manager.RunSeed);
            _root = new GameObject("DungeonRun");
            for (int floor = 1; floor <= DungeonRules.FloorCount; floor++)
            {
                DungeonFloorLayout layout = _runLayout.GetFloor(floor);
                var floorGo = new GameObject("Floor_" + floor);
                floorGo.transform.SetParent(_root.transform, false);
                for (int i = 0; i < layout.CellCount; i++)
                {
                    DungeonCell cell = layout.GetCell(i);
                    string path = DungeonRules.RoomsResourceFolder + "/" + DungeonRules.PrefabNameFor(cell.Kind);
                    GameObject prefab = Resources.Load<GameObject>(path);
                    if (prefab == null)
                    {
                        Debug.LogError("[DungeonRunView] Missing room prefab Resources/" + path);
                        continue;
                    }

                    GameObject room = Instantiate(prefab, DungeonRules.CellCenter(floor, cell.X, cell.Y), Quaternion.identity, floorGo.transform);
                    room.name = "Cell_" + cell.X + "_" + cell.Y;
                    DungeonRoomView view = room.GetComponent<DungeonRoomView>();
                    if (view != null)
                    {
                        view.ApplyOpenSides(cell.OpenSides);
                    }
                }
            }

            BuiltDay = manager.RunDay;
            BuiltSeed = manager.RunSeed;
            IsBuilt = true;
            SyncRelicViews(manager);
            SyncPartViews(manager);
        }

        public void Clear()
        {
            if (_root != null)
            {
                Destroy(_root);
            }

            _root = null;
            _relicViews.Clear();
            _partViews.Clear();
            _partPrefab = null;
            _runLayout = null;
            IsBuilt = false;
            BuiltDay = 0;
            BuiltSeed = 0;
        }

        public bool TryGetRelicView(ushort relicId, out DungeonRelicView view)
        {
            if (_relicViews.TryGetValue(relicId, out view) && view != null)
            {
                return true;
            }

            view = null;
            return false;
        }

        public bool TryGetPartView(ushort dropId, out DungeonPartView view)
        {
            if (_partViews.TryGetValue(dropId, out view) && view != null)
            {
                return true;
            }

            view = null;
            return false;
        }

        public List<Vector3> GetMonsterSpawnPoints(int floor)
        {
            var points = new List<Vector3>();
            if (_root == null)
            {
                return points;
            }

            Transform floorRoot = _root.transform.Find("Floor_" + floor);
            if (floorRoot == null)
            {
                return points;
            }

            for (int c = 0; c < floorRoot.childCount; c++)
            {
                Transform room = floorRoot.GetChild(c);
                Transform markers = room.Find("Markers");
                if (markers == null)
                {
                    continue;
                }

                for (int i = 0; i < DungeonRules.MonsterSpawnMarkerCount; i++)
                {
                    Transform marker = markers.Find("MonsterSpawn_" + i);
                    if (marker != null)
                    {
                        points.Add(marker.position);
                    }
                }
            }

            return points;
        }

        private void SyncRelicViews(DungeonManager manager)
        {
            if (_runLayout == null || _root == null)
            {
                return;
            }

            for (int i = 0; i < manager.RelicCount; i++)
            {
                DungeonRelicEntry entry = manager.GetRelic(i);
                if (_relicViews.ContainsKey(entry.RelicId))
                {
                    continue;
                }

                if (_relicPrefab == null)
                {
                    _relicPrefab = Resources.Load<GameObject>(DungeonRules.RoomsResourceFolder + "/" + DungeonRules.RelicPrefabName);
                }

                if (_relicPrefab == null)
                {
                    Debug.LogError("[DungeonRunView] Missing relic prefab Resources/" + DungeonRules.RoomsResourceFolder + "/" + DungeonRules.RelicPrefabName);
                    return;
                }

                // Relic pickups live directly under the run root so each Floor_n holds only its rooms.
                Vector3 position = DungeonRules.RelicWorldPosition(_runLayout.GetFloor(entry.Floor), entry.CellIndex, entry.Slot);
                GameObject go = Instantiate(_relicPrefab, position, Quaternion.identity, _root.transform);
                go.name = "Relic_" + entry.RelicId;
                DungeonRelicView view = go.GetComponent<DungeonRelicView>();
                if (view == null)
                {
                    Destroy(go);
                    continue;
                }

                view.Configure(entry.RelicId, entry.Floor);
                _relicViews[entry.RelicId] = view;
            }
        }

        private void SyncRelicVisibility(DungeonManager manager)
        {
            foreach (KeyValuePair<ushort, DungeonRelicView> pair in _relicViews)
            {
                DungeonRelicView view = pair.Value;
                if (view == null)
                {
                    continue;
                }

                bool taken = manager.IsRelicTaken(pair.Key);
                if (view.gameObject.activeSelf == taken)
                {
                    view.gameObject.SetActive(!taken);
                }
            }
        }

        private void SyncPartViews(DungeonManager manager)
        {
            if (_root == null)
            {
                return;
            }

            for (int i = 0; i < manager.PartCount; i++)
            {
                DungeonPartEntry entry = manager.GetPart(i);
                if (_partViews.ContainsKey(entry.DropId))
                {
                    continue;
                }

                if (_partPrefab == null)
                {
                    _partPrefab = Resources.Load<GameObject>(MonsterRules.PartPickupPrefabPath);
                }

                if (_partPrefab == null)
                {
                    Debug.LogError("[DungeonRunView] Missing part pickup prefab Resources/" + MonsterRules.PartPickupPrefabPath);
                    return;
                }

                GameObject go = Instantiate(_partPrefab, entry.Position, Quaternion.identity, _root.transform);
                go.name = "PartDrop_" + entry.DropId;
                DungeonPartView view = go.GetComponent<DungeonPartView>();
                if (view == null)
                {
                    Destroy(go);
                    continue;
                }

                view.Configure(entry.DropId, entry.PartKind, entry.Count);
                _partViews[entry.DropId] = view;
            }
        }

        private void SyncPartVisibility(DungeonManager manager)
        {
            foreach (KeyValuePair<ushort, DungeonPartView> pair in _partViews)
            {
                DungeonPartView view = pair.Value;
                if (view == null)
                {
                    continue;
                }

                bool taken = manager.IsPartTaken(pair.Key);
                if (view.gameObject.activeSelf == taken)
                {
                    view.gameObject.SetActive(!taken);
                }
            }
        }
    }
}
