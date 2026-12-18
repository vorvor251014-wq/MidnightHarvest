namespace ChromaDemo
{
    /// <summary>
    /// Hidden-ending state for Midnight Harvest (Plan 8). None = ending not claimed this run;
    /// RoyalBlade = a player claimed the royal blade at the floor-5 altar after the boss fell.
    /// </summary>
    public enum GameEnding : byte
    {
        None = 0,
        RoyalBlade = 1,
    }
}
