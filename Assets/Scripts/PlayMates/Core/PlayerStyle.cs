using UnityEngine;

namespace PlayMates
{
    public static class PlayerStyle
    {
        static readonly Color[] Colors =
        {
            new Color32(0xff, 0x3b, 0x30, 0xff), // red
            new Color32(0x0a, 0x84, 0xff, 0xff), // blue
            new Color32(0x30, 0xd1, 0x58, 0xff), // green
            new Color32(0xff, 0xd6, 0x0a, 0xff), // yellow
        };

        public static Color Color(int i) => Colors[i % Colors.Length];
        public static string Name(int i) => $"P{i + 1}";
        /// <summary>Dark tint of the player's colour, used behind their zone.</summary>
        public static Color ZoneColor(int i) => UnityEngine.Color.Lerp(Color(i), UnityEngine.Color.black, 0.72f);
    }

    public static class Palette
    {
        public static readonly Color Background = new Color32(0x11, 0x11, 0x16, 0xff);
        public static readonly Color Control = new Color32(0x2c, 0x2c, 0x34, 0xff);
        public static readonly Color Accent = new Color32(0x0a, 0x84, 0xff, 0xff);
        public static readonly Color Secondary = new Color32(0x3a, 0x3a, 0x42, 0xff);
        public static readonly Color Good = new Color32(0xff, 0xd6, 0x0a, 0xff);
        public static readonly Color Bad = new Color32(0xff, 0x45, 0x3a, 0xff);
        public static readonly Color Go = new Color32(0x30, 0xd1, 0x58, 0xff);
    }
}
