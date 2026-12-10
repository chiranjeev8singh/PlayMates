using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlayMates
{
    public class GameInfo
    {
        public string Id, Title, Subtitle;
        public Color Color;
        public int MinPlayers = 1, MaxPlayers = 4;
        public Type GameType;                       // a MiniGame subclass
        public Action<Painter, Rect> PaintIcon;     // card icon
        public string Rules;                        // one or two sentences for the intro screen
        public bool HasDifficulty = true;           // show the Easy/Normal/Hard picker
        public bool HasSeatLevels;                  // seat chips can be tapped for KID / PRO
        public string Chip;                         // the win condition at a glance: "FIRST TO 20", "10 SECONDS"
        public string TeamChip;                     // with 4 players, tapping the chip switches to 2v2 (null: no teams)
        public HelpRow[] Help;                      // the how-to-play card's icon rows
        public string HelpFooter;                   // one line under the rows
        public string TeamHelpFooter;               // the footer in a 2v2 game (4 players, teams on)
    }

    /// <summary>One line of the how-to-play card: a small picture and a short sentence.</summary>
    public struct HelpRow
    {
        public Action<Painter, Rect> Icon;
        public string Text;
        public HelpRow(Action<Painter, Rect> icon, string text) { Icon = icon; Text = text; }
    }

    /// <summary>Every mini game in the app. To add one: write a MiniGame subclass and add an entry here.</summary>
    public static class GameCatalog
    {
        /// <summary>The game's own side-view critter, sized for a help-row disc.</summary>
        static void HelpCritter(Painter p, Rect r, Icons.Critter kind, Color? team)
        {
            float size = Mathf.Min(r.width, r.height);
            float head = size * (kind == Icons.Critter.Bomb ? 0.34f : 0.3f);
            // Head only (body depth 0): the help row shows who it is, not the hole.
            Icons.PaintCritter(p, r.center + new Vector2(0, kind == Icons.Critter.Bomb ? -size * 0.04f : 0), head / 0.27f, kind, false, 0, 0, team);
        }

        public static readonly IReadOnlyList<GameInfo> All = new List<GameInfo>
        {
            new GameInfo { Id = "whack", Title = "Whack-a-Mole", Subtitle = "Bop the moles in your colour!",
                Rules = "Only bop moles wearing your colour! Other hats cost points. Gold is +3, bombs are -2. Bop steel helmets twice! First to 20 wins!",
                Color = Palette.Grass, GameType = typeof(WhackAMoleGame), PaintIcon = Icons.MoleCard, Chip = "FIRST TO 20", TeamChip = "2V2 · TO 40", HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(Icons.MoleCard, "Bop moles wearing YOUR colour: +1"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Mole, PlayerStyle.Color(1)), "Any other hat: -1 (grey hats: -2)"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Golden, null), "Gold mole: +3"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Bomb, null), "Bomb: -2. Don't touch!"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Steel, null), "Steel helmet: bop it twice for +2"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Visitor, null), "White visitor hat (2+ players): -2"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Mischief, null), "Masked mole: +1, and first to bop it sends a bomb to the leader!"),
                },
                HelpFooter = "Hold the phone flat between you. First to 20 wins!",
                TeamHelpFooter = "2v2: your teammate's hats count too. First team to 40 wins!" },
            new GameInfo { Id = "tap_race", Title = "Tap Race", Subtitle = "Tap tap tap! Fastest fingers win",
                Rules = "Smash your button as fast as you can. Most taps in 10 seconds wins!", HasDifficulty = false,
                Color = Palette.Orange, GameType = typeof(TapRaceGame), PaintIcon = Icons.TapCard, Chip = "10 SECONDS",
                Help = new[]
                {
                    new HelpRow(Icons.TapCard, "Smash YOUR button as fast as you can"),
                    new HelpRow((p, r) => Glyphs.Clock(p, r, Palette.Ink), "You have 10 seconds"),
                    new HelpRow(Icons.Trophy, "Most taps wins!"),
                },
                HelpFooter = "Hold the phone flat between you. Ready, steady, tap!" },
            new GameInfo { Id = "reaction", Title = "Reaction", Subtitle = "Wait for green... then TAP!",
                Rules = "Wait for the light to turn green, then tap first. Too early costs a point!", HasDifficulty = false,
                Color = Palette.Teal, GameType = typeof(ReactionGame), PaintIcon = Icons.BoltCard, Chip = "3 ROUNDS",
                Help = new[]
                {
                    new HelpRow(Icons.BoltCard, "Wait for the light to turn green"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Hex(0x3DBE7A), Icons.Mood.Happy), "Then tap first: +1"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Bad, Icons.Mood.Sad), "Too early: -1"),
                },
                HelpFooter = "Hold the phone flat between you. Best after 3 rounds wins!" },
            new GameInfo { Id = "math", Title = "Quick Math", Subtitle = "Solve sums before time runs out",
                Rules = "Tap the right answer as fast as you can. Wrong answers cost a point!",
                Color = Palette.Purple, GameType = typeof(QuickMathGame), PaintIcon = Icons.MathCard, Chip = "20 SECONDS",
                Help = new[]
                {
                    new HelpRow(Icons.MathCard, "Solve the sum on your side"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Hex(0x3DBE7A), Icons.Mood.Happy), "Right answer: +1"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Bad, Icons.Mood.Sad), "Wrong answer: -1"),
                },
                HelpFooter = "Hold the phone flat between you. Most points in 20 seconds wins!" },
            new GameInfo { Id = "snap_slap", Title = "Snap Slap", Subtitle = "Slap it when the cards match!",
                Rules = "Cards flip onto the pile. Slap your side when the new card matches the one under it: same critter or same colour. A wrong slap costs a point and you sit out the next card!",
                Color = Palette.Pink, GameType = typeof(SnapSlapGame), PaintIcon = SnapSlapGame.PaintCardIcon, Chip = "FIRST TO 10",
                Help = new[]
                {
                    new HelpRow(SnapSlapGame.PaintSameCritter, "Same critter as the card under it? SLAP!"),
                    new HelpRow(SnapSlapGame.PaintSameColour, "Same colour counts too (not on Easy)"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Hex(0x3DBE7A), Icons.Mood.Happy), "First slap on a match: +1"),
                    new HelpRow(SnapSlapGame.PaintLockIcon, "No match: -1, and you sit out the next card"),
                },
                HelpFooter = "Hold the phone flat between you. First to 10 wins!" },
            new GameInfo { Id = "color_call", Title = "Color Call", Subtitle = "Tap the ink, not the word!",
                Rules = "A colour word shows in a different ink. Tap the INK colour on your own buttons. First right tap scores, a wrong tap costs a point. Watch out for FLIP!",
                Color = Palette.SkyBottom, GameType = typeof(ColorCallGame), PaintIcon = ColorCallGame.PaintCardIcon, Chip = "FIRST TO 10",
                Help = new[]
                {
                    new HelpRow(ColorCallGame.PaintWordIcon, "A colour word shows in a different ink"),
                    new HelpRow(ColorCallGame.PaintRightIcon, "Tap the INK colour first: +1"),
                    new HelpRow(ColorCallGame.PaintWrongIcon, "Wrong colour: -1, and you wait for the next word"),
                    new HelpRow(ColorCallGame.PaintFlipIcon, "FLIP! Now tap the WORD instead (Normal and Hard)"),
                },
                HelpFooter = "Hold the phone flat between you. First to 10 wins!" },
            new GameInfo { Id = "odd_one_out", Title = "Odd One Out", Subtitle = "One mole is different. Spot it!",
                Rules = "Every mole looks the same except one. Tap the odd one first! A wrong tap freezes you for a moment. First to 10 wins!",
                Color = Palette.Pink, GameType = typeof(OddOneOutGame), PaintIcon = OddOneOutGame.CardIcon, Chip = "FIRST TO 10", HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(OddOneOutGame.CardIcon, "Find the ONE mole that's different"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Mole, Palette.Purple), "A different hat shade, a crooked hat, or a missing ear"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Hex(0x3DBE7A), Icons.Mood.Happy), "Tap it first: +1, and a new board for everyone"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Teal, Icons.Mood.Sad), "Wrong tap: your board freezes for a moment"),
                },
                HelpFooter = "Hold the phone flat between you. First to 10 wins!" },
            new GameInfo { Id = "count_it", Title = "Count It", Subtitle = "Quick! How many purple hats?",
                Rules = "Moles in coloured hats pop up for a moment. Count the colour asked and tap the number first! First to 12 wins!",
                Color = Palette.SkyBottom, GameType = typeof(CountItGame), PaintIcon = CountItGame.CardIcon, Chip = "FIRST TO 12", HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(CountItGame.CardIcon, "Watch the moles pop up, then they hide"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Mole, Palette.Purple), "Count the hats in the colour asked"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Hex(0x3DBE7A), Icons.Mood.Happy), "First right answer: +2. Right, but later: +1"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Bad, Icons.Mood.Sad), "Wrong number: your pad locks for 1 second"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Gold, Icons.Mood.Wow), "KID: one off still scores +1"),
                },
                HelpFooter = "Hold the phone flat between you. First to 12 wins!" },
            new GameInfo { Id = "shadow_match", Title = "Shadow Match", Subtitle = "Whose shadow is that?",
                Rules = "A shadow appears. Tap the coloured shape that makes it, first! Shadows may be turned or flipped. First to 10 wins!",
                Color = Palette.SkyTop, GameType = typeof(ShadowMatchGame), PaintIcon = ShadowMatchGame.CardIcon, Chip = "FIRST TO 10", HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(ShadowMatchGame.CardIcon, "Tap the shape that makes the shadow: +1"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Mole, Palette.Orange), "A mole in a hard hat shadow: +2"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Bad, Icons.Mood.Sad), "Wrong tap: your shapes freeze for 1 second"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Gold, Icons.Mood.Fierce), "PRO: shadows turn any way and flip"),
                },
                HelpFooter = "Hold the phone flat between you. First to 10 wins!" },
            new GameInfo { Id = "echo", Title = "Echo", Subtitle = "Watch the tune, then tap it back",
                Rules = "Watch the tiles light up, then tap the same tune. It grows every time. One slip and you're out!",
                Color = Palette.Purple, GameType = typeof(EchoGame), PaintIcon = EchoGame.Card, Chip = "FIRST TO 3", HasDifficulty = false, HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(EchoGame.Card, "Watch the tiles light up and listen"),
                    new HelpRow(EchoGame.TilesIcon, "Then tap the same tune on YOUR tiles"),
                    new HelpRow(EchoGame.OutIcon, "A wrong tile or a long wait: you're out! (KID seats get 3 lives)"),
                    new HelpRow(Icons.Trophy, "Last one in wins the round"),
                },
                HelpFooter = "Everyone hears the same tune. First to 3 rounds wins!" },
            new GameInfo { Id = "pipe_twist", Title = "Pipe Twist", Subtitle = "Turn the pipes, fill the bucket",
                Rules = "Tap tiles to turn them and join the tap to the bucket. First to connect wins the round!",
                Color = Palette.Teal, GameType = typeof(PipeTwistGame), PaintIcon = PipeTwistGame.Card, Chip = "FIRST TO 5", HasDifficulty = false, HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(PipeTwistGame.TurnIcon, "Tap a tile to turn it"),
                    new HelpRow(PipeTwistGame.BucketIcon, "Join the tap to the bucket: +1"),
                    new HelpRow((p, r) => Glyphs.Clock(p, r, Palette.Ink), "45 seconds a board"),
                    new HelpRow(Icons.Trophy, "Everyone gets the same pipes. First to 5 wins!"),
                },
                HelpFooter = "KID: a smaller board. PRO: a bigger one, with T pieces." },
            new GameInfo { Id = "slide8", Title = "Slide 8", Subtitle = "Slide the tiles, fix your picture",
                Rules = "Slide the tiles into the gap to rebuild your picture. First to finish wins the round!",
                Color = Palette.Orange, GameType = typeof(Slide8Game), PaintIcon = Slide8Game.Card, Chip = "FIRST TO 3", HasDifficulty = false, HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(Slide8Game.Card, "Tap a tile in line with the gap to slide it"),
                    new HelpRow(Slide8Game.PictureIcon, "Rebuild YOUR picture: +1"),
                    new HelpRow((p, r) => Glyphs.Clock(p, r, Palette.Ink), "60 seconds: most tiles in place wins"),
                    new HelpRow(Icons.Trophy, "Same scramble for everyone. First to 3 wins!"),
                },
                HelpFooter = "KID: a small 2×3 board. PRO: a harder scramble, no numbers." },
            new GameInfo { Id = "stack_up", Title = "Stack Up", Subtitle = "Drop it, slice it, stack it high!",
                Rules = "Tap to drop the sliding block on your tower. Overhang gets sliced off! Tallest tower after 45 seconds wins.",
                Color = Palette.Purple, GameType = typeof(StackUpGame), PaintIcon = StackUpGame.Card, Chip = "TALLEST TOWER", HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(StackUpGame.Card, "Tap to drop the sliding block on your tower"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Orange, Icons.Mood.Wow), "Overhang is sliced off: the next block is narrower"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Hex(0x3DBE7A), Icons.Mood.Happy), "Perfect drop: nothing sliced, and it grows back!"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Bad, Icons.Mood.Sad), "Miss the tower and it's finished (KID: it just gets thin)"),
                    new HelpRow((p, r) => Glyphs.Clock(p, r, Palette.Ink), "45 seconds: the tallest tower wins"),
                },
                HelpFooter = "Hold the phone flat between you. Stack fast, stack straight!" },
            new GameInfo { Id = "hot_potato", Title = "Hot Potato", Subtitle = "Pass the bomb before it blows!",
                Rules = "Tap to throw the bomb on. Nobody knows when it blows! Holding it at the BANG costs a life. Last one standing wins!",
                Color = Palette.Orange, GameType = typeof(HotPotatoGame), PaintIcon = HotPotatoGame.Card, Chip = "3 LIVES", HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(HotPotatoGame.Card, "Tap your side to throw the bomb on"),
                    new HelpRow((p, r) => Glyphs.Clock(p, r, Palette.Ink), "The fuse is secret: listen to the tick speed up!"),
                    new HelpRow((p, r) => HelpCritter(p, r, Icons.Critter.Bomb, null), "Holding it at the BANG: -1 life"),
                    new HelpRow((p, r) => Icons.Face(p, r, PlayerStyle.Color(2), Icons.Mood.Cool), "3-4 players: tap = next player clockwise, swipe = aim"),
                    new HelpRow(Icons.Trophy, "Last player with lives left wins!"),
                },
                HelpFooter = "Hold the phone flat between you. KID seats get 5 lives." },
            new GameInfo { Id = "tug_of_war", Title = "Tug of War", Subtitle = "Mash to drag the knot your way!",
                Rules = "Mash your pad to pull the rope. Drag the knot over your line to win! 4 players? Two teams: teammates' taps add up.",
                Color = Palette.Teal, GameType = typeof(TugOfWarGame), PaintIcon = TugOfWarGame.Card, Chip = "DRAG IT OVER", HasSeatLevels = true,
                Help = new[]
                {
                    new HelpRow(TugOfWarGame.Card, "Mash your pad to pull the rope your way"),
                    new HelpRow(Icons.Trophy, "Drag the knot over your line to win"),
                    new HelpRow((p, r) => Icons.Face(p, r, Palette.Hex(0x3DBE7A), Icons.Mood.Fierce), "Keep a steady rhythm: over 9 taps a second does nothing"),
                    new HelpRow((p, r) => Icons.Face(p, r, PlayerStyle.Color(1), Icons.Mood.Happy), "4 players: P1 + P2 v P3 + P4. 3 players: P3 pulls 1.5x"),
                    new HelpRow((p, r) => Glyphs.Clock(p, r, Palette.Ink), "After 30 seconds, the knot's side wins"),
                },
                HelpFooter = "Hold the phone flat between you. Heave!" },
        };
    }
}
