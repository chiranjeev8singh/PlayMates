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
        public string TextIcon;                     // used instead of PaintIcon when set
    }

    /// <summary>Every mini game in the app. To add one: write a MiniGame subclass and add an entry here.</summary>
    public static class GameCatalog
    {
        public static readonly IReadOnlyList<GameInfo> All = new List<GameInfo>
        {
            new GameInfo { Id = "whack", Title = "Whack-a-Mole", Subtitle = "Bop moles, grab gold, dodge bombs!",
                Color = Palette.Grass, GameType = typeof(WhackAMoleGame), PaintIcon = Icons.MoleCard },
            new GameInfo { Id = "tap_race", Title = "Tap Race", Subtitle = "Tap tap tap! Fastest fingers win",
                Color = Palette.Orange, GameType = typeof(TapRaceGame), PaintIcon = Icons.TapCard },
            new GameInfo { Id = "reaction", Title = "Reaction", Subtitle = "Wait for green... then TAP!",
                Color = Palette.Teal, GameType = typeof(ReactionGame), PaintIcon = Icons.BoltCard },
            new GameInfo { Id = "math", Title = "Quick Math", Subtitle = "Solve sums before time runs out",
                Color = Palette.Purple, GameType = typeof(QuickMathGame), PaintIcon = Icons.MathCard },
        };
    }
}
