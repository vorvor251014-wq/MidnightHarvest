using System;
using UnityEngine;
using UnityEngine.Audio;

namespace ChromaDemo
{
    /// <summary>
    /// Central local-only audio player for Midnight Harvest (SoundDesignDoc §5). Owns fixed 2D/3D
    /// AudioSource pools and plays procedural SFX with per-id cooldown/concurrency and jitter.
    /// Never a NetworkBehaviour: every client plays its own presentation audio.
    /// Phase B adds an optional AudioMixer (Master -> Music / Ambience / SFX / UI + snapshots):
    /// when a mixer is configured, exposed volume parameters drive the mix and the code-side
    /// multipliers are skipped; without a mixer the Phase A fallback still works unchanged.
    /// A missing manager is a silent no-op through the Sfx facade, so older scenes/tests stay unaffected.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        public const int Pool2DSize = 16;
        public const int Pool3DSize = 16;
        public const int SlotKeyCount = 64;
        public const float MinVolumeDb = -80f;
        public const string MasterParam = "MasterVol";
        public const string MusicParam = "MusicVol";
        public const string AmbienceParam = "AmbienceVol";
        public const string SfxParam = "SfxVol";
        public const string UiParam = "UiVol";
        public const string DefaultSnapshot = "Default";
        private const double FreeSlotAt = -1.0;

        public static AudioManager Instance { get; private set; }

        [SerializeField, Range(0f, 1f)] private float masterVolume = AudioSettingsStore.DefaultMaster;
        [SerializeField, Range(0f, 1f)] private float musicVolume = AudioSettingsStore.DefaultMusic;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = AudioSettingsStore.DefaultAmbience;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = AudioSettingsStore.DefaultSfx;
        [SerializeField, Range(0f, 1f)] private float uiVolume = AudioSettingsStore.DefaultUi;
        [SerializeField] private AudioMixer mixer;

        private AudioSource[] _pool2D;
        private int[] _slot2DId;
        private double[] _slot2DEnd;
        private AudioSource[] _pool3D;
        private int[] _slot3DId;
        private double[] _slot3DEnd;
        private double[] _lastPlayedAt;
        private System.Random _rng;
        private AudioMixerGroup _sfxMixerGroup;
        private AudioMixerGroup _uiMixerGroup;
        private AudioMixerGroup _musicMixerGroup;
        private AudioMixerGroup _ambienceMixerGroup;

        public AudioMixer Mixer => mixer;
        public bool HasMixer => mixer != null;

        public float MasterVolume
        {
            get => masterVolume;
            set
            {
                masterVolume = Mathf.Clamp01(value);
                ApplyMixerVolumes();
            }
        }

        public float MusicVolume
        {
            get => musicVolume;
            set
            {
                musicVolume = Mathf.Clamp01(value);
                ApplyMixerVolumes();
            }
        }

        public float AmbienceVolume
        {
            get => ambienceVolume;
            set
            {
                ambienceVolume = Mathf.Clamp01(value);
                ApplyMixerVolumes();
            }
        }

        public float SfxVolume
        {
            get => sfxVolume;
            set
            {
                sfxVolume = Mathf.Clamp01(value);
                ApplyMixerVolumes();
            }
        }

        public float UiVolume
        {
            get => uiVolume;
            set
            {
                uiVolume = Mathf.Clamp01(value);
                ApplyMixerVolumes();
            }
        }

        public int PlayCount { get; private set; }
        public SfxId LastPlayedSfx { get; private set; } = SfxId.None;
        public float LastPlayedVolume { get; private set; }
        public bool LastPlayUsed3D { get; private set; }

        public static AudioManager CreateRuntimeInstance(string objectName = "AudioManager")
        {
            GameObject go = new GameObject(objectName);
            return go.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            Instance = this;
            _rng = new System.Random(unchecked(Environment.TickCount * 31 + 7));
            RefreshSettings();

            _lastPlayedAt = new double[SlotKeyCount];
            for (int i = 0; i < _lastPlayedAt.Length; i++)
            {
                _lastPlayedAt[i] = -1000.0;
            }

            BuildPool(false, Pool2DSize, "AudioPool2D", out _pool2D, out _slot2DId, out _slot2DEnd);
            BuildPool(true, Pool3DSize, "AudioPool3D", out _pool3D, out _slot3DId, out _slot3DEnd);

            if (mixer != null)
            {
                ConfigureMixer(mixer);
            }

            AudioOutputGate.Apply();
        }

        private void Update()
        {
            AudioOutputGate.Apply();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        /// <summary>Re-reads saved volume preferences (PlayerPrefs) into the runtime multipliers and mixer.</summary>
        public void RefreshSettings()
        {
            masterVolume = AudioSettingsStore.Master;
            musicVolume = AudioSettingsStore.Music;
            ambienceVolume = AudioSettingsStore.Ambience;
            sfxVolume = AudioSettingsStore.Sfx;
            uiVolume = AudioSettingsStore.Ui;
            ApplyMixerVolumes();
            AudioOutputGate.Apply();
        }

        /// <summary>Converts a 0..1 linear volume to mixer dB (0 -> -80 dB mute floor).</summary>
        public static float LinearToDb(float linear)
        {
            float v = Mathf.Clamp01(linear);
            return v <= 0.0001f ? MinVolumeDb : Mathf.Max(MinVolumeDb, Mathf.Log10(v) * 20f);
        }

        /// <summary>
        /// Attaches an AudioMixer (SoundDesignDoc §5.2): resolves the bus groups, routes the 3D pool
        /// to SFX and pushes the five saved volume preferences to the exposed parameters.
        /// Passing null detaches the mixer and returns to the Phase A code-multiplier fallback.
        /// </summary>
        public void ConfigureMixer(AudioMixer newMixer)
        {
            mixer = newMixer;
            _sfxMixerGroup = null;
            _uiMixerGroup = null;
            _musicMixerGroup = null;
            _ambienceMixerGroup = null;

            if (mixer != null)
            {
                _sfxMixerGroup = FindMixerGroup("SFX");
                _uiMixerGroup = FindMixerGroup("UI");
                _musicMixerGroup = FindMixerGroup("Music");
                _ambienceMixerGroup = FindMixerGroup("Ambience");
                ApplyMixerVolumes();
            }

            if (_pool3D != null)
            {
                for (int i = 0; i < _pool3D.Length; i++)
                {
                    if (_pool3D[i] != null)
                    {
                        _pool3D[i].outputAudioMixerGroup = _sfxMixerGroup;
                    }
                }
            }

            if (_pool2D != null)
            {
                for (int i = 0; i < _pool2D.Length; i++)
                {
                    if (_pool2D[i] != null)
                    {
                        _pool2D[i].outputAudioMixerGroup = null;
                    }
                }
            }
        }

        public AudioMixerGroup MixerGroupFor(SfxGroup group)
        {
            switch (group)
            {
                case SfxGroup.Ui:
                    return _uiMixerGroup;
                case SfxGroup.Ambience:
                    return _ambienceMixerGroup;
                case SfxGroup.Music:
                    return _musicMixerGroup;
                default:
                    return _sfxMixerGroup;
            }
        }

        private AudioMixerGroup FindMixerGroup(string groupName)
        {
            if (mixer == null)
            {
                return null;
            }

            AudioMixerGroup[] groups = mixer.FindMatchingGroups(groupName);
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        /// <summary>Pushes the five volume properties to the mixer's exposed parameters (no-op without a mixer).</summary>
        public void ApplyMixerVolumes()
        {
            if (mixer == null)
            {
                return;
            }

            mixer.SetFloat(MasterParam, LinearToDb(masterVolume));
            mixer.SetFloat(MusicParam, LinearToDb(musicVolume));
            mixer.SetFloat(AmbienceParam, LinearToDb(ambienceVolume));
            mixer.SetFloat(SfxParam, LinearToDb(sfxVolume));
            mixer.SetFloat(UiParam, LinearToDb(uiVolume));
        }

        /// <summary>Transitions the mixer to a named snapshot (Default / Day / Night / Dungeon / TaxTension / Menu).</summary>
        public bool TransitionToSnapshot(string snapshotName, float seconds = 0.5f)
        {
            if (mixer == null || string.IsNullOrEmpty(snapshotName))
            {
                return false;
            }

            AudioMixerSnapshot snapshot = mixer.FindSnapshot(snapshotName);
            if (snapshot == null)
            {
                return false;
            }

            snapshot.TransitionTo(Mathf.Max(0f, seconds));
            return true;
        }

        private void BuildPool(bool threeD, int size, string poolName, out AudioSource[] pool, out int[] ids, out double[] ends)
        {
            pool = new AudioSource[size];
            ids = new int[size];
            ends = new double[size];
            for (int i = 0; i < size; i++)
            {
                GameObject go = new GameObject(poolName + "_" + i);
                go.transform.SetParent(transform, false);
                AudioSource source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = threeD ? 1f : 0f;
                source.dopplerLevel = 0f;
                source.rolloffMode = AudioRolloffMode.Logarithmic;
                source.volume = 0f;
                pool[i] = source;
                ids[i] = (int)SfxId.None;
                ends[i] = FreeSlotAt;
            }
        }

        public bool Play2D(SfxId id, float volumeScale = 1f, float delaySeconds = 0f)
        {
            return PlayInternal(id, Vector3.zero, false, volumeScale, delaySeconds);
        }

        public bool PlayAt(SfxId id, Vector3 position, float volumeScale = 1f, float delaySeconds = 0f)
        {
            return PlayInternal(id, position, true, volumeScale, delaySeconds);
        }

        private bool PlayInternal(SfxId id, Vector3 position, bool threeD, float volumeScale, float delaySeconds)
        {
            int key = (int)id;
            if (key <= 0 || key >= SlotKeyCount)
            {
                return false;
            }

            SfxDef def = SfxDefs.Get(id);
            if (def.Loop)
            {
                return false;
            }

            double now = AudioSettings.dspTime;
            if (now - _lastPlayedAt[key] < def.CooldownSeconds)
            {
                return false;
            }

            if (CountActive(id, now) >= def.MaxConcurrent)
            {
                return false;
            }

            int variant = def.Variants > 1 ? _rng.Next(def.Variants) : 0;
            AudioClip clip = ProceduralSynth.GetClip(id, variant);
            if (clip == null)
            {
                return false;
            }

            float pitch = 1f;
            if (def.PitchJitter > 0f)
            {
                pitch += (((float)_rng.NextDouble() * 2f) - 1f) * def.PitchJitter;
            }

            pitch = Mathf.Clamp(pitch, 0.5f, 2f);

            float mixerScale = HasMixer ? 1f : masterVolume * GroupVolume(def.Group);
            float volume = def.LinearVolume * Mathf.Clamp(volumeScale, 0f, 4f) * mixerScale;
            if (def.VolumeJitterDb > 0f)
            {
                float jitterDb = (((float)_rng.NextDouble() * 2f) - 1f) * def.VolumeJitterDb;
                volume *= (float)Math.Pow(10.0, jitterDb / 20.0);
            }

            volume = Mathf.Clamp01(volume);
            float delay = Mathf.Max(0f, delaySeconds);

            AudioSource source;
            int slot;
            if (threeD)
            {
                slot = AcquireSlot(_slot3DEnd);
                source = _pool3D[slot];
                source.transform.position = position;
                source.minDistance = def.MinDistance;
                source.maxDistance = def.MaxDistance;
                _slot3DId[slot] = key;
                _slot3DEnd[slot] = now + delay + (clip.length / pitch) + 0.02;
            }
            else
            {
                slot = AcquireSlot(_slot2DEnd);
                source = _pool2D[slot];
                _slot2DId[slot] = key;
                _slot2DEnd[slot] = now + delay + (clip.length / pitch) + 0.02;
            }

            source.Stop();
            source.outputAudioMixerGroup = HasMixer ? MixerGroupFor(def.Group) : null;
            source.clip = clip;
            source.pitch = pitch;
            source.volume = volume;
            // Global kill switch: while muted the AudioSource is not started (state, counters and
            // Last* hooks still update exactly as when audible, so tests/logic behave the same).
            if (!AudioOutputGate.IsMuted)
            {
                if (delay > 0f)
                {
                    source.PlayScheduled(now + delay);
                }
                else
                {
                    source.Play();
                }
            }

            _lastPlayedAt[key] = now;
            PlayCount++;
            LastPlayedSfx = id;
            LastPlayedVolume = volume;
            LastPlayUsed3D = threeD;
            return true;
        }

        private static int AcquireSlot(double[] ends)
        {
            int best = 0;
            double bestEnd = ends[0];
            for (int i = 1; i < ends.Length; i++)
            {
                if (ends[i] < bestEnd)
                {
                    bestEnd = ends[i];
                    best = i;
                }
            }

            return best;
        }

        private int CountActive(SfxId id, double now)
        {
            int key = (int)id;
            int count = 0;
            for (int i = 0; i < _slot2DId.Length; i++)
            {
                if (_slot2DId[i] == key && _slot2DEnd[i] > now)
                {
                    count++;
                }
            }

            for (int i = 0; i < _slot3DId.Length; i++)
            {
                if (_slot3DId[i] == key && _slot3DEnd[i] > now)
                {
                    count++;
                }
            }

            return count;
        }

        private float GroupVolume(SfxGroup group)
        {
            switch (group)
            {
                case SfxGroup.Ui:
                    return uiVolume;
                case SfxGroup.Ambience:
                    return ambienceVolume;
                case SfxGroup.Music:
                    return musicVolume;
                default:
                    return sfxVolume;
            }
        }
    }

    /// <summary>Static facade: plays through AudioManager.Instance, or silently does nothing if absent.</summary>
    public static class Sfx
    {
        public static bool Play2D(SfxId id, float volumeScale = 1f, float delaySeconds = 0f)
        {
            AudioManager manager = AudioManager.Instance;
            return manager != null && manager.Play2D(id, volumeScale, delaySeconds);
        }

        public static bool PlayAt(SfxId id, Vector3 position, float volumeScale = 1f, float delaySeconds = 0f)
        {
            AudioManager manager = AudioManager.Instance;
            return manager != null && manager.PlayAt(id, position, volumeScale, delaySeconds);
        }
    }
}
