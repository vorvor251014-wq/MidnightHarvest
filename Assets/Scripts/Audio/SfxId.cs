namespace ChromaDemo
{
    /// <summary>
    /// Stable identifiers for the procedural sound effects of Midnight Harvest
    /// (SoundDesignDoc §4, Phase A = P0 sounds only). Values are grouped by category and
    /// reserved for future network playback, so never renumber an existing id.
    /// </summary>
    public enum SfxId
    {
        None = 0,

        // A. Ambience (looping beds, driven by AudioDirector)
        AmbDayBed = 1,
        AmbNightBed = 2,
        AmbDungeonBed = 3,
        AmbDungeonDeep = 4,

        // C. Farm (P0 + Phase B)
        FarmSow = 10,
        FarmWater = 11,
        FarmFertilize = 12,
        FarmHarvest = 13,
        FarmGrowDawn = 14,
        FarmDenied = 15,

        // E. Player movement (P0)
        PlayerFootstepWalk = 20,
        PlayerFootstepSprint = 21,
        PlayerJump = 22,
        PlayerLand = 23,

        // D. UI (P0 + Phase B)
        UiClick = 30,
        UiHover = 31,
        UiConfirm = 32,
        UiBack = 33,
        UiError = 34,
        UiPanelOpen = 35,
        UiPanelClose = 36,
        UiNotification = 37,

        // B. Time signals (Phase B)
        TimeWarning60 = 40,
        TimeWarning30 = 41,
        TimeCountdownTick = 42,
        TimeDayToNightSwell = 43,
        TimeNewDaySting = 44,

        // G. Dungeon (Plan 6 audio hook)
        DngStairsDescend = 50,
        DngStairsAscend = 51,
        DngExitWhoosh = 52,
        DngRelicPickup = 53,

        // H. Melee combat (Plan 7 audio hook: player left-click attack / punch hit)
        CombatSwing = 60,
        CombatHit = 61,
    }
}
