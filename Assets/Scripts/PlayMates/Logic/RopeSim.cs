using System;

namespace PlayMates.Logic
{
    /// <summary>
    /// Tug of War's rope, free of Unity so it can be tested (and run by a Wi-Fi host later).
    /// Two sides: 0 pulls the knot down to -1 (the bottom line), 1 pulls it up to +1 (the top line).
    /// Every counted tap adds its weight to the side's pull, which fades over <see cref="Decay"/> seconds,
    /// so a steady rhythm keeps the pull up and stopping lets it drain away. The knot's speed follows the
    /// difference in pull (smoothed), with a gentle spring back toward the middle.
    /// A player's taps closer together than <see cref="MinTapGap"/> (faster than ~9 a second) add nothing.
    /// </summary>
    public sealed class RopeSim
    {
        public const float MinTapGap = 1f / 9f;

        /// <summary>-1 at the bottom line, 0 in the middle, +1 at the top line.</summary>
        public float Knot { get; private set; }
        /// <summary>Knot speed, in line distances per second (positive is up).</summary>
        public float Velocity { get; private set; }
        /// <summary>Each side's current pull.</summary>
        public readonly float[] Pull = new float[2];

        /// <summary>Knot speed per unit of pull difference.</summary>
        public float Gain = 0.12f;
        /// <summary>Pull back toward the middle, per second, per unit of knot offset. Keep it well under
        /// <see cref="Gain"/>: a side needs a lead of Spring / Gain pull to hold the knot at its line.</summary>
        public float Spring = 0.05f;
        /// <summary>Seconds for a side's pull to fade (time constant).</summary>
        public float Decay = 0.5f;
        /// <summary>How fast the knot's speed catches up with the pull (per second).</summary>
        public float Smooth = 8f;

        readonly float[] lastTap;
        float clock;

        /// <param name="players">How many tappers (seats, plus any bots) will call <see cref="Tap"/>.</param>
        public RopeSim(int players)
        {
            lastTap = new float[players];
            for (int i = 0; i < players; i++) lastTap[i] = -1f;
        }

        /// <summary>A tap by <paramref name="player"/> pulling for <paramref name="side"/>. Returns false
        /// (and adds nothing) if it came too soon after that player's last counted tap.</summary>
        public bool Tap(int player, int side, float weight = 1f)
        {
            if (clock - lastTap[player] < MinTapGap - 1e-4f) return false;
            lastTap[player] = clock;
            Pull[side] += weight;
            return true;
        }

        /// <summary>Advance the rope by <paramref name="dt"/> seconds.</summary>
        public void Step(float dt)
        {
            if (dt <= 0) return;
            clock += dt;
            float fade = (float)Math.Exp(-dt / Decay);
            Pull[0] *= fade;
            Pull[1] *= fade;
            float target = Gain * (Pull[1] - Pull[0]) - Spring * Knot;
            Velocity += (target - Velocity) * Math.Min(1f, Smooth * dt);
            Knot = Math.Max(-1f, Math.Min(1f, Knot + Velocity * dt));
        }

        /// <summary>The side that has dragged the knot over its line, or -1.</summary>
        public int Winner => Knot <= -1f ? 0 : Knot >= 1f ? 1 : -1;

        /// <summary>How far the knot is toward <paramref name="side"/>'s line, 0–100 (any lead shows as at least 1).</summary>
        public int Progress(int side)
        {
            float toward = side == 0 ? -Knot : Knot;
            if (toward <= 0) return 0;
            return Math.Max(1, Math.Min(100, (int)Math.Ceiling(toward * 100f - 1e-3f)));
        }
    }
}
