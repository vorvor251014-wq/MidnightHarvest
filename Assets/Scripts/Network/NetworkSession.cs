using System;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Starts and stops a listen host or client on the NetworkManager + UnityTransport that live on
    /// the same GameObject, and publishes a single human-readable status string for the UI.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    [RequireComponent(typeof(UnityTransport))]
    public sealed class NetworkSession : MonoBehaviour
    {
        public const ushort DefaultPort = 7777;
        public const string DisconnectedStatus = "Disconnected";
        public const string InvalidPortStatus = "Invalid port. Use a number from 1 to 65535.";
        public const string EmptyAddressStatus = "Enter the host's IP address.";

        private NetworkManager _manager;
        private UnityTransport _transport;
        private string _address = string.Empty;
        private ushort _port;
        private bool _leaving;
        private readonly PlayerSlotTable _slots = new PlayerSlotTable();

        public bool IsActive => _manager != null && _manager.IsListening;

        /// <summary>True when the current host session was started from the lobby (Create Room).</summary>
        public bool StartInLobby { get; private set; }

        public string Status { get; private set; } = DisconnectedStatus;

        public event Action<string> StatusChanged;

        public static string HostingStatus(ushort port, int playerCount)
        {
            return $"Hosting on port {port} (players {playerCount}/{ConnectionApprovalPolicy.MaxPlayers})";
        }

        public static string DisconnectStatus(string reason)
        {
            return string.IsNullOrEmpty(reason) ? DisconnectedStatus : $"Disconnected: {reason}";
        }

        private void Awake()
        {
            _manager = GetComponent<NetworkManager>();
            _transport = GetComponent<UnityTransport>();

            if (_manager.NetworkConfig == null)
            {
                _manager.NetworkConfig = new NetworkConfig();
            }

            if (_manager.NetworkConfig.NetworkTransport == null)
            {
                _manager.NetworkConfig.NetworkTransport = _transport;
            }

            _manager.OnClientConnectedCallback += HandleClientConnected;
            _manager.OnClientDisconnectCallback += HandleClientDisconnected;
            _manager.OnTransportFailure += HandleTransportFailure;
        }

        private void OnDestroy()
        {
            if (_manager == null)
            {
                return;
            }

            _manager.OnClientConnectedCallback -= HandleClientConnected;
            _manager.OnClientDisconnectCallback -= HandleClientDisconnected;
            _manager.OnTransportFailure -= HandleTransportFailure;
        }

        public bool StartHost(ushort port, bool holdInLobby = false)
        {
            if (IsActive)
            {
                return false;
            }

            if (port == 0)
            {
                SetStatus(InvalidPortStatus);
                return false;
            }

            _port = port;
            StartInLobby = holdInLobby;
            _leaving = false;
            _slots.Reset();
            // Listen on every interface so LAN clients can reach the host; 127.0.0.1 is only the local address.
            _transport.SetConnectionData("127.0.0.1", port, "0.0.0.0");
            ConfigureApproval();

            if (!_manager.StartHost())
            {
                SetStatus($"Failed to start host on port {port}.");
                return false;
            }

            SetStatus(HostingStatus(port, _manager.ConnectedClientsIds.Count));
            return true;
        }

        public bool StartClient(string address, ushort port)
        {
            if (IsActive)
            {
                return false;
            }

            if (!ConnectionSettings.TryNormalizeAddress(address, out string cleanAddress))
            {
                SetStatus(EmptyAddressStatus);
                return false;
            }

            if (port == 0)
            {
                SetStatus(InvalidPortStatus);
                return false;
            }

            _address = cleanAddress;
            _port = port;
            _leaving = false;
            _transport.SetConnectionData(cleanAddress, port);
            _manager.NetworkConfig.ConnectionApproval = true;

            if (!_manager.StartClient())
            {
                SetStatus("Failed to start client.");
                return false;
            }

            SetStatus($"Connecting to {cleanAddress}:{port}...");
            return true;
        }

        public void Leave()
        {
            if (!IsActive)
            {
                SetStatus(DisconnectedStatus);
                return;
            }

            _leaving = true;
            _manager.Shutdown();
            _leaving = false;
            SetStatus(DisconnectedStatus);
        }

        private void ConfigureApproval()
        {
            _manager.NetworkConfig.ConnectionApproval = true;
            _manager.ConnectionApprovalCallback = HandleConnectionApproval;
        }

        private void HandleConnectionApproval(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            ConnectionApprovalPolicy.Decide(_manager.ConnectedClientsIds.Count, response);
            if (!response.Approved)
            {
                return;
            }

            // Reserve a slot while the request is pending so two simultaneous joins cannot share it.
            if (!_slots.TryAllocate(request.ClientNetworkId, out int slot))
            {
                response.Approved = false;
                response.CreatePlayerObject = false;
                response.Reason = ConnectionApprovalPolicy.FullReason;
                return;
            }

            response.Position = PlayerSlots.SpawnPosition(slot);
            response.Rotation = PlayerSlots.SpawnRotation(slot);
        }

        private void HandleClientConnected(ulong clientId)
        {
            if (_leaving)
            {
                return;
            }

            if (_manager.IsServer)
            {
                SetStatus(HostingStatus(_port, _manager.ConnectedClientsIds.Count));
            }
            else if (clientId == _manager.LocalClientId)
            {
                SetStatus($"Connected to {_address}:{_port}");
            }
        }

        private void HandleClientDisconnected(ulong clientId)
        {
            if (_leaving)
            {
                return;
            }

            if (_manager.IsServer)
            {
                if (_manager.IsListening)
                {
                    _slots.Release(clientId);
                    SetStatus(HostingStatus(_port, _manager.ConnectedClientsIds.Count));
                }
            }
            else
            {
                SetStatus(DisconnectStatus(_manager.DisconnectReason));
            }
        }

        private void HandleTransportFailure()
        {
            if (_leaving)
            {
                return;
            }

            SetStatus("Connection failed.");
        }

        private void SetStatus(string status)
        {
            Status = status;
            StatusChanged?.Invoke(status);
        }
    }
}
