namespace ChromaDemo
{
    /// <summary>
    /// High-level game flow phase owned by LobbyManager (Plan 6.5).
    /// Lobby = waiting room (day/night clock paused), Playing = a round is running,
    /// GameOver = farm seized overlay; everyone returns to Lobby afterwards.
    /// </summary>
    public enum LobbyPhase : byte
    {
        Lobby = 0,
        Playing = 1,
        GameOver = 2,
        Ending = 3,
    }

    /// <summary>Result codes for server-side lobby actions.</summary>
    public enum LobbyActionResult : byte
    {
        Ok = 0,
        NotServer = 1,
        NotInLobby = 2,
        MissingManagers = 3,
    }
}
