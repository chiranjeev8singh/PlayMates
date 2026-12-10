using System;

namespace PlayMates.Logic
{
    /// <summary>How a Stack Up drop landed.</summary>
    public enum DropKind
    {
        Perfect,   // lined up (near enough): nothing is cut and the block grows back a little
        Slice,     // the overhang is cut off; what's left is the new top
        Saved,     // missed the tower, but a forgiving (KID / Easy) drop keeps a thin sliver
        Miss,      // missed the tower: it falls, and that tower is finished
    }

    /// <summary>The result of one drop: the new top block, and the piece that was cut off (to tumble away).</summary>
    public struct DropResult
    {
        public DropKind Kind;
        /// <summary>The new top block's centre and width (width 0 on a miss).</summary>
        public float X, Width;
        /// <summary>The piece that falls away, if any (width 0 when nothing is cut).</summary>
        public float CutX, CutWidth;
    }

    /// <summary>
    /// The maths of Stack Up, kept free of Unity so it can be tested (and run by a Wi-Fi host later).
    /// Blocks are 1-D: a centre x and a width, in whatever units the board uses.
    /// </summary>
    public static class StackRules
    {
        /// <summary>A perfect drop gives back this much of the start width, per step of the combo.</summary>
        public const float GrowBack = 0.08f;
        /// <summary>The combo stops adding grow-back after this many perfects in a row.</summary>
        public const int MaxComboSteps = 3;

        /// <summary>
        /// Drop a block (centre <paramref name="x"/>, width <paramref name="w"/>) onto the tower's top
        /// block (<paramref name="topX"/>, <paramref name="topW"/>).
        /// </summary>
        /// <param name="perfectWindow">How far off centre still counts as perfect.</param>
        /// <param name="startWidth">The first block's width: a perfect drop never grows past it.</param>
        /// <param name="combo">Perfects in a row, counting this one if it is perfect (1 for a first perfect).</param>
        /// <param name="forgiving">KID / Easy: a miss (or a sliver thinner than <paramref name="minWidth"/>)
        /// keeps a <paramref name="minWidth"/> block on the edge it fell past, instead of ending the tower.</param>
        public static DropResult Drop(float topX, float topW, float x, float w, float perfectWindow,
            float startWidth, int combo, bool forgiving, float minWidth)
        {
            var r = new DropResult();
            if (Math.Abs(x - topX) <= perfectWindow)
            {
                r.Kind = DropKind.Perfect;
                r.X = topX;   // snapped onto the block below
                int steps = Math.Max(1, Math.Min(combo, MaxComboSteps));
                r.Width = Math.Min(startWidth, Math.Max(w, topW) + startWidth * GrowBack * steps);
                return r;
            }

            float left = Math.Max(x - w / 2, topX - topW / 2);
            float right = Math.Min(x + w / 2, topX + topW / 2);
            float overlap = right - left;
            float side = x >= topX ? 1f : -1f;   // which way the block overhangs

            if (overlap > 0 && (!forgiving || overlap >= minWidth))
            {
                r.Kind = DropKind.Slice;
                r.X = (left + right) / 2;
                r.Width = overlap;
                // The overhang: from the cut edge to the block's outer edge.
                float outer = x + side * w / 2, cut = side > 0 ? right : left;
                r.CutWidth = Math.Abs(outer - cut);
                r.CutX = (outer + cut) / 2;
                return r;
            }

            if (forgiving)
            {
                // A sliver at the edge it fell past, so a small player's tower keeps going.
                r.Kind = DropKind.Saved;
                r.Width = Math.Min(minWidth, topW);
                r.X = topX + side * (topW - r.Width) / 2;
                r.CutWidth = Math.Max(0, w - r.Width);
                r.CutX = x + side * r.Width / 2;
                return r;
            }

            r.Kind = DropKind.Miss;
            r.CutX = x;
            r.CutWidth = w;
            return r;
        }

        /// <summary>
        /// Where the sliding block's centre is: a ping-pong from -<paramref name="half"/> to
        /// +<paramref name="half"/> and back. One unit of <paramref name="phase"/> is one sweep across.
        /// </summary>
        public static float SlideX(float phase, float half)
        {
            float p = phase % 2f;
            if (p < 0) p += 2f;
            float t = p < 1f ? p : 2f - p;
            return -half + 2f * half * t;
        }
    }
}
