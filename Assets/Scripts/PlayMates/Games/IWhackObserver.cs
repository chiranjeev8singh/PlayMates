namespace PlayMates
{
    /// <summary>
    /// Hears what happens on the host's Whack-a-Mole boards, so Wi-Fi play can tell each joiner's
    /// phone about its own board. Each call names the seat whose board it happened on.
    /// </summary>
    public interface IWhackObserver
    {
        /// <summary>A critter popped up in <paramref name="hole"/> (team: hat owner, -1 none, -2 decoy).</summary>
        void Pop(int seat, int hole, Icons.Critter kind, int team, int ticks);
        /// <summary>It sank; <paramref name="grace"/> false when another seat took it (no late bop).</summary>
        void Duck(int seat, int hole, bool grace);
        /// <summary>A first bop cracked a steel helmet.</summary>
        void Dent(int seat, int hole);
        /// <summary>A bop knocked it out, for <paramref name="points"/>.</summary>
        void Whack(int seat, int hole, Icons.Critter kind, int team, int points);
        /// <summary>A tap on an empty hole.</summary>
        void Miss(int seat, int hole);
        /// <summary>Scores, the timer or a streak changed.</summary>
        void Hud();
        /// <summary>A mischief mole sent a bomb from one seat to another.</summary>
        void Bomb(int from, int to);
    }
}
