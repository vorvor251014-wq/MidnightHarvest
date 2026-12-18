using System;
using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Network one-shot broadcaster (SoundDesignDoc §5.3, Phase B / Plan 6 hook): server-authoritative
    /// audio cues for events that leave no replicated state to poll (combat swings, monster attacks,
    /// dungeon stairs/exit/relic feedback, Plan 4-8 events). The server calls AudioNet.PlayServer(...)
    /// for everyone, or AudioNet.PlayServerForClient(targetClientId, ...) for personal 2D feedback that
    /// only that client should hear (dungeon stairs/exit/relic pickup). Every client plays locally
    /// through the Sfx facade; clients never decide to broadcast audio themselves.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NetworkObject))]
    public sealed class AudioNet : NetworkBehaviour
    {
        /// <summary>Sentinel target id used by IsForLocal to mean "every client".</summary>
        public const ulong Everyone = ulong.MaxValue;

        public static AudioNet Instance { get; private set; }

        /// <summary>Number of ClientRpc playbacks received and played on this client (host counts its own). Test hook.</summary>
        public int ReceivedCount { get; private set; }
        public SfxId LastReceived { get; private set; } = SfxId.None;
        public event Action<SfxId, Vector3, bool> Received;

        public override void OnNetworkSpawn()
        {
            Instance = this;
        }

        public override void OnNetworkDespawn()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>True when a targeted playback addressed to targetClientId should play on localClientId.</summary>
        public static bool IsForLocal(ulong targetClientId, ulong localClientId)
        {
            return targetClientId == Everyone || targetClientId == localClientId;
        }

        /// <summary>Server-only entry point: broadcasts a one-shot to every connected client (host included).</summary>
        public static bool PlayServer(SfxId id, Vector3 position, bool spatial3D = true, float volumeScale = 1f)
        {
            AudioNet net = Instance;
            if (net == null || !net.IsSpawned || !net.IsServer)
            {
                return false;
            }

            net.PlayClientRpc((int)id, position, spatial3D, volumeScale);
            return true;
        }

        /// <summary>
        /// Server-only entry point for personal feedback: only targetClientId plays the sound locally
        /// (default 2D, e.g. dungeon stairs / exit / relic pickup). Other clients receive the RPC and ignore it.
        /// </summary>
        public static bool PlayServerForClient(ulong targetClientId, SfxId id, bool spatial3D = false, Vector3 position = default(Vector3), float volumeScale = 1f)
        {
            AudioNet net = Instance;
            if (net == null || !net.IsSpawned || !net.IsServer)
            {
                return false;
            }

            net.PlayForClientClientRpc((int)id, position, spatial3D, volumeScale, targetClientId);
            return true;
        }

        /// <summary>Instance variant for callers that already hold the spawned AudioNet.</summary>
        public bool ServerPlay(SfxId id, Vector3 position, bool spatial3D = true, float volumeScale = 1f)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            PlayClientRpc((int)id, position, spatial3D, volumeScale);
            return true;
        }

        /// <summary>Instance variant of PlayServerForClient.</summary>
        public bool ServerPlayForClient(ulong targetClientId, SfxId id, bool spatial3D = false, Vector3 position = default(Vector3), float volumeScale = 1f)
        {
            if (!IsSpawned || !IsServer)
            {
                return false;
            }

            PlayForClientClientRpc((int)id, position, spatial3D, volumeScale, targetClientId);
            return true;
        }

        [ClientRpc]
        private void PlayClientRpc(int sfxId, Vector3 position, bool spatial3D, float volumeScale)
        {
            PlayLocally(sfxId, position, spatial3D, volumeScale);
        }

        [ClientRpc]
        private void PlayForClientClientRpc(int sfxId, Vector3 position, bool spatial3D, float volumeScale, ulong targetClientId)
        {
            ulong localClientId = NetworkManager != null ? NetworkManager.LocalClientId : Everyone;
            if (!IsForLocal(targetClientId, localClientId))
            {
                return;
            }

            PlayLocally(sfxId, position, spatial3D, volumeScale);
        }

        private void PlayLocally(int sfxId, Vector3 position, bool spatial3D, float volumeScale)
        {
            if (!Enum.IsDefined(typeof(SfxId), sfxId))
            {
                return;
            }

            SfxId id = (SfxId)sfxId;
            if (id == SfxId.None)
            {
                return;
            }

            ReceivedCount++;
            LastReceived = id;
            Action<SfxId, Vector3, bool> handler = Received;
            if (handler != null)
            {
                handler(id, position, spatial3D);
            }

            if (spatial3D)
            {
                Sfx.PlayAt(id, position, volumeScale);
            }
            else
            {
                Sfx.Play2D(id, volumeScale);
            }
        }
    }
}
