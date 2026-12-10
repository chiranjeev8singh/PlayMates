using System;

namespace PlayMates.Logic
{
    /// <summary>
    /// The rules of Hot Potato that don't need Unity: how long a fresh bomb's fuse is, who "next
    /// clockwise" is, and who a swipe is aimed at. Seats are found by where their zones sit on screen,
    /// because seat numbers don't run clockwise (P1 bottom-left, P2 bottom-right, P3 top-right, P4 top-left).
    /// </summary>
    public static class PotatoRules
    {
        /// <summary>From this many seconds in, every fuse is short (sudden death).</summary>
        public const float SuddenDeathAt = 40f;

        /// <summary>
        /// The fuse (seconds) of a bomb lit <paramref name="elapsed"/> seconds into the round. The range
        /// shrinks as the round goes on, so a round can't drag: by <see cref="SuddenDeathAt"/> it is 2–4 s.
        /// <paramref name="difficulty"/>: 0 easy (longer fuses), 1 normal (5–14 s), 2 hard (as short as 2 s).
        /// <paramref name="roll"/> is a random number in [0, 1).
        /// </summary>
        public static float FuseSeconds(float elapsed, int difficulty, double roll)
        {
            float lo, hi, sdLo, sdHi;
            switch (difficulty)
            {
                case 0: lo = 6f; hi = 15f; sdLo = 3f; sdHi = 5f; break;
                case 2: lo = 3f; hi = 12f; sdLo = 2f; sdHi = 3f; break;
                default: lo = 5f; hi = 14f; sdLo = 2f; sdHi = 4f; break;
            }
            float k = Math.Max(0f, Math.Min(1f, elapsed / SuddenDeathAt));
            float a = lo + (sdLo - lo) * k, b = hi + (sdHi - hi) * k;
            double r = Math.Max(0.0, Math.Min(1.0, roll));
            return (float)(a + (b - a) * r);
        }

        /// <summary>
        /// The next seat clockwise (as seen looking down at the screen) from <paramref name="from"/>,
        /// skipping seats that are out. <paramref name="angle"/>: each seat's direction from the screen's
        /// centre, in radians (counter-clockwise from +x). Returns <paramref name="from"/> if nobody else is in.
        /// </summary>
        public static int NextClockwise(int from, float[] angle, bool[] inPlay)
        {
            int best = from;
            double bestTurn = double.MaxValue;
            for (int q = 0; q < angle.Length; q++)
            {
                if (q == from || !inPlay[q]) continue;
                double turn = angle[from] - angle[q];   // clockwise turn = the angle going down
                while (turn <= 1e-6) turn += Math.PI * 2;
                while (turn > Math.PI * 2 + 1e-6) turn -= Math.PI * 2;
                if (turn < bestTurn) { bestTurn = turn; best = q; }
            }
            return best;
        }

        /// <summary>
        /// The seat a swipe (<paramref name="dx"/>, <paramref name="dy"/>, screen space) from
        /// <paramref name="from"/> points at most nearly: the one whose centre (<paramref name="x"/>,
        /// <paramref name="y"/>) lies closest to the swipe's direction. Returns -1 if no seat that is in
        /// lies within <paramref name="minCos"/> (the cosine of the widest angle allowed) of it.
        /// </summary>
        public static int Aim(int from, float dx, float dy, float[] x, float[] y, bool[] inPlay, float minCos = 0.3f)
        {
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-6) return -1;
            int best = -1;
            double bestCos = minCos;
            for (int q = 0; q < x.Length; q++)
            {
                if (q == from || !inPlay[q]) continue;
                double ox = x[q] - x[from], oy = y[q] - y[from];
                double ol = Math.Sqrt(ox * ox + oy * oy);
                if (ol < 1e-6) continue;
                double cos = (ox * dx + oy * dy) / (ol * len);
                if (cos > bestCos) { bestCos = cos; best = q; }
            }
            return best;
        }
    }
}
