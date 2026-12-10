using System;
using NUnit.Framework;
using PlayMates.Logic;

namespace PlayMates.Logic.Tests
{
    public class PotatoRulesTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void Fuse_ranges_shrink_into_sudden_death()
        {
            // Normal starts at 5–14 s.
            Assert.AreEqual(5f, PotatoRules.FuseSeconds(0f, 1, 0.0), Eps);
            Assert.AreEqual(14f, PotatoRules.FuseSeconds(0f, 1, 1.0), Eps);
            // From 40 s every fuse is 2–4 s, and it stays there.
            Assert.AreEqual(2f, PotatoRules.FuseSeconds(PotatoRules.SuddenDeathAt, 1, 0.0), Eps);
            Assert.AreEqual(4f, PotatoRules.FuseSeconds(PotatoRules.SuddenDeathAt, 1, 1.0), Eps);
            Assert.AreEqual(4f, PotatoRules.FuseSeconds(75f, 1, 1.0), Eps);
            // Halfway there, halfway between.
            Assert.AreEqual(9f, PotatoRules.FuseSeconds(20f, 1, 1.0), Eps);
            // Hard gets as short as 2 s; easy is longer.
            Assert.AreEqual(2f, PotatoRules.FuseSeconds(60f, 2, 0.0), Eps);
            Assert.Greater(PotatoRules.FuseSeconds(0f, 0, 0.5), PotatoRules.FuseSeconds(0f, 1, 0.5));
        }

        // The 4-player layout, as angles from the screen centre: P1 bottom-left, P2 bottom-right,
        // P3 top-right, P4 top-left.
        static readonly float[] Four =
        {
            (float)(-Math.PI * 3 / 4), (float)(-Math.PI / 4), (float)(Math.PI / 4), (float)(Math.PI * 3 / 4),
        };

        [Test]
        public void Next_clockwise_goes_round_the_screen_not_by_seat_number()
        {
            var all = new[] { true, true, true, true };
            // Clockwise on screen: bottom-left → top-left → top-right → bottom-right.
            Assert.AreEqual(3, PotatoRules.NextClockwise(0, Four, all));
            Assert.AreEqual(2, PotatoRules.NextClockwise(3, Four, all));
            Assert.AreEqual(1, PotatoRules.NextClockwise(2, Four, all));
            Assert.AreEqual(0, PotatoRules.NextClockwise(1, Four, all));
        }

        [Test]
        public void Next_clockwise_skips_players_who_are_out()
        {
            var someOut = new[] { true, true, true, false };
            Assert.AreEqual(2, PotatoRules.NextClockwise(0, Four, someOut));
            var alone = new[] { true, false, false, false };
            Assert.AreEqual(0, PotatoRules.NextClockwise(0, Four, alone));
        }

        [Test]
        public void Swipe_aims_at_the_player_it_points_to()
        {
            // Screen centres for the 4-player layout (x right, y up).
            float[] x = { 100, 300, 300, 100 }, y = { 100, 100, 300, 300 };
            var all = new[] { true, true, true, true };
            Assert.AreEqual(1, PotatoRules.Aim(0, 1, 0, x, y, all));      // right
            Assert.AreEqual(3, PotatoRules.Aim(0, 0, 1, x, y, all));      // up
            Assert.AreEqual(2, PotatoRules.Aim(0, 1, 1, x, y, all));      // diagonal
            Assert.AreEqual(-1, PotatoRules.Aim(0, -1, -1, x, y, all));   // off the table: nobody
            var noP2 = new[] { true, false, true, true };
            Assert.AreEqual(2, PotatoRules.Aim(0, 1, 0.3f, x, y, noP2));  // P2 is out: the next nearest
            Assert.AreEqual(-1, PotatoRules.Aim(0, 0, 0, x, y, all));     // no swipe at all
        }
    }
}
