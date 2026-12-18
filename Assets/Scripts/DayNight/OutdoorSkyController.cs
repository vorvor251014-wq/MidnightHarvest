using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Outdoor sky presentation for the open home zone (Coop_Test): swaps the skybox material and
    /// blends the sun / moon directional lights, stars and night lantern lights with the replicated
    /// DayNightCycle phase, mirroring the transition timing of DayNightAtmosphere.
    /// Self-binds to the spawned DayNightCycle (no bootstrap change needed).
    /// </summary>
    public sealed class OutdoorSkyController : MonoBehaviour
    {
        [SerializeField] private Light sun;
        [SerializeField] private Light moon;
        [SerializeField] private GameObject stars;
        [SerializeField] private Material skyDay;
        [SerializeField] private Material skyNight;
        [SerializeField] private Light[] nightLights = new Light[0];
        [SerializeField] private float transitionSeconds = 2f;
        [SerializeField] private float daySunIntensity = 1.35f;
        [SerializeField] private float nightMoonIntensity = 0.32f;
        [SerializeField] private float nightLightScale = 1f;
        [SerializeField] private float dayLightScale = 0.3f;

        private DayNightCycle _cycle;
        private float[] _nightBase;
        private float _blend = 1f; // 1 = day, 0 = night
        private float _target = 1f;
        private bool _transitioning;

        public float Blend => _blend;

        private void Awake()
        {
            CaptureNightLights();
            ApplyBlend(_blend);
        }

        private void OnDestroy()
        {
            Unbind();
        }

        public void Configure(Light sunTarget, Light moonTarget, GameObject starsTarget,
            Material skyDayMaterial, Material skyNightMaterial, Light[] nightLanterns, float seconds)
        {
            sun = sunTarget;
            moon = moonTarget;
            stars = starsTarget;
            skyDay = skyDayMaterial;
            skyNight = skyNightMaterial;
            nightLights = nightLanterns ?? new Light[0];
            transitionSeconds = Mathf.Max(0f, seconds);
            CaptureNightLights();
            ApplyBlend(_blend);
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
            _target = phase == DayNightPhase.Day ? 1f : 0f;
            _blend = _target;
            _transitioning = false;
            ApplyBlend(_blend);
        }

        public void SetTarget(DayNightPhase phase)
        {
            _target = phase == DayNightPhase.Day ? 1f : 0f;
            if (Mathf.Abs(_target - _blend) > 0.0001f && transitionSeconds > 0f)
            {
                _transitioning = true;
                return;
            }

            _blend = _target;
            _transitioning = false;
            ApplyBlend(_blend);
        }

        private void Update()
        {
            if (_cycle == null)
            {
                foreach (DayNightCycle candidate in FindObjectsByType<DayNightCycle>(FindObjectsSortMode.None))
                {
                    if (candidate != null && candidate.IsSpawned)
                    {
                        Bind(candidate);
                        break;
                    }
                }
            }

            if (!_transitioning)
            {
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            float step = transitionSeconds <= 0f ? 1f : dt / transitionSeconds;
            _blend = Mathf.MoveTowards(_blend, _target, step);
            ApplyBlend(_blend);
            if (Mathf.Abs(_blend - _target) <= 0.0001f)
            {
                _blend = _target;
                _transitioning = false;
            }
        }

        private void ApplyBlend(float blend)
        {
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blend));
            if (skyDay != null && skyNight != null)
            {
                RenderSettings.skybox = blend >= 0.5f ? skyDay : skyNight;
            }

            if (sun != null)
            {
                sun.intensity = Mathf.Lerp(0f, daySunIntensity, t);
                sun.enabled = sun.intensity > 0.001f;
            }

            if (moon != null)
            {
                moon.intensity = Mathf.Lerp(nightMoonIntensity, 0f, t);
                moon.enabled = moon.intensity > 0.001f;
            }

            if (stars != null)
            {
                stars.SetActive(blend < 0.5f);
            }

            if (nightLights != null && _nightBase != null)
            {
                float scale = Mathf.Lerp(nightLightScale, dayLightScale, t);
                for (int i = 0; i < nightLights.Length && i < _nightBase.Length; i++)
                {
                    if (nightLights[i] != null)
                    {
                        nightLights[i].intensity = _nightBase[i] * scale;
                    }
                }
            }
        }

        private void CaptureNightLights()
        {
            _nightBase = new float[nightLights != null ? nightLights.Length : 0];
            for (int i = 0; i < _nightBase.Length; i++)
            {
                _nightBase[i] = nightLights[i] != null ? nightLights[i].intensity : 0f;
            }
        }
    }
}
