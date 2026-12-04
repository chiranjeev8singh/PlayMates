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
            new GameInfo { Id = "tap_race", Title = "Tap Race", Subtitle = "Tap as fast as you can for 10s",
                Color = new Color32(0xff, 0x95, 0x00, 0xff), GameType = typeof(TapRaceGame), PaintIcon = Icons.Tap },
            new GameInfo { Id = "reaction", Title = "Reaction", Subtitle = "Tap the moment it turns green",
                Color = new Color32(0x28, 0xa7, 0x45, 0xff), GameType = typeof(ReactionGame), PaintIcon = Icons.Bolt },
            new GameInfo { Id = "math", Title = "Quick Math", Subtitle = "Solve sums before time runs out",
                Color = new Color32(0x8e, 0x44, 0xad, 0xff), GameType = typeof(QuickMathGame), TextIcon = "1+2" },
            new GameInfo { Id = "whack", Title = "Whack-a-Mole", Subtitle = "Whack moles, grab golden ones, dodge bombs",
                Color = new Color32(0x8b, 0x5a, 0x2b, 0xff), GameType = typeof(WhackAMoleGame), PaintIcon = Icons.Mole },
        };
    }
}
