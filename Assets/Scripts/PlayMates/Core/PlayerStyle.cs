using UnityEngine;

namespace PlayMates
{
    // ── Art bible ────────────────────────────────────────────────────────────────────────────
    // Style:   Candy-bright cartoon party. Chunky rounded shapes with thick plum outlines and a
    //          darker "lip" under every surface, so things look like squishy toy buttons.
    //          Spinning sunburst backdrops; everything bounces, nothing is still.
    // Palette: below. Every colour in the app comes from here.
    // Mood:    Sunny game-show stage: warm highlights on top faces, cool plum shadow underneath.
    // ─────────────────────────────────────────────────────────────────────────────────────────

    public static class Palette
    {
        // Stage
        public static readonly Color SkyTop = Hex(0x5B3CF5);      // violet
        public static readonly Color SkyBottom = Hex(0x1FA2FF);   // sky blue
        public static readonly Color Ink = Hex(0x24154D);         // outlines + text shadow (deep plum)
        public static readonly Color Cream = Hex(0xFFF7E8);       // light text, button faces
        public static readonly Color Shade = new Color(0.14f, 0.08f, 0.30f, 0.55f);   // scrims, never pure black

        // Accents
        public static readonly Color Gold = Hex(0xFFC93C);        // selection, crowns, winners
        public static readonly Color Good = Hex(0x2EE58A);        // correct / go
        public static readonly Color Bad = Hex(0xFF4D5E);         // wrong / bomb / hurry
        public static readonly Color Orange = Hex(0xFF8A1F);
        public static readonly Color Pink = Hex(0xFF5EAE);
        public static readonly Color Purple = Hex(0x9B51E0);
        public static readonly Color Teal = Hex(0x14C8C0);

        // Whack-a-Mole board
        public static readonly Color Grass = Hex(0x5BD54A);
        public static readonly Color GrassDark = Hex(0x3FAE36);
        public static readonly Color Dirt = Hex(0x4A2A16);
        public static readonly Color DirtLight = Hex(0x8A5A2E);
        public static readonly Color MoleBody = Hex(0x9C6B45);
        public static readonly Color MoleBelly = Hex(0xE8C3A0);
        public static readonly Color Nose = Hex(0xFF7FA0);
        public static readonly Color BombBody = Hex(0x2E2A44);
        public static readonly Color Fuse = Hex(0xE8D2A0);

        public static readonly Color[] Confetti = { Gold, Pink, Good, SkyBottom, Orange, Cream };

        public static Color Hex(uint rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0xff);

        public static Color Darken(Color c, float k = 0.28f) => Color.Lerp(c, Ink, k);
        public static Color Lighten(Color c, float k = 0.35f) => Color.Lerp(c, Color.white, k);
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }

    public static class PlayerStyle
    {
        static readonly Color[] Colors =
        {
            Palette.Hex(0xFF4757),   // P1 cherry
            Palette.Hex(0x2E86FF),   // P2 blue
            Palette.Hex(0x2ED573),   // P3 green
            Palette.Hex(0xFFB400),   // P4 sunflower
        };

        public static Color Color(int i) => Colors[i % Colors.Length];
        public static string Name(int i) => $"P{i + 1}";
        /// <summary>Backdrop colours for the player's zone: a light top fading into their colour.</summary>
        public static Color ZoneTop(int i) => Palette.Lighten(Color(i), 0.25f);
        public static Color ZoneBottom(int i) => Palette.Darken(Color(i), 0.18f);
    }
}
