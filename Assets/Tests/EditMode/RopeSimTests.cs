using NUnit.Framework;
using PlayMates.Logic;

namespace PlayMates.Logic.Tests
{
    public class RopeSimTests
    {
        /// <summary>Run the rope for <paramref name="seconds"/>, with each side tapping at its own rate.</summary>
        static void Run(RopeSim rope, float seconds, float bottomRate, float topRate, int bottomPlayer = 0, int topPlayer = 1)
        {
            const float dt = 1f / 120f;
            float nb = 0, nt = 0;
            for (float t = 0; t < seconds; t += dt)
            {
                rope.Step(dt);
                nb += bottomRate * dt;
                nt += topRate * dt;
                if (nb >= 1) { nb -= 1; rope.Tap(bottomPlayer, 0); }
                if (nt >= 1) { nt -= 1; rope.Tap(topPlayer, 1); }
                if (rope.Winner >= 0) return;
            }
        }

        [Test]
        public void Taps_faster_than_nine_a_second_add_nothing()
        {
            var rope = new RopeSim(2);
            Assert.IsTrue(rope.Tap(0, 0));
            rope.Step(0.05f);
            Assert.IsFalse(rope.Tap(0, 0));      // too soon
            Assert.IsTrue(rope.Tap(1, 1));       // someone else may tap
            rope.Step(0.07f);
            Assert.IsTrue(rope.Tap(0, 0));       // 0.12 s after the first
        }

        [Test]
        public void The_harder_side_drags_the_knot_over_its_line()
        {
            var rope = new RopeSim(2);
            Run(rope, 30f, 8f, 5f);
            Assert.AreEqual(0, rope.Winner);
            Assert.AreEqual(100, rope.Progress(0));
            Assert.AreEqual(0, rope.Progress(1));

            var up = new RopeSim(2);
            Run(up, 30f, 0f, 7f);
            Assert.AreEqual(1, up.Winner);
        }

        [Test]
        public void Mashing_past_the_cap_is_no_better_than_nine_a_second()
        {
            // The most pull one player can hold: a tap every MinTapGap, each fading with Decay.
            var mashed = new RopeSim(2);
            float most = 1f / (1f - (float)System.Math.Exp(-RopeSim.MinTapGap / mashed.Decay));
            Run(mashed, 1.5f, 30f, 0f);
            Assert.LessOrEqual(mashed.Pull[0], most + 0.01f);
            var steady = new RopeSim(2);
            Run(steady, 1.5f, 7f, 0f);
            Assert.Greater(steady.Pull[0], most * 0.6f);   // a steady 7 a second gets most of the way there
        }

        [Test]
        public void Knot_drifts_back_toward_the_middle_when_everyone_stops()
        {
            var rope = new RopeSim(2);
            Run(rope, 1.2f, 0f, 7f);
            float pulled = rope.Knot;
            Assert.Greater(pulled, 0.1f);
            Run(rope, 20f, 0f, 0f);   // slowly: the last taps' pull fades first, then the spring wins
            Assert.Less(rope.Knot, pulled);
            Assert.GreaterOrEqual(rope.Knot, 0f);
            Assert.AreEqual(-1, rope.Winner);
        }

        [Test]
        public void Even_sides_hold_the_knot_near_the_middle()
        {
            var rope = new RopeSim(2);
            Run(rope, 10f, 6f, 6f);
            Assert.Less(System.Math.Abs(rope.Knot), 0.25f);
            Assert.AreEqual(-1, rope.Winner);
        }
    }
}
