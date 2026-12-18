using Unity.Netcode;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Scene wiring for the audio system (SoundDesignDoc §5.1 / §6 Phase A): guarantees an AudioManager
    /// and AudioDirector exist, then binds them to the active DayNightCycle and FarmManager using the
    /// same find-and-bind lifecycle as DayNightBootstrap / FarmBootstrap. Also lazily attaches
    /// PlayerFootstepsAudio to the local player's enabled FirstPersonController, so no prefab or
    /// NetworkPlayer edits are needed for Phase A.
    /// </summary>
    [RequireComponent(typeof(NetworkManager))]
    public sealed class AudioBootstrap : MonoBehaviour
    {
        [SerializeField] private NetworkManager networkManager;
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private AudioDirector director;
        [SerializeField] private GameObject audioNetPrefab;
        [SerializeField] private bool autoAttachPlayerFootsteps = true;

        private DayNightCycle _cycle;
        private FarmManager _farm;
        private DungeonManager _dungeon;
        private AudioNet _audioNet;
        private FirstPersonController _footstepsTarget;
        private FarmInteractor _deniedTarget;
        private bool _cycleBound;
        private bool _farmBound;
        private bool _dungeonBound;

        public AudioManager Manager => audioManager != null ? audioManager : (audioManager = FindFirstObjectByType<AudioManager>());
        public AudioDirector Director => director != null ? director : (director = FindFirstObjectByType<AudioDirector>());
        public DayNightCycle ActiveCycle => _cycle;
        public FarmManager ActiveFarm => _farm;
        public DungeonManager ActiveDungeon => _dungeon;
        public AudioNet ActiveAudioNet => _audioNet;

        public void Configure(NetworkManager manager, AudioManager audio, AudioDirector audioDirector)
        {
            networkManager = manager;
            audioManager = audio;
            director = audioDirector;
        }

        private void Awake()
        {
            if (networkManager == null)
            {
                networkManager = GetComponent<NetworkManager>();
            }

            if (audioManager == null)
            {
                audioManager = FindFirstObjectByType<AudioManager>();
            }

            if (audioManager == null)
            {
                audioManager = AudioManager.CreateRuntimeInstance();
            }

            if (director == null)
            {
                director = FindFirstObjectByType<AudioDirector>();
            }

            if (director == null)
            {
                GameObject directorGo = new GameObject("AudioDirector");
                director = directorGo.AddComponent<AudioDirector>();
            }
        }

        private void Update()
        {
            SyncCycle();
            SyncFarm();
            SyncDungeon();
            SyncAudioNet();
            if (autoAttachPlayerFootsteps)
            {
                EnsureFootstepsAudio();
                EnsureFarmDeniedAudio();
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

            UnbindAll();
        }

        private void OnDestroy()
        {
            UnbindAll();
        }

        private void HandleServerStarted()
        {
            SpawnAudioNet();
        }

        /// <summary>
        /// Spawns the AudioNet relay prefab when hosting starts (same pattern as DayNightBootstrap /
        /// FarmBootstrap). The replicated instance registers itself as AudioNet.Instance on every client.
        /// </summary>
        public AudioNet SpawnAudioNet()
        {
            if (_audioNet != null && _audioNet.IsSpawned)
            {
                return _audioNet;
            }

            if (audioNetPrefab == null || networkManager == null)
            {
                return null;
            }

            NetworkObject prefabNetworkObject = audioNetPrefab.GetComponent<NetworkObject>();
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

            spawned.name = "AudioNet";
            _audioNet = spawned.GetComponent<AudioNet>();
            return _audioNet;
        }

        private void SyncAudioNet()
        {
            if (_audioNet != null && _audioNet.IsSpawned)
            {
                return;
            }

            _audioNet = AudioNet.Instance;
        }

        private void UnbindAll()
        {
            _cycle = null;
            _farm = null;
            _dungeon = null;
            _audioNet = null;
            _cycleBound = false;
            _farmBound = false;
            _dungeonBound = false;
            if (director != null)
            {
                director.UnbindCycle();
                director.UnbindFarm();
                director.UnbindDungeon();
            }
        }

        private void SyncDungeon()
        {
            if (_dungeon != null && _dungeon.IsSpawned && _dungeon.NetworkManager == networkManager)
            {
                return;
            }

            _dungeon = null;
            DungeonManager found = FindSpawnedDungeon();
            if (found != null)
            {
                _dungeon = found;
                if (director != null)
                {
                    director.Bind(found);
                    _dungeonBound = true;
                }
            }
            else if (_dungeonBound && director != null)
            {
                director.UnbindDungeon();
                _dungeonBound = false;
            }
        }

        private DungeonManager FindSpawnedDungeon()
        {
            if (networkManager == null)
            {
                return null;
            }

            foreach (DungeonManager candidate in FindObjectsByType<DungeonManager>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == networkManager)
                {
                    return candidate;
                }
            }

            return null;
        }

        private void SyncCycle()
        {
            if (_cycle != null && _cycle.IsSpawned && _cycle.NetworkManager == networkManager)
            {
                return;
            }

            _cycle = null;
            DayNightCycle found = FindSpawnedCycle();
            if (found != null)
            {
                _cycle = found;
                if (director != null)
                {
                    director.Bind(found);
                    _cycleBound = true;
                }
            }
            else if (_cycleBound && director != null)
            {
                // Do not test director.BoundCycle against null here: after despawn the Unity object
                // compares equal to null even though the field still holds the destroyed reference.
                director.UnbindCycle();
                _cycleBound = false;
            }
        }

        private void SyncFarm()
        {
            if (_farm != null && _farm.IsSpawned && _farm.NetworkManager == networkManager)
            {
                return;
            }

            _farm = null;
            FarmManager found = FindSpawnedFarm();
            if (found != null)
            {
                _farm = found;
                if (director != null)
                {
                    director.Bind(found);
                    _farmBound = true;
                }
            }
            else if (_farmBound && director != null)
            {
                director.UnbindFarm();
                _farmBound = false;
            }
        }

        private DayNightCycle FindSpawnedCycle()
        {
            if (networkManager == null)
            {
                return null;
            }

            foreach (DayNightCycle candidate in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == networkManager)
                {
                    return candidate;
                }
            }

            return null;
        }

        private FarmManager FindSpawnedFarm()
        {
            if (networkManager == null)
            {
                return null;
            }

            foreach (FarmManager candidate in FindObjectsByType<FarmManager>(FindObjectsSortMode.None))
            {
                if (candidate.IsSpawned && candidate.NetworkManager == networkManager)
                {
                    return candidate;
                }
            }

            return null;
        }

        private void EnsureFootstepsAudio()
        {
            if (_footstepsTarget != null && _footstepsTarget.enabled && _footstepsTarget.gameObject.activeInHierarchy)
            {
                return;
            }

            _footstepsTarget = null;
            foreach (FirstPersonController controller in FindObjectsByType<FirstPersonController>(FindObjectsSortMode.None))
            {
                if (controller == null || !controller.enabled || !controller.isActiveAndEnabled)
                {
                    continue;
                }

                _footstepsTarget = controller;
                if (controller.GetComponent<PlayerFootstepsAudio>() == null)
                {
                    controller.gameObject.AddComponent<PlayerFootstepsAudio>();
                }

                return;
            }
        }

        private void EnsureFarmDeniedAudio()
        {
            if (_deniedTarget != null && _deniedTarget.enabled && _deniedTarget.gameObject.activeInHierarchy)
            {
                return;
            }

            _deniedTarget = null;
            foreach (FarmInteractor interactor in FindObjectsByType<FarmInteractor>(FindObjectsSortMode.None))
            {
                if (interactor == null || !interactor.enabled || !interactor.isActiveAndEnabled)
                {
                    continue;
                }

                _deniedTarget = interactor;
                if (interactor.GetComponent<FarmDeniedAudio>() == null)
                {
                    interactor.gameObject.AddComponent<FarmDeniedAudio>();
                }

                return;
            }
        }
    }
}
