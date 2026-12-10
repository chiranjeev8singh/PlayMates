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
