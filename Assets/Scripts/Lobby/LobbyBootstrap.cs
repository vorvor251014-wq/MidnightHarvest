using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Owns the lifecycle of the networked LobbyManager: spawns the prefab on the server when
    /// hosting starts, finds the replicated manager on clients, and suppresses the legacy
    /// EconomyHud game-over panel while the lobby HUD owns that overlay (Plan 6.5).
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class LobbyBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private GameObject lobbyPrefab;
        [SerializeField] private EconomyHud economyHud;

        private LobbyManager _activeLobby;
        private bool _bound;

        public LobbyManager ActiveLobby => _activeLobby;

        public void Configure(GameObject prefab, EconomyHud economyHudTarget)
        {
            lobbyPrefab = prefab;
            economyHud = economyHudTarget;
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
            SpawnLobby();
        }

        public LobbyManager SpawnLobby()
        {
            if (_activeLobby != null)
            {
                return _activeLobby;
            }

            if (lobbyPrefab == null || networkManager == null)
            {
                return null;
            }

            NetworkObject prefabNetworkObject = lobbyPrefab.GetComponent<NetworkObject>();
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

            spawned.name = "LobbyManager";
            LobbyManager lobby = spawned.GetComponent<LobbyManager>();
            if (lobby == null)
            {
                return null;
            }

            SetActiveLobby(lobby);
            return lobby;
        }

        private void Update()
        {
            if (_activeLobby != null && _activeLobby.IsSpawned && _activeLobby.NetworkManager == networkManager)
            {
                return;
            }

            LobbyManager found = null;
            if (networkManager != null)
            {
                foreach (LobbyManager candidate in FindObjectsByType<LobbyManager>(FindObjectsSortMode.None))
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
                SetActiveLobby(found);
                return;
            }

            if (_bound)
            {
                Unbind();
            }
        }

        private void SetActiveLobby(LobbyManager lobby)
        {
            _activeLobby = lobby;
            _bound = true;
            if (economyHud != null)
            {
                economyHud.SuppressGameOverPanel = true;
            }
        }

        private void Unbind()
        {
            _activeLobby = null;
            if (!_bound)
            {
                return;
            }

            _bound = false;
            if (economyHud != null)
            {
                economyHud.SuppressGameOverPanel = false;
            }
        }
    }
}
