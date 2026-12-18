using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Owns the lifecycle of the networked DayNightCycle: spawns the prefab on the server when
    /// hosting starts, finds the replicated cycle on clients, and binds the presentation
    /// components (HUD, bell, atmosphere) to it. Unbinds when the cycle despawns.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class DayNightBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private GameObject cyclePrefab;
        [SerializeField] private DayNightHud hud;
        [SerializeField] private DayNightBell bell;
        [SerializeField] private DayNightAtmosphere atmosphere;

        private DayNightCycle _activeCycle;
        private bool _bound;

        public DayNightCycle ActiveCycle => _activeCycle;

        public DayNightHud Hud => hud;

        public DayNightBell Bell => bell;

        public DayNightAtmosphere Atmosphere => atmosphere;

        public void Configure(GameObject prefab, DayNightHud hudTarget, DayNightBell bellTarget, DayNightAtmosphere atmosphereTarget)
        {
            cyclePrefab = prefab;
            hud = hudTarget;
            bell = bellTarget;
            atmosphere = atmosphereTarget;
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
            SpawnCycle();
        }

        public DayNightCycle SpawnCycle()
        {
            if (_activeCycle != null)
            {
                return _activeCycle;
            }

            if (cyclePrefab == null || networkManager == null)
            {
                return null;
            }

            NetworkObject prefabNetworkObject = cyclePrefab.GetComponent<NetworkObject>();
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

            spawned.name = "DayNightCycle";
            DayNightCycle cycle = spawned.GetComponent<DayNightCycle>();
            if (cycle == null)
            {
                return null;
            }

            SetActiveCycle(cycle);
            return cycle;
        }

        private void Update()
        {
            if (_activeCycle != null && _activeCycle.IsSpawned && _activeCycle.NetworkManager == networkManager)
            {
                return;
            }

            DayNightCycle found = null;
            if (networkManager != null)
            {
                foreach (DayNightCycle candidate in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None))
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
                SetActiveCycle(found);
                return;
            }

            if (_bound)
            {
                Unbind();
            }
        }

        private void SetActiveCycle(DayNightCycle cycle)
        {
            _activeCycle = cycle;
            _bound = true;
            if (hud != null)
            {
                hud.Bind(cycle);
            }

            if (bell != null)
            {
                bell.Bind(cycle);
            }

            if (atmosphere != null)
            {
                atmosphere.Bind(cycle);
            }
        }

        private void Unbind()
        {
            _activeCycle = null;
            if (!_bound)
            {
                return;
            }

            _bound = false;
            if (hud != null)
            {
                hud.Unbind();
            }

            if (bell != null)
            {
                bell.Unbind();
            }

            if (atmosphere != null)
            {
                atmosphere.Unbind();
            }
        }
    }
}
