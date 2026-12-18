using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// DAYNIGHT-PLACEHOLDER: plays a procedural bell/chime when the day/night phase actually
    /// changes (never on join/bind). Plan 10 replaces the clips with real audio assets.
    /// </summary>
    public sealed class DayNightBell : MonoBehaviour
    {
        [SerializeField] private AudioSource audioSource;
        [SerializeField, Range(0f, 1f)] private float volume = 0.8f;

        private DayNightCycle _cycle;
        private AudioClip _nightBell;
        private AudioClip _dawnChime;

        public int PlayCount { get; private set; }
        public AudioClip LastClip { get; private set; }

        private void Awake()
        {
            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;
            }
        }

        private void OnDestroy()
        {
            Unbind();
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
        }

        public void Unbind()
        {
            if (_cycle != null)
            {
                _cycle.PhaseChanged -= HandlePhaseChanged;
                _cycle = null;
            }
        }

        private void HandlePhaseChanged(DayNightChange change)
        {
            PlayFor(change);
        }

        public void PlayFor(DayNightChange change)
        {
            AudioClip clip;
            if (change.NewPhase == DayNightPhase.Night)
            {
                if (_nightBell == null)
                {
                    _nightBell = BellTone.CreateNightBell();
                }

                clip = _nightBell;
            }
            else
            {
                if (_dawnChime == null)
                {
                    _dawnChime = BellTone.CreateDawnChime();
                }

                clip = _dawnChime;
            }

            if (audioSource == null)
            {
                audioSource = gameObject.AddComponent<AudioSource>();
            }

            audioSource.PlayOneShot(clip, volume);
            LastClip = clip;
            PlayCount++;
        }
    }
}
