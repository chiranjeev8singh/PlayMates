using UnityEngine;

namespace PlayMates
{
    /// <summary>Small flat UI glyphs for circle buttons and chips (pause, home, replay, clock...).</summary>
    public static class Glyphs
    {
        static float S(Rect r) => Mathf.Min(r.width, r.height);

        /// <summary>Two rounded bars: "II".</summary>
        public static void Pause(Painter p, Rect r, Color col)
        {
            float s = S(r), w = s * 0.13f, h = s * 0.36f;
            foreach (float sx in new[] { -1f, 1f })
                p.RoundedRect(new Rect(r.center.x + sx * s * 0.11f - w / 2, r.center.y - h / 2, w, h), w / 2, col);
        }

        /// <summary>A little house.</summary>
        public static void House(Painter p, Rect r, Color col)
        {
            float s = S(r);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            p.Polygon(new[] { P(-0.3f, 0.02f), P(0f, 0.3f), P(0.3f, 0.02f) }, col, P(0, 0.12f));
            p.RoundedRect(new Rect(c.x - s * 0.21f, c.y - s * 0.27f, s * 0.42f, s * 0.31f), s * 0.04f, col);
            p.RoundedRect(new Rect(c.x - s * 0.06f, c.y - s * 0.27f, s * 0.12f, s * 0.17f), s * 0.03f, Palette.Cream);
        }

        /// <summary>A circular "play again" arrow (↻).</summary>
        public static void Replay(Painter p, Rect r, Color col)
        {
            float s = S(r), rad = s * 0.27f, w = s * 0.1f;
            var c = r.center;
            p.Polyline(Painter.EllipsePoints(c, rad, rad, Mathf.PI * 0.62f, Mathf.PI * 2.25f, 24), w, col);
            float a = Mathf.PI * 0.62f;
            var tip = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
            p.Polygon(new[] { tip + new Vector2(-s * 0.15f, s * 0.04f), tip + new Vector2(s * 0.06f, s * 0.15f), tip + new Vector2(s * 0.04f, -s * 0.1f) }, col);
        }

        /// <summary>Three slider bars: change the level / setup.</summary>
        public static void Sliders(Painter p, Rect r, Color col)
        {
            float s = S(r), w = s * 0.07f;
            var c = r.center;
            float[] knob = { -0.1f, 0.12f, -0.02f };
            for (int k = 0; k < 3; k++)
            {
                float y = c.y + (1 - k) * s * 0.17f;
                p.Line(new Vector2(c.x - s * 0.27f, y), new Vector2(c.x + s * 0.27f, y), w, col);
                p.Circle(new Vector2(c.x + knob[k] * s * 1.6f, y), s * 0.075f, col);
            }
        }

        /// <summary>A phone with buzz lines (haptics on/off).</summary>
        public static void Phone(Painter p, Rect r, bool on)
        {
            float s = S(r);
            var c = r.center;
            p.RoundedRect(new Rect(c.x - s * 0.13f, c.y - s * 0.24f, s * 0.26f, s * 0.48f), s * 0.06f, Palette.Ink);
            p.RoundedRect(new Rect(c.x - s * 0.085f, c.y - s * 0.17f, s * 0.17f, s * 0.32f), s * 0.03f, Palette.Cream);
            if (on)
            {
                foreach (float sx in new[] { -1f, 1f })
                {
                    p.Line(c + new Vector2(sx * s * 0.22f, s * 0.12f), c + new Vector2(sx * s * 0.22f, -s * 0.12f), s * 0.05f, Palette.Ink);
                    p.Line(c + new Vector2(sx * s * 0.31f, s * 0.07f), c + new Vector2(sx * s * 0.31f, -s * 0.07f), s * 0.05f, Palette.Ink);
                }
            }
            else
            {
                p.Line(c + new Vector2(-s * 0.32f, -s * 0.3f), c + new Vector2(s * 0.32f, s * 0.3f), s * 0.07f, Palette.Bad);
            }
        }

        /// <summary>A small clock face.</summary>
        public static void Clock(Painter p, Rect r, Color col)
        {
            float s = S(r);
            var c = r.center;
            p.Annulus(c, s * 0.36f, s * 0.12f, col);
            p.Line(c, c + new Vector2(0, s * 0.2f), s * 0.09f, col);
            p.Line(c, c + new Vector2(s * 0.15f, 0), s * 0.09f, col);
        }

        /// <summary>One seat dot: a player-colour disc on a white halo.</summary>
        public static void SeatDot(Painter p, Vector2 c, float r, Color col, Color? halo = null)
        {
            p.Circle(c, r * 1.35f, halo ?? Palette.Cream);
            p.Circle(c, r, col);
        }
    }
}
