using UnityEngine;

namespace ChromaDemo
{
    /// <summary>
    /// Marker for the home workbench (Midnight Harvest — Plan 8). Lives on the root of
    /// Assets/Resources/Crafting/CraftingTable.prefab together with a BoxCollider; the owner-only
    /// interaction driver reads it through CraftingStationController. Placement is manual
    /// (Mode A) — see the plan's Placement Checklist.
    /// </summary>
    public sealed class CraftingTableView : MonoBehaviour
    {
        [SerializeField] private string stationId = "workbench";

        public string StationId => string.IsNullOrEmpty(stationId) ? "workbench" : stationId;

        public void Configure(string newStationId)
        {
            stationId = string.IsNullOrEmpty(newStationId) ? "workbench" : newStationId;
        }
    }
}
