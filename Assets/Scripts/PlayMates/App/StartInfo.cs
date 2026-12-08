namespace PlayMates
{
    /// <summary>
    /// Everything one phone needs to build its side of a Wi-Fi round, from the host's lobby and Start.
    /// The host's game runs every seat; a joiner's is a puppet showing its own seat.
    /// </summary>
    public sealed class StartInfo
    {
        /// <summary>The game being played (Whack-a-Mole: the only Wi-Fi game).</summary>
        public GameInfo Game;
        public bool IsHost;
        public int Players;
        /// <summary>The seat this phone shows and plays (0 on the host).</summary>
        public int MySeat;
        public int Difficulty;
        /// <summary>2v2, as the host chose it (only ever with 4 players).</summary>
        public bool Teams;
        /// <summary>Each seat's level as <see cref="SeatLevels"/> values; a bot seat is <see cref="SeatLevels.Bot"/>.</summary>
        public int[] Levels;
        /// <summary>Host only: the seats played on other phones.</summary>
        public bool[] Remote;
        /// <summary>When the countdown's "3" shows, in this phone's NetClock time.</summary>
        public double CountdownAt;
        /// <summary>The host's name ("Waiting for ‹host›…").</summary>
        public string HostName;
        /// <summary>Each seat's name from the lobby ("Bot" for a bot).</summary>
        public string[] Names;
    }
}
