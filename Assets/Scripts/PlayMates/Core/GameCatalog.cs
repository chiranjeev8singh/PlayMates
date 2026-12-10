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
        };
    }
}
