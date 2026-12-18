using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// DAYNIGHT-PLACEHOLDER: blends RenderSettings ambient/fog and the scene's lights between a
    /// warm day preset and the dark night preset. Plan 10 replaces these presets with real art.
    /// </summary>
    public sealed class DayNightAtmosphere : MonoBehaviour
    {
        public struct AtmosphereState
        {
            public Color Ambient;
            public Color FogColor;
            public float FogDensity;
            public float LightIntensityScale;
        }

        public const float DefaultTransitionSeconds = 2f;

        [SerializeField] private Light[] lights = new Light[0];
        [SerializeField] private float transitionSeconds = DefaultTransitionSeconds;
        // Open-air home zone: skybox material swapped between day and night (optional; null keeps
        // the scene skybox untouched, e.g. inside the closed dungeon rooms / isolated tests).
        [SerializeField] private Material daySkybox;
        [SerializeField] private Material nightSkybox;

        private float[] _baseIntensities;
        private Color _baseAmbient;
        private Color _baseFogColor;
        private float _baseFogDensity;
        private Material _baseSkybox;
        private bool _hasBaseline;
        private DayNightCycle _cycle;
        private bool _bound;
        private float _blend = 1f;
        private float _targetBlend = 1f;
        private bool _transitioning;

        public float TransitionSeconds
        {
            get => transitionSeconds;
            set => transitionSeconds = Mathf.Max(0f, value);
        }

        public float Blend => _blend;

        public AtmosphereState AppliedState { get; private set; }

        public int ConfiguredLightCount => lights != null ? lights.Length : 0;

        public static AtmosphereState StateFor(DayNightPhase phase)
        {
            if (phase == DayNightPhase.Day)
            {
                return new AtmosphereState
                {
                    Ambient = new Color(0.42f, 0.36f, 0.28f),
                    FogColor = new Color(0.32f, 0.27f, 0.20f),
                    FogDensity = 0.008f,
                    LightIntensityScale = 1.25f,
                };
            }

            return new AtmosphereState
            {
                Ambient = new Color(0.10f, 0.105f, 0.14f),
                FogColor = new Color(0.015f, 0.017f, 0.025f),
                FogDensity = 0.015f,
                LightIntensityScale = 0.65f,
            };
        }

        public static AtmosphereState Lerp(in AtmosphereState from, in AtmosphereState to, float t)
        {
            t = Mathf.Clamp01(t);
            return new AtmosphereState
            {
                Ambient = Color.Lerp(from.Ambient, to.Ambient, t),
                FogColor = Color.Lerp(from.FogColor, to.FogColor, t),
                FogDensity = Mathf.Lerp(from.FogDensity, to.FogDensity, t),
                LightIntensityScale = Mathf.Lerp(from.LightIntensityScale, to.LightIntensityScale, t),
            };
        }

        private void Awake()
        {
            CaptureBaseline();
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(Light[] targetLights, float seconds)
        {
            Unbind();
            RestoreBaseline();
            lights = targetLights ?? new Light[0];
            TransitionSeconds = seconds;
            CaptureBaseline();
        }

        public void Bind(DayNightCycle cycle)
        {
            if (_cycle == cycle)
            {
                return;
            }

            Unbind();
            if (cycle == null)
            {
                return;
            }

            _cycle = cycle;
            _bound = true;
            _cycle.PhaseChanged += HandlePhaseChanged;
            _cycle.StateReset += HandleStateReset;
            SnapTo(cycle.CurrentPhase);
        }

        public void Unbind()
        {
            if (_cycle != null)
            {
                _cycle.PhaseChanged -= HandlePhaseChanged;
                _cycle.StateReset -= HandleStateReset;
            }

            _cycle = null;
            if (_bound)
            {
                _bound = false;
                RestoreBaseline();
            }

            _transitioning = false;
        }

        private void HandlePhaseChanged(DayNightChange change)
        {
            SetTarget(change.NewPhase);
        }

        private void HandleStateReset()
        {
            if (_cycle != null)
            {
                SnapTo(_cycle.CurrentPhase);
            }
        }

        public void SnapTo(DayNightPhase phase)
        {
            _targetBlend = phase == DayNightPhase.Day ? 1f : 0f;
            _blend = _targetBlend;
            _transitioning = false;
            ApplyBlend(_blend);
        }

        public void SetTarget(DayNightPhase phase)
        {
            _targetBlend = phase == DayNightPhase.Day ? 1f : 0f;
            if (Mathf.Abs(_targetBlend - _blend) > 0.0001f && TransitionSeconds > 0f)
            {
                _transitioning = true;
                return;
            }

            _blend = _targetBlend;
            _transitioning = false;
            ApplyBlend(_blend);
        }

        private void Update()
        {
            if (!_transitioning)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float step = TransitionSeconds <= 0f ? 1f : dt / TransitionSeconds;
            _blend = Mathf.MoveTowards(_blend, _targetBlend, step);
            ApplyBlend(_blend);
            if (Mathf.Abs(_blend - _targetBlend) <= 0.0001f)
            {
                _blend = _targetBlend;
                _transitioning = false;
            }
        }

        private void ApplyBlend(float blend)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blend));
            AtmosphereState state = Lerp(StateFor(DayNightPhase.Night), StateFor(DayNightPhase.Day), t);
            AppliedState = state;
            RenderSettings.ambientLight = state.Ambient;
            RenderSettings.fogColor = state.FogColor;
            RenderSettings.fogDensity = state.FogDensity;
            if (daySkybox != null && nightSkybox != null)
            {
                Material sky = blend >= 0.5f ? daySkybox : nightSkybox;
                if (RenderSettings.skybox != sky)
                {
                    RenderSettings.skybox = sky;
                }
            }

            if (lights != null && _baseIntensities != null)
            {
                for (int i = 0; i < lights.Length && i < _baseIntensities.Length; i++)
                {
                    if (lights[i] != null)
                    {
                        lights[i].intensity = _baseIntensities[i] * state.LightIntensityScale;
                    }
                }
            }
        }

        private void CaptureBaseline()
        {
            _baseAmbient = RenderSettings.ambientLight;
            _baseFogColor = RenderSettings.fogColor;
            _baseFogDensity = RenderSettings.fogDensity;
            _baseSkybox = RenderSettings.skybox;
            _baseIntensities = new float[lights != null ? lights.Length : 0];
            for (int i = 0; i < _baseIntensities.Length; i++)
            {
                _baseIntensities[i] = lights[i] != null ? lights[i].intensity : 0f;
            }

            _hasBaseline = true;
        }

        public void RestoreBaseline()
        {
            if (!_hasBaseline)
            {
                return;
            }

            RenderSettings.ambientLight = _baseAmbient;
            RenderSettings.fogColor = _baseFogColor;
            RenderSettings.fogDensity = _baseFogDensity;
            if (daySkybox != null && nightSkybox != null)
            {
                RenderSettings.skybox = _baseSkybox;
            }

            if (lights != null && _baseIntensities != null)
            {
                for (int i = 0; i < lights.Length && i < _baseIntensities.Length; i++)
                {
                    if (lights[i] != null)
                    {
                        lights[i].intensity = _baseIntensities[i];
                    }
                }
            }
        }
    }
}
