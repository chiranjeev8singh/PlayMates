using UnityEngine;

namespace PlayMates
{
    // ── Art bible ────────────────────────────────────────────────────────────────────────────
    // Style:   Flat, soft and friendly. No outlines. Every surface is one solid colour; depth
    //          comes from a darker tone of the same hue (tone-on-tone rings, pills, shadows).
    //          Big rounded white type with a soft shadow. Calm backgrounds; the motion and the
    //          gold stars are saved for feedback, so hits really pop.
    // Palette: below. Every colour in the app comes from here.
    // Mood:    Bright playroom daylight: clean solid fields, gentle shade, no hard black.
    // ─────────────────────────────────────────────────────────────────────────────────────────

    public static class Palette
    {
        // Stage
        public static readonly Color SkyTop = Hex(0x5B3CF5);      // violet
        public static readonly Color SkyBottom = Hex(0x1FA2FF);   // sky blue
        public static readonly Color Ink = Hex(0x2D3561);         // dark text, eyes, icon strokes (deep navy)
        public static readonly Color Cream = Hex(0xFFFFFF);       // light text, button faces
        public static readonly Color Paper = Hex(0xEAF4FC);       // light screen backgrounds
        public static readonly Color Muted = Hex(0x6B7393);       // secondary text on light backgrounds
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

        /// <summary>A darker tone of the same hue (tone-on-tone shading), not a mix towards grey.</summary>
        public static Color Darken(Color c, float k = 0.28f) =>
            Color.Lerp(c, new Color(c.r * 0.42f, c.g * 0.42f, c.b * 0.5f, c.a), k * 1.15f);

        /// <summary>Outline thickness for icon drawings. The flat style draws no outlines.</summary>
        public const float LineScale = 0f;
        public static float Line(float w) => LineScale * Mathf.Max(2.5f, w);
        public static Color Lighten(Color c, float k = 0.35f) => Color.Lerp(c, Color.white, k);
        public static Color A(Color c, float a) => new Color(c.r, c.g, c.b, a);
    }

    public static class PlayerStyle
    {
        static readonly Color[] Colors =
        {
            Palette.Hex(0xF25F5C),   // P1 coral
            Palette.Hex(0x2D9CDB),   // P2 ocean
            Palette.Hex(0x3DBE7A),   // P3 leaf
            Palette.Hex(0xF5A623),   // P4 marigold
        };

        public static Color Color(int i) => Colors[i % Colors.Length];
        public static string Name(int i) => $"P{i + 1}";
        /// <summary>The seat whose colour this is, or -1 (e.g. a grey decoy hat).</summary>
        public static int SeatOf(Color c)
        {
            for (int i = 0; i < Colors.Length; i++)
                if (Mathf.Abs(Colors[i].r - c.r) + Mathf.Abs(Colors[i].g - c.g) + Mathf.Abs(Colors[i].b - c.b) < 0.02f) return i;
            return -1;
        }
        /// <summary>Backdrop colours for the player's zone: a light top fading into their colour.</summary>
        public static Color ZoneTop(int i) => Color(i);
        public static Color ZoneBottom(int i) => Color(i);
        /// <summary>The darker tone used for shapes drawn on the player's zone (holes, pills).</summary>
        public static Color Tone(int i, float k = 0.22f) => Palette.Darken(Color(i), k);
    }

    /// <summary>
    /// A per-seat handicap, so a small kid can play a grown-up: NORMAL, KID (no minus points, moles stay
    /// longer, taps near a mole still count) or PRO (moles leave sooner). Remembered per seat.
    /// </summary>
    public static class SeatLevels
    {
        public const int Normal = 0, Kid = 1, Pro = 2, Bot = 3;
        public static int Get(int seat) => Mathf.Clamp(PlayerPrefs.GetInt($"pm.seatlevel.{seat}", Normal), 0, Bot);
        /// <summary>The level for a seat in a game of <paramref name="players"/>: a solo seat is never a bot.</summary>
        public static int Get(int seat, int players) { int l = Get(seat); return players == 1 && l == Bot ? Normal : l; }
        public static void Set(int seat, int level) => PlayerPrefs.SetInt($"pm.seatlevel.{seat}", Mathf.Clamp(level, 0, Bot));
        /// <summary>NORMAL → KID → PRO → BOT → NORMAL. BOT is skipped in solo (someone has to play!).</summary>
        public static int Next(int level, int players) => level == Normal ? Kid : level == Kid ? Pro : level == Pro && players > 1 ? Bot : Normal;
        /// <summary>Short tag for a seat chip ("" for NORMAL).</summary>
        public static string Tag(int level) => level == Kid ? "KID" : level == Pro ? "PRO" : level == Bot ? "BOT" : "";
        public static string Explain(int level) => level == Kid ? "KID: no minus points, slower moles"
                                                 : level == Pro ? "PRO: faster moles"
                                                 : level == Bot ? "BOT: the phone plays this seat" : "NORMAL";
    }
}
