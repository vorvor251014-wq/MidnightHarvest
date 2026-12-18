using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Owns the lifecycle of the networked FarmManager: spawns the prefab on the server when
    /// hosting starts, finds the replicated farm on clients, and binds the presentation
    /// components (plot views, HUD) to it. Unbinds when the farm despawns.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class FarmBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private GameObject farmPrefab;
        [SerializeField] private FarmHud hud;
        [SerializeField] private FarmPlotView[] views = new FarmPlotView[0];
        [SerializeField] private FarmFieldCoverView[] fieldCovers = new FarmFieldCoverView[0];

        private FarmManager _activeFarm;
        private bool _bound;

        public FarmManager ActiveFarm => _activeFarm;

        public FarmHud Hud => hud;

        public FarmPlotView[] Views => views;

        public FarmFieldCoverView[] FieldCovers => fieldCovers;

        public void Configure(GameObject prefab, FarmHud hudTarget, FarmPlotView[] viewTargets)
        {
            farmPrefab = prefab;
            hud = hudTarget;
            views = viewTargets ?? new FarmPlotView[0];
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
            SpawnFarm();
        }

        public FarmManager SpawnFarm()
        {
            if (_activeFarm != null)
            {
                return _activeFarm;
            }

            if (farmPrefab == null || networkManager == null)
            {
                return null;
            }

            NetworkObject prefabNetworkObject = farmPrefab.GetComponent<NetworkObject>();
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

            spawned.name = "FarmManager";
            FarmManager farm = spawned.GetComponent<FarmManager>();
            if (farm == null)
            {
                return null;
            }

            SetActiveFarm(farm);
            return farm;
        }

        private void Update()
        {
            if (_activeFarm != null && _activeFarm.IsSpawned && _activeFarm.NetworkManager == networkManager)
            {
                return;
            }

            FarmManager found = null;
            if (networkManager != null)
            {
                foreach (FarmManager candidate in FindObjectsByType<FarmManager>(FindObjectsSortMode.None))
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
                SetActiveFarm(found);
                return;
            }

            if (_bound)
            {
                Unbind();
            }
        }

        private void SetActiveFarm(FarmManager farm)
        {
            _activeFarm = farm;
            _bound = true;
            if (hud != null)
            {
                hud.Bind(farm);
            }

            if (views == null)
            {
                return;
            }

            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null)
                {
                    views[i].Bind(farm);
                }
            }

            if (fieldCovers != null)
            {
                for (int i = 0; i < fieldCovers.Length; i++)
                {
                    if (fieldCovers[i] != null)
                    {
                        fieldCovers[i].Bind(farm);
                    }
                }
            }
        }

        private void Unbind()
        {
            _activeFarm = null;
            if (!_bound)
            {
                return;
            }

            _bound = false;
            if (hud != null)
            {
                hud.Unbind();
            }

            if (views == null)
            {
                return;
            }

            for (int i = 0; i < views.Length; i++)
            {
                if (views[i] != null)
                {
                    views[i].Unbind();
                }
            }

            if (fieldCovers != null)
            {
                for (int i = 0; i < fieldCovers.Length; i++)
                {
                    if (fieldCovers[i] != null)
                    {
                        fieldCovers[i].Unbind();
                    }
                }
            }
        }
    }
}
