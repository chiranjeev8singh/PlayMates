namespace PlayMates
{
    /// <summary>
    /// Echo's tunes, in plain C# (no Unity), so they can be tested and later synced: a seed makes the
    /// same tune on every board. A tune is a list of tile numbers; each step of a round plays one
    /// more note of the same tune.
    /// </summary>
    public static class EchoTune
    {
        /// <summary>
        /// A tune of <paramref name="length"/> notes over <paramref name="tiles"/> tiles. The same tile
        /// never plays three times in a row (that is hard to count, not hard to remember).
        /// </summary>
        public static int[] Make(int seed, int length, int tiles = 4)
        {
            var rnd = new System.Random(seed);
            var tune = new int[length];
            for (int k = 0; k < length; k++)
            {
                int t;
                do t = rnd.Next(tiles);
                while (k >= 2 && t == tune[k - 1] && t == tune[k - 2]);
                tune[k] = t;
            }
            return tune;
        }

        /// <summary>The seed for a round, so a match can be rebuilt from one number and the round count.</summary>
        public static int RoundSeed(int matchSeed, int round) => unchecked(matchSeed * 31 + round * 7919 + 17);
    }
}
