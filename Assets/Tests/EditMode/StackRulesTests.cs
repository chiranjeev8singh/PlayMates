using NUnit.Framework;
using PlayMates.Logic;

namespace PlayMates.Logic.Tests
{
    public class StackRulesTests
    {
        const float Eps = 1e-4f;

        [Test]
        public void Overhang_is_sliced_off_on_the_side_it_hangs()
        {
            // Top block 0.5 wide at 0; drop 0.1 to the right.
            var r = StackRules.Drop(0f, 0.5f, 0.1f, 0.5f, 0.01f, 0.5f, 1, false, 0.1f);
            Assert.AreEqual(DropKind.Slice, r.Kind);
            Assert.AreEqual(0.4f, r.Width, Eps);
            Assert.AreEqual(0.05f, r.X, Eps);          // overlap is [-0.15, 0.25]
            Assert.AreEqual(0.1f, r.CutWidth, Eps);    // [0.25, 0.35] falls away
            Assert.AreEqual(0.3f, r.CutX, Eps);

            var l = StackRules.Drop(0f, 0.5f, -0.1f, 0.5f, 0.01f, 0.5f, 1, false, 0.1f);
            Assert.AreEqual(-0.05f, l.X, Eps);
            Assert.AreEqual(-0.3f, l.CutX, Eps);
        }

        [Test]
        public void Perfect_drop_snaps_and_grows_back_capped_at_start_width()
        {
            var r = StackRules.Drop(0.1f, 0.3f, 0.105f, 0.3f, 0.01f, 0.5f, 1, false, 0.1f);
            Assert.AreEqual(DropKind.Perfect, r.Kind);
            Assert.AreEqual(0.1f, r.X, Eps);
            Assert.AreEqual(0.3f + 0.5f * StackRules.GrowBack, r.Width, Eps);
            Assert.AreEqual(0f, r.CutWidth, Eps);

            // A combo grows back more, but never past the start width.
            var c = StackRules.Drop(0f, 0.3f, 0f, 0.3f, 0.01f, 0.5f, 3, false, 0.1f);
            Assert.AreEqual(0.3f + 0.5f * StackRules.GrowBack * 3, c.Width, Eps);
            var capped = StackRules.Drop(0f, 0.48f, 0f, 0.48f, 0.01f, 0.5f, 5, false, 0.1f);
            Assert.AreEqual(0.5f, capped.Width, Eps);
        }

        [Test]
        public void Total_miss_ends_the_tower_unless_forgiving()
        {
            var miss = StackRules.Drop(0f, 0.2f, 0.3f, 0.2f, 0.01f, 0.5f, 1, false, 0.1f);
            Assert.AreEqual(DropKind.Miss, miss.Kind);
            Assert.AreEqual(0f, miss.Width, Eps);
            Assert.AreEqual(0.2f, miss.CutWidth, Eps);

            // KID / Easy: a sliver of the minimum width stays, on the edge it fell past.
            var saved = StackRules.Drop(0f, 0.2f, 0.3f, 0.2f, 0.01f, 0.5f, 1, true, 0.1f);
            Assert.AreEqual(DropKind.Saved, saved.Kind);
            Assert.AreEqual(0.1f, saved.Width, Eps);
            Assert.AreEqual(0.05f, saved.X, Eps);
            var left = StackRules.Drop(0f, 0.2f, -0.3f, 0.2f, 0.01f, 0.5f, 1, true, 0.1f);
            Assert.AreEqual(-0.05f, left.X, Eps);
        }

        [Test]
        public void Forgiving_never_leaves_a_block_thinner_than_the_minimum()
        {
            // Only 0.02 overlaps: normally a thin slice, forgiving rounds it up to the minimum.
            var thin = StackRules.Drop(0f, 0.2f, 0.18f, 0.2f, 0.01f, 0.5f, 1, false, 0.1f);
            Assert.AreEqual(DropKind.Slice, thin.Kind);
            Assert.AreEqual(0.02f, thin.Width, Eps);
            var kid = StackRules.Drop(0f, 0.2f, 0.18f, 0.2f, 0.01f, 0.5f, 1, true, 0.1f);
            Assert.AreEqual(DropKind.Saved, kid.Kind);
            Assert.AreEqual(0.1f, kid.Width, Eps);
        }

        [Test]
        public void Slide_ping_pongs_between_the_ends()
        {
            Assert.AreEqual(-0.3f, StackRules.SlideX(0f, 0.3f), Eps);
            Assert.AreEqual(0f, StackRules.SlideX(0.5f, 0.3f), Eps);
            Assert.AreEqual(0.3f, StackRules.SlideX(1f, 0.3f), Eps);
            Assert.AreEqual(0f, StackRules.SlideX(1.5f, 0.3f), Eps);
            Assert.AreEqual(-0.3f, StackRules.SlideX(2f, 0.3f), Eps);
            Assert.AreEqual(StackRules.SlideX(0.25f, 0.3f), StackRules.SlideX(4.25f, 0.3f), Eps);
        }
    }
}
