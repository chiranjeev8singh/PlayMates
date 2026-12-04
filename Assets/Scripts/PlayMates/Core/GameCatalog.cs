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
    }

    /// <summary>Every mini game in the app. To add one: write a MiniGame subclass and add an entry here.</summary>
    public static class GameCatalog
    {
        public static readonly IReadOnlyList<GameInfo> All = new List<GameInfo>
        {
            new GameInfo { Id = "whack", Title = "Whack-a-Mole", Subtitle = "Bop the moles in your colour!",
                Rules = "Only bop moles wearing your colour! Gold is +3, bombs are -2. First to 20 wins!",
                Color = Palette.Grass, GameType = typeof(WhackAMoleGame), PaintIcon = Icons.MoleCard },
            new GameInfo { Id = "tap_race", Title = "Tap Race", Subtitle = "Tap tap tap! Fastest fingers win",
                Rules = "Smash your button as fast as you can. Most taps in 10 seconds wins!", HasDifficulty = false,
                Color = Palette.Orange, GameType = typeof(TapRaceGame), PaintIcon = Icons.TapCard },
            new GameInfo { Id = "reaction", Title = "Reaction", Subtitle = "Wait for green... then TAP!",
                Rules = "Wait for the light to turn green, then tap first. Too early costs a point!", HasDifficulty = false,
                Color = Palette.Teal, GameType = typeof(ReactionGame), PaintIcon = Icons.BoltCard },
            new GameInfo { Id = "math", Title = "Quick Math", Subtitle = "Solve sums before time runs out",
                Rules = "Tap the right answer as fast as you can. Wrong answers cost a point!",
                Color = Palette.Purple, GameType = typeof(QuickMathGame), PaintIcon = Icons.MathCard },
        };
    }
}
