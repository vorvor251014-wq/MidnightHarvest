using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Owns the lifecycle of the networked EconomyManager: spawns the prefab on the server when
    /// hosting starts, finds the replicated economy on clients, and binds the presentation HUD to
    /// it. Unbinds when the economy despawns.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class EconomyBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private GameObject economyPrefab;
        [SerializeField] private EconomyHud hud;

        private EconomyManager _activeEconomy;
        private bool _bound;

        public EconomyManager ActiveEconomy => _activeEconomy;

        public EconomyHud Hud => hud;

        public void Configure(GameObject prefab, EconomyHud hudTarget)
        {
            economyPrefab = prefab;
            hud = hudTarget;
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
            SpawnEconomy();
        }

        public EconomyManager SpawnEconomy()
        {
            if (_activeEconomy != null)
            {
                return _activeEconomy;
            }

            if (economyPrefab == null || networkManager == null)
            {
                return null;
            }

            NetworkObject prefabNetworkObject = economyPrefab.GetComponent<NetworkObject>();
            if (prefabNetworkObject == null)
            {
                return null;
            }

            NetworkObject spawned = networkManager.SpawnManager.InstantiateAndSpawn(
                prefabNetworkObject, ownerClientId: NetworkManager.ServerClientId, destroyWithScene: true);
            if (spawned == null)
            {
                return null;
            }

            spawned.name = "EconomyManager";
            EconomyManager economy = spawned.GetComponent<EconomyManager>();
            if (economy == null)
            {
                return null;
            }

            SetActiveEconomy(economy);
            return economy;
        }

        private void Update()
        {
            if (_activeEconomy != null && _activeEconomy.IsSpawned && _activeEconomy.NetworkManager == networkManager)
            {
                return;
            }

            EconomyManager found = null;
            if (networkManager != null)
            {
                foreach (EconomyManager candidate in FindObjectsByType<EconomyManager>(FindObjectsSortMode.None))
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
                SetActiveEconomy(found);
                return;
            }

            if (_bound)
            {
                Unbind();
            }
        }

        private void SetActiveEconomy(EconomyManager economy)
        {
            _activeEconomy = economy;
            _bound = true;
            if (hud != null)
            {
                hud.Bind(economy);
            }
        }

        private void Unbind()
        {
            _activeEconomy = null;
            if (!_bound)
            {
                return;
            }

            _bound = false;
            if (hud != null)
            {
                hud.Unbind();
            }
        }
    }
}
