using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Lightweight locked-field visual for the 10 new fields (Fields 2..11, 0-based field index
    /// 1..10): one dark cover + sign per field instead of per-square LockOverlays (keeps the
    /// 184-square board renderer-light). The cover is shown while the field is locked and hidden
    /// as soon as the server-replicated FarmManager reports the field unlocked.
    /// </summary>
    public sealed class FarmFieldCoverView : MonoBehaviour
    {
        [SerializeField] private int fieldIndex = 1;
        [SerializeField] private GameObject coverRoot;

        private FarmManager _farm;
        private bool _applied;
        private bool _visible;

        public int FieldIndex => fieldIndex;

        /// <summary>True while the cover is shown (field locked or no farm bound).</summary>
        public bool IsCoverVisible => coverRoot != null ? coverRoot.activeSelf : false;

        public FarmManager BoundFarm => _farm;

        public void Configure(int index, GameObject root)
        {
            fieldIndex = index;
            coverRoot = root;
            _applied = false;
            Apply(_farm != null && _farm.IsSpawned ? _farm.IsFieldUnlocked(fieldIndex) : false);
        }

        public void Bind(FarmManager farm)
        {
            _farm = farm;
            _applied = false;
            bool unlocked = _farm != null && _farm.IsSpawned && _farm.IsFieldUnlocked(fieldIndex);
            Apply(unlocked);
        }

        public void Unbind()
        {
            _farm = null;
            _applied = false;
            Apply(false);
        }

        private void Update()
        {
            if (_farm == null || !_farm.IsSpawned)
            {
                Apply(false);
                return;
            }

            Apply(_farm.IsFieldUnlocked(fieldIndex));
        }

        private void Apply(bool unlocked)
        {
            bool show = !unlocked;
            if (_applied && _visible == show)
            {
                return;
            }

            _applied = true;
            _visible = show;
            if (coverRoot != null && coverRoot.activeSelf != show)
            {
                coverRoot.SetActive(show);
            }
        }
    }
}
