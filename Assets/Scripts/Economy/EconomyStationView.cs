using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Marker component for an economy station in the greybox world (Plan 4). Sits on the station's
    /// collider object; EconomyInteractor reads Kind to resolve the contextual prompt.
    /// </summary>
    public sealed class EconomyStationView : MonoBehaviour
    {
        [SerializeField] private EconomyStationKind kind = EconomyStationKind.None;

        public EconomyStationKind Kind => kind;

        public void Configure(EconomyStationKind stationKind)
        {
            kind = stationKind;
        }
    }
}
