using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Owns the lifecycle of the networked DungeonManager: spawns the prefab on the server when
    /// hosting starts, finds the replicated manager on clients, and binds the presentation HUD to
    /// it. Unbinds when the manager despawns.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class DungeonBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private GameObject dungeonPrefab;
        [SerializeField] private DungeonHud hud;
        [SerializeField] private DungeonRunView runView;

        private DungeonManager _activeDungeon;
        private bool _bound;

        public DungeonManager ActiveDungeon => _activeDungeon;

        public DungeonHud Hud => hud;

        public DungeonRunView RunView => runView;

        public void Configure(GameObject prefab, DungeonHud hudTarget, DungeonRunView runViewTarget = null)
        {
            dungeonPrefab = prefab;
            hud = hudTarget;
            runView = runViewTarget;
        }

        private void Awake()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<NetworkManager>();
            }
        }

        private void OnEnable()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<NetworkManager>();
            }

            if (networkManager != null)
            {
                networkManager.OnServerStarted += HandleServerStarted;
            }
        }

        private void OnDisable()
        {
            if (networkManager != null)
            {
                networkManager.OnServerStarted -= HandleServerStarted;
            }

            Unbind();
        }

        private void HandleServerStarted()
        {
            SpawnDungeon();
        }

        public DungeonManager SpawnDungeon()
        {
            if (_activeDungeon != null)
            {
                return _activeDungeon;
            }

            if (dungeonPrefab == null || networkManager == null)
            {
                return null;
            }

            NetworkObject prefabNetworkObject = dungeonPrefab.GetComponent<NetworkObject>();
            if (prefabNetworkObject == null)
            {
                return null;
            }

            // Spawn through our own manager so the object is owned by the manager that started
            // hosting even if another NetworkManager exists in the process.
            NetworkObject spawned = networkManager.SpawnManager.InstantiateAndSpawn(
                prefabNetworkObject, ownerClientId: NetworkManager.ServerClientId, destroyWithScene: true);
            if (spawned == null)
            {
                return null;
            }

            spawned.name = "DungeonManager";
            DungeonManager dungeon = spawned.GetComponent<DungeonManager>();
            if (dungeon == null)
            {
                return null;
            }

            SetActiveDungeon(dungeon);
            return dungeon;
        }

        private void Update()
        {
            if (_activeDungeon != null && _activeDungeon.IsSpawned && _activeDungeon.NetworkManager == networkManager)
            {
                return;
            }

            DungeonManager found = null;
            if (networkManager != null)
            {
                foreach (DungeonManager candidate in FindObjectsByType<DungeonManager>(FindObjectsSortMode.None))
                {
                    if (candidate.IsSpawned && candidate.NetworkManager == networkManager)
                    {
                        found = candidate;
                        break;
                    }
                }
            }

            if (found != null)
            {
                SetActiveDungeon(found);
                return;
            }

            if (_bound)
            {
                Unbind();
            }
        }

        private void SetActiveDungeon(DungeonManager dungeon)
        {
            _activeDungeon = dungeon;
            _bound = true;
            if (hud != null)
            {
                hud.Bind(dungeon);
            }

            if (runView != null)
            {
                runView.Bind(dungeon);
            }
        }

        private void Unbind()
        {
            _activeDungeon = null;
            if (!_bound)
            {
                return;
            }

            _bound = false;
            if (hud != null)
            {
                hud.Unbind();
            }

            if (runView != null)
            {
                runView.Bind(null);
            }
        }
    }
}
