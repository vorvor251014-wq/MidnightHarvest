using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Local presentation layer for day/night ambience, time signals, farm one-shots and dungeon
    /// ambience/snapshot/one-shots (SoundDesignDoc §4 B/C/G, §5.1/§5.3, Plan 6 audio hook).
    /// Late-join rule "adopt-first-quiet": the first Bind adopts the replicated state silently —
    /// no transition swell, no bell, no backlog of one-shots. Dungeon one-shots (stairs, exit, relic
    /// pickup) are raised by server-only DungeonManager events and broadcast through AudioNet to the
    /// owning client only (2D personal feedback). Dungeon ambience/depth state follows replicated
    /// DungeonManager.IsActive / LocalFloor through DungeonAudioBinder.
    /// </summary>
    public sealed class AudioDirector : MonoBehaviour
    {
        public const float DayToNightFadeSeconds = 2f;
        public const float NightToDayFadeSeconds = 1.5f;
        public const float NewDayStingDelaySeconds = 0.9f;
        public const string DungeonSnapshotName = "Dungeon";
        /// <summary>
        /// User decision 2026-12-18: designed one-shot SFX only — no background/ambience loops.
        /// Ambience beds (AmbDayBed / AmbNightBed / AmbDungeonBed) and the dungeon depth layer
        /// (AmbDungeonDeep) are never started; the clips stay in ProceduralSfxTable for preview only.
        /// </summary>
        public const bool AmbienceLoopsEnabled = false;

        [SerializeField] private float ambienceGain = 1f;

        private DayNightCycle _cycle;
        private DungeonManager _dungeon;
        private MonsterDirector _monsterDirector;
        private readonly FarmAudioBinder _farmBinder = new FarmAudioBinder();
        private readonly TimeWarningTracker _timeTracker = new TimeWarningTracker();
        private readonly DungeonAudioBinder _dungeonBinder = new DungeonAudioBinder();
        private readonly Dictionary<int, FarmPlotView> _plotViews = new Dictionary<int, FarmPlotView>();
        private readonly Dictionary<ulong, int> _dungeonLastFloors = new Dictionary<ulong, int>();
        private AudioSource _ambienceA;
        private AudioSource _ambienceB;
        private AudioSource _ambienceDeep;
        private AudioSource _active;
        private AudioSource _fadingOut;
        private float _fadeElapsed;
        private float _fadeDuration;
        private float _fadingOutStartVolume;
        private bool _activeStarted;
        private bool _deepStarted;

        public DayNightCycle BoundCycle => _cycle;
        public FarmManager BoundFarm => _farmBinder.BoundFarm;
        public FarmAudioBinder FarmBinder => _farmBinder;
        public TimeWarningTracker TimeTracker => _timeTracker;
        public DungeonManager BoundDungeon => _dungeon;
        public DungeonAudioBinder DungeonBinder => _dungeonBinder;

        public DayNightPhase AmbiencePhase { get; private set; } = DayNightPhase.Day;
        public bool InDungeon { get; private set; }
        public int DungeonFloor { get; private set; }
        /// <summary>Depth layer weight (0..1) from the local dungeon floor: floor 1 = 0, floor 5 = 1.</summary>
        public float DepthLayerWeight { get; private set; }
        public string ActiveSnapshotName { get; private set; } = AudioManager.DefaultSnapshot;
        public AudioClip ActiveAmbienceClip => _active != null ? _active.clip : null;
        public bool IsAmbienceActive => _active != null && _active.clip != null && _activeStarted;
        public float ActiveAmbienceVolume => _active != null ? _active.volume : 0f;
        public SfxId ActiveAmbienceSfx => InDungeon ? SfxId.AmbDungeonBed : (AmbiencePhase == DayNightPhase.Night ? SfxId.AmbNightBed : SfxId.AmbDayBed);
        public bool IsDeepLayerActive => _ambienceDeep != null && _deepStarted;
        public float DeepLayerVolume => _ambienceDeep != null ? _ambienceDeep.volume : 0f;

        public int SfxRequestCount { get; private set; }
        public SfxId LastRequestedSfx { get; private set; } = SfxId.None;
        /// <summary>True when the most recent request used the 3D positional path (positional farm sounds).</summary>
        public bool LastRequestWas3D { get; private set; }
        public int DungeonSfxBroadcastCount { get; private set; }
        public SfxId LastDungeonSfx { get; private set; } = SfxId.None;
        public int CombatSfxBroadcastCount { get; private set; }
        public SfxId LastCombatSfx { get; private set; } = SfxId.None;
        public event Action<SfxId> SfxRequested;

        private float TargetAmbienceVolume
        {
            get
            {
                AudioManager manager = AudioManager.Instance;
                if (manager != null && manager.HasMixer)
                {
                    // With a mixer the Master x Ambience levels are applied by the exposed parameters
                    // and the Ambience bus, so the source itself only carries the director gain.
                    return Mathf.Clamp01(ambienceGain);
                }

                return Mathf.Clamp01(AudioSettingsStore.Master * AudioSettingsStore.Ambience * ambienceGain);
            }
        }

        private void Awake()
        {
            EnsureSources();
        }

        private void OnDestroy()
        {
            UnbindCycle();
            UnbindDungeon();
            UnbindFarm();
        }

        private void EnsureSources()
        {
            if (!AmbienceLoopsEnabled)
            {
                return;
            }

            if (_ambienceA != null && _ambienceB != null)
            {
                return;
            }

            _ambienceA = CreateAmbienceSource("AmbienceA");
            _ambienceB = CreateAmbienceSource("AmbienceB");
        }

        private AudioSource CreateAmbienceSource(string sourceName)
        {
            GameObject go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 32;
            source.volume = 0f;
            return source;
        }

        private void ApplyMixerRouting()
        {
            AudioManager manager = AudioManager.Instance;
            bool usesMixer = manager != null && manager.HasMixer;
            if (_ambienceA != null)
            {
                _ambienceA.outputAudioMixerGroup = usesMixer ? manager.MixerGroupFor(SfxGroup.Ambience) : null;
            }

            if (_ambienceB != null)
            {
                _ambienceB.outputAudioMixerGroup = usesMixer ? manager.MixerGroupFor(SfxGroup.Ambience) : null;
            }

            if (_ambienceDeep != null)
            {
                _ambienceDeep.outputAudioMixerGroup = usesMixer ? manager.MixerGroupFor(SfxGroup.Ambience) : null;
            }
        }

        private string SnapshotNameForState()
        {
            if (InDungeon)
            {
                return DungeonSnapshotName;
            }

            return AmbiencePhase == DayNightPhase.Night ? "Night" : "Day";
        }

        private void RequestSnapshot(string snapshotName, float seconds)
        {
            ActiveSnapshotName = snapshotName;
            AudioManager manager = AudioManager.Instance;
            if (manager != null && manager.HasMixer)
            {
                manager.TransitionToSnapshot(snapshotName, Mathf.Max(0f, seconds));
            }
        }

        private AudioClip ClipForState()
        {
            if (InDungeon)
            {
                return ProceduralSynth.GetClip(SfxId.AmbDungeonBed, 0);
            }

            return ClipForPhase(AmbiencePhase);
        }

        private static AudioClip ClipForPhase(DayNightPhase phase)
        {
            return ProceduralSynth.GetClip(phase == DayNightPhase.Night ? SfxId.AmbNightBed : SfxId.AmbDayBed, 0);
        }

        // ---------- day / night ----------

        public void Bind(DayNightCycle cycle)
        {
            if (cycle == null)
            {
                UnbindCycle();
                return;
            }

            if (_cycle == cycle)
            {
                return;
            }

            UnbindCycle();
            _cycle = cycle;
            _cycle.PhaseChanged += HandleCyclePhaseChanged;
            AdoptFromCycle(cycle);
        }

        private void AdoptFromCycle(DayNightCycle cycle)
        {
            AdoptState(cycle.CurrentPhase, InDungeon);
            _timeTracker.Adopt(cycle.DayNumber, cycle.CurrentPhase, cycle.PhaseRemainingSeconds);
        }

        public void UnbindCycle()
        {
            if (!ReferenceEquals(_cycle, null))
            {
                // A despawned DayNightCycle compares equal to null but still holds the event;
                // only unsubscribe while the Unity object is alive, then always clear the field.
                if (_cycle != null)
                {
                    _cycle.PhaseChanged -= HandleCyclePhaseChanged;
                }

                _cycle = null;
            }

            StopAmbience();
            RequestSnapshot(AudioManager.DefaultSnapshot, 0.2f);
        }

        private void HandleCyclePhaseChanged(DayNightChange change)
        {
            ApplyPhaseChange(change);
        }

        /// <summary>
        /// Transitions the ambience with a crossfade and plays the Phase B time signals
        /// (DayToNight swell / delayed NewDay sting). Public so tests can drive it directly,
        /// mirroring DayNightBell.PlayFor.
        /// </summary>
        public void ApplyPhaseChange(DayNightChange change, float fadeSeconds = -1f)
        {
            if (_cycle == null)
            {
                return; // never bound (or unbound): ignore stray events
            }

            if (change.NewPhase == AmbiencePhase && _activeStarted)
            {
                return;
            }

            float fade = fadeSeconds >= 0f
                ? fadeSeconds
                : (change.NewPhase == DayNightPhase.Night ? DayToNightFadeSeconds : NightToDayFadeSeconds);
            AmbiencePhase = change.NewPhase;
            CrossfadeTo(ClipForState(), fade);

            float remaining = _cycle != null ? _cycle.PhaseRemainingSeconds : 0f;
            _timeTracker.Adopt(change.DayNumber, change.NewPhase, remaining);
            RequestSnapshot(SnapshotNameForState(), fade);

            if (change.NewPhase == DayNightPhase.Night)
            {
                RequestSfx(SfxId.TimeDayToNightSwell);
            }
            else
            {
                RequestDelayedSfx(SfxId.TimeNewDaySting, NewDayStingDelaySeconds);
            }
        }

        private void AdoptState(DayNightPhase phase, bool inDungeon)
        {
            AmbiencePhase = phase;
            InDungeon = inDungeon;
            if (!AmbienceLoopsEnabled)
            {
                _fadeDuration = 0f;
                _fadeElapsed = 0f;
                _activeStarted = false;
                _deepStarted = false;
                RequestSnapshot(SnapshotNameForState(), 0f);
                return;
            }

            EnsureSources();
            ApplyMixerRouting();
            _fadeDuration = 0f;
            _fadeElapsed = 0f;
            if (_fadingOut != null)
            {
                _fadingOut.Stop();
                _fadingOut.volume = 0f;
                _fadingOut = null;
            }

            AudioSource next = _active == _ambienceA ? _ambienceB : _ambienceA;
            if (_active != null)
            {
                _active.Stop();
                _active.volume = 0f;
            }

            _active = next;
            _active.clip = ClipForState();
            _active.loop = true;
            _active.volume = TargetAmbienceVolume;
            _activeStarted = true;
            if (!AudioOutputGate.IsMuted)
            {
                _active.Play();
            }

            RequestSnapshot(SnapshotNameForState(), 0f);
        }

        private void CrossfadeTo(AudioClip clip, float seconds)
        {
            if (!AmbienceLoopsEnabled)
            {
                return;
            }

            EnsureSources();
            ApplyMixerRouting();
            if (_fadingOut != null)
            {
                _fadingOut.Stop();
                _fadingOut.volume = 0f;
                _fadingOut = null;
            }

            AudioSource next = _active == _ambienceA ? _ambienceB : _ambienceA;
            _fadingOut = _active;
            _fadingOutStartVolume = _active != null ? _active.volume : 0f;
            _active = next;
            _active.clip = clip;
            _active.loop = true;
            _active.volume = 0f;
            _activeStarted = true;
            if (!AudioOutputGate.IsMuted)
            {
                _active.Play();
            }

            _fadeElapsed = 0f;
            _fadeDuration = Mathf.Max(0.0001f, seconds);
        }

        private void StopAmbience()
        {
            _fadeDuration = 0f;
            _fadeElapsed = 0f;
            _activeStarted = false;
            _deepStarted = false;
            if (_active != null)
            {
                _active.Stop();
                _active.volume = 0f;
            }

            if (_fadingOut != null)
            {
                _fadingOut.Stop();
                _fadingOut.volume = 0f;
                _fadingOut = null;
            }

            if (_ambienceDeep != null)
            {
                _ambienceDeep.Stop();
                _ambienceDeep.volume = 0f;
            }
        }

        // ---------- dungeon (Plan 6 audio hook) ----------

        public void Bind(DungeonManager dungeon)
        {
            if (dungeon == null)
            {
                UnbindDungeon();
                return;
            }

            if (_dungeon == dungeon)
            {
                return;
            }

            UnbindDungeon();
            _dungeon = dungeon;
            _dungeonBinder.Bind(dungeon);
            _dungeon.RunStarted += HandleDungeonRunStarted;
            _dungeon.RunEnded += HandleDungeonRunEnded;
            _dungeon.PlayerStateChanged += HandleDungeonPlayerStateChanged;
            _dungeon.RelicTaken += HandleDungeonRelicTaken;
            // Plan 7 audio hook: MonsterDirector lives on the same prefab as DungeonManager; its
            // AttackPerformed(attackerClientId, hit) event is raised on the server for every executed
            // melee attack (miss or hit) — no Combat code needs to be edited.
            _monsterDirector = dungeon.GetComponent<MonsterDirector>();
            if (_monsterDirector != null)
            {
                _monsterDirector.AttackPerformed += HandleMonsterAttackPerformed;
            }

            _dungeonLastFloors.Clear();
            if (dungeon.IsSpawned)
            {
                for (int i = 0; i < dungeon.PlayerCount; i++)
                {
                    DungeonPlayerEntry entry = dungeon.GetPlayer(i);
                    _dungeonLastFloors[entry.ClientId] = entry.Floor;
                }
            }
        }

        public void UnbindDungeon()
        {
            if (!ReferenceEquals(_dungeon, null))
            {
                // Same Unity fake-null rule as UnbindCycle: only unsubscribe while alive, always clear.
                if (_dungeon != null)
                {
                    _dungeon.RunStarted -= HandleDungeonRunStarted;
                    _dungeon.RunEnded -= HandleDungeonRunEnded;
                    _dungeon.PlayerStateChanged -= HandleDungeonPlayerStateChanged;
                    _dungeon.RelicTaken -= HandleDungeonRelicTaken;
                }

                _dungeon = null;
            }

            if (!ReferenceEquals(_monsterDirector, null))
            {
                if (_monsterDirector != null)
                {
                    _monsterDirector.AttackPerformed -= HandleMonsterAttackPerformed;
                }

                _monsterDirector = null;
            }

            _dungeonBinder.Unbind();
            _dungeonLastFloors.Clear();
            InDungeon = false;
            DungeonFloor = 0;
            DepthLayerWeight = 0f;
            if (_ambienceDeep != null)
            {
                _ambienceDeep.Stop();
                _ambienceDeep.volume = 0f;
            }
        }

        private void HandleDungeonRunStarted(int day, int seed)
        {
            _dungeonLastFloors.Clear();
            if (_dungeon != null && _dungeon.IsSpawned)
            {
                for (int i = 0; i < _dungeon.PlayerCount; i++)
                {
                    DungeonPlayerEntry entry = _dungeon.GetPlayer(i);
                    _dungeonLastFloors[entry.ClientId] = entry.Floor;
                }
            }
        }

        private void HandleDungeonRunEnded()
        {
            _dungeonLastFloors.Clear();
        }

        private void HandleDungeonPlayerStateChanged(ulong clientId, DungeonPlayerStatus status, int floor)
        {
            int previousFloor;
            bool hadPrevious = _dungeonLastFloors.TryGetValue(clientId, out previousFloor);
            _dungeonLastFloors[clientId] = floor;

            SfxId sfx = SfxId.None;
            if (status == DungeonPlayerStatus.InDungeon)
            {
                if (hadPrevious && floor > previousFloor)
                {
                    sfx = SfxId.DngStairsDescend;
                }
                else if (hadPrevious && floor < previousFloor)
                {
                    sfx = SfxId.DngStairsAscend;
                }
            }
            else if (status == DungeonPlayerStatus.Extracted)
            {
                sfx = SfxId.DngExitWhoosh;
            }

            if (sfx != SfxId.None)
            {
                BroadcastToClient(clientId, sfx);
            }
        }

        private void HandleDungeonRelicTaken(ushort relicId, ulong clientId)
        {
            BroadcastToClient(clientId, SfxId.DngRelicPickup);
        }

        /// <summary>
        /// Melee combat feedback (Plan 7): every executed attack plays the swing whoosh for the
        /// attacker; a hit also plays the punch impact right after. Targeted 2D feedback to the
        /// attacking client only (same delivery as dungeon personal sounds).
        /// </summary>
        private void HandleMonsterAttackPerformed(ulong attackerClientId, bool hit)
        {
            if (TryBroadcastTargeted(attackerClientId, SfxId.CombatSwing))
            {
                CombatSfxBroadcastCount++;
                LastCombatSfx = SfxId.CombatSwing;
            }

            if (hit && TryBroadcastTargeted(attackerClientId, SfxId.CombatHit))
            {
                CombatSfxBroadcastCount++;
                LastCombatSfx = SfxId.CombatHit;
            }
        }

        public MonsterDirector BoundMonsterDirector => _monsterDirector;

        /// <summary>
        /// Personal 2D dungeon feedback: the server broadcasts through AudioNet to the owning client
        /// only. Without an AudioNet (host-only scenes/tests) the host falls back to local playback
        /// only when the target client is the host itself.
        /// </summary>
        private void BroadcastToClient(ulong clientId, SfxId id)
        {
            if (!TryBroadcastTargeted(clientId, id))
            {
                return;
            }

            DungeonSfxBroadcastCount++;
            LastDungeonSfx = id;
        }

        private bool TryBroadcastTargeted(ulong clientId, SfxId id)
        {
            AudioNet net = AudioNet.Instance;
            if (net != null && net.IsSpawned && net.IsServer)
            {
                net.ServerPlayForClient(clientId, id);
                return true;
            }

            if (_dungeon != null && _dungeon.NetworkManager != null && _dungeon.NetworkManager.LocalClientId == clientId)
            {
                RequestSfx(id);
                return true;
            }

            return false;
        }

        private void HandleDungeonAdopted(bool active, int floor)
        {
            InDungeon = active;
            DungeonFloor = floor;
            DepthLayerWeight = active ? DungeonAudioBinder.DepthWeightForFloor(floor) : 0f;
            if (_cycle != null)
            {
                // Adopt-first-quiet: show the right ambience/snapshot immediately, no crossfade swell.
                AdoptState(AmbiencePhase, active);
            }
        }

        private void HandleDungeonActiveChanged(bool active)
        {
            InDungeon = active;
            float fade = active ? DayToNightFadeSeconds : NightToDayFadeSeconds;
            if (_cycle != null)
            {
                CrossfadeTo(ClipForState(), fade);
            }

            RequestSnapshot(SnapshotNameForState(), fade);
            if (!active)
            {
                DepthLayerWeight = 0f;
            }
        }

        private void HandleDungeonFloorChanged(int floor)
        {
            DungeonFloor = floor;
            DepthLayerWeight = InDungeon ? DungeonAudioBinder.DepthWeightForFloor(floor) : 0f;
        }

        private void EnsureDeepSource()
        {
            if (!AmbienceLoopsEnabled)
            {
                return;
            }

            if (_ambienceDeep != null)
            {
                return;
            }

            _ambienceDeep = CreateAmbienceSource("AmbienceDeep");
            ApplyMixerRouting();
        }

        private void UpdateDeepLayer()
        {
            if (!AmbienceLoopsEnabled)
            {
                _deepStarted = false;
                return;
            }

            if (InDungeon || _ambienceDeep != null)
            {
                EnsureDeepSource();
            }

            if (_ambienceDeep == null)
            {
                return;
            }

            bool shouldPlay = InDungeon && DepthLayerWeight > 0.0001f;
            if (shouldPlay)
            {
                if (_ambienceDeep.clip == null)
                {
                    _ambienceDeep.clip = ProceduralSynth.GetClip(SfxId.AmbDungeonDeep, 0);
                }

                _ambienceDeep.loop = true;
                _deepStarted = true;
                if (!_ambienceDeep.isPlaying && !AudioOutputGate.IsMuted)
                {
                    _ambienceDeep.Play();
                }

                _ambienceDeep.volume = Mathf.Clamp01(DepthLayerWeight * TargetAmbienceVolume);
            }
            else
            {
                _deepStarted = false;
                if (_ambienceDeep.isPlaying)
                {
                    _ambienceDeep.Stop();
                }

                _ambienceDeep.volume = 0f;
            }
        }

        // ---------- farm one-shots ----------

        public void Bind(FarmManager farm)
        {
            if (farm == null)
            {
                UnbindFarm();
                return;
            }

            _farmBinder.Bind(farm);
            RefreshPlotViewMap();
        }

        public void UnbindFarm()
        {
            _farmBinder.Unbind();
            _plotViews.Clear();
        }

        private void RefreshPlotViewMap()
        {
            _plotViews.Clear();
            foreach (FarmPlotView view in FindObjectsByType<FarmPlotView>(FindObjectsSortMode.None))
            {
                if (view != null)
                {
                    _plotViews[view.PlotIndex] = view;
                }
            }
        }

        private bool TryGetPlotPosition(int plotIndex, out Vector3 position)
        {
            FarmPlotView view;
            if (!_plotViews.TryGetValue(plotIndex, out view) || view == null)
            {
                RefreshPlotViewMap();
                _plotViews.TryGetValue(plotIndex, out view);
            }

            if (view != null)
            {
                position = view.transform.position;
                return true;
            }

            position = default(Vector3);
            return false;
        }

        private void Update()
        {
            AudioOutputGate.Apply();
            UpdateAmbienceFade();
            ResumeAmbienceIfNeeded();
            _farmBinder.Tick(HandleFarmSfx);
            UpdateTimeWarnings();
            _dungeonBinder.Tick(HandleDungeonAdopted, HandleDungeonActiveChanged, HandleDungeonFloorChanged);
            UpdateDeepLayer();
        }

        /// <summary>
        /// When the global kill switch is turned back on, resume the logical ambience loop that was
        /// adopted/crossfaded while muted (one-shots stay one-shot; deep layer resumes in UpdateDeepLayer).
        /// </summary>
        private void ResumeAmbienceIfNeeded()
        {
            if (!AmbienceLoopsEnabled)
            {
                return;
            }

            if (_activeStarted && _active != null && _active.clip != null && !_active.isPlaying && !AudioOutputGate.IsMuted)
            {
                _active.Play();
            }
        }

        private void UpdateTimeWarnings()
        {
            DayNightCycle cycle = _cycle;
            if (cycle == null || !cycle.IsSpawned)
            {
                return;
            }

            _timeTracker.Update(cycle.DayNumber, cycle.CurrentPhase, cycle.PhaseRemainingSeconds, AudioSettingsStore.CountdownTickEnabled, RequestSfx);
        }

        private void UpdateAmbienceFade()
        {
            if (_active == null)
            {
                return;
            }

            float target = TargetAmbienceVolume;
            if (_fadeDuration <= 0f)
            {
                _active.volume = target;
                return;
            }

            _fadeElapsed += Time.deltaTime;
            float k = Mathf.Clamp01(_fadeElapsed / _fadeDuration);
            _active.volume = target * k;
            if (_fadingOut != null)
            {
                _fadingOut.volume = _fadingOutStartVolume * (1f - k);
            }

            if (k >= 1f)
            {
                if (_fadingOut != null)
                {
                    _fadingOut.Stop();
                    _fadingOut.volume = 0f;
                    _fadingOut = null;
                }

                _fadeDuration = 0f;
            }
        }

        private void HandleFarmSfx(SfxId id, int plotIndex)
        {
            if (id == SfxId.FarmGrowDawn && TryGetPlotPosition(plotIndex, out Vector3 position))
            {
                // FARM_Grow_Dawn is positional: play at the plot's FarmPlotView (SoundDesignDoc §4 C, Phase B).
                RequestSfxAt(id, position);
                return;
            }

            RequestSfx(id);
        }

        private void RequestSfx(SfxId id)
        {
            SfxRequestCount++;
            LastRequestedSfx = id;
            LastRequestWas3D = false;
            Action<SfxId> handler = SfxRequested;
            if (handler != null)
            {
                handler(id);
            }

            Sfx.Play2D(id);
        }

        private void RequestSfxAt(SfxId id, Vector3 position)
        {
            SfxRequestCount++;
            LastRequestedSfx = id;
            LastRequestWas3D = true;
            Action<SfxId> handler = SfxRequested;
            if (handler != null)
            {
                handler(id);
            }

            Sfx.PlayAt(id, position);
        }

        private void RequestDelayedSfx(SfxId id, float delaySeconds)
        {
            SfxRequestCount++;
            LastRequestedSfx = id;
            LastRequestWas3D = false;
            Action<SfxId> handler = SfxRequested;
            if (handler != null)
            {
                handler(id);
            }

            Sfx.Play2D(id, 1f, delaySeconds);
        }
    }
}
