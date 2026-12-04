using UnityEngine;

namespace PlayMates
{
    /// <summary>Vector drawings shared by the cards, the results screen and Whack-a-Mole.</summary>
    public static class Icons
    {
        public enum Critter { Mole, Golden, Bomb }

        static readonly Color Ink = Color.black;
        static readonly Color MoleBody = new Color(0.55f, 0.36f, 0.2f);
        static readonly Color GoldBody = new Color(1f, 0.78f, 0.2f);
        static readonly Color Crown = new Color32(0xff, 0xd2, 0x1f, 0xff);
        static readonly Color CrownEdge = new Color32(0xb8, 0x86, 0x0b, 0xff);
        static readonly Color Orange = new Color32(0xff, 0x7a, 0x00, 0xff);
        static readonly Color Spark = new Color32(0xff, 0xe1, 0x4d, 0xff);

        /// <summary>Draws a critter centred on <paramref name="c"/> for a hole of size <paramref name="s"/>.
        /// The body continues downward, so clip it at the rim.</summary>
        public static void PaintCritter(Painter p, Vector2 c, float s, Critter kind, bool hit)
        {
            float r = s * 0.27f;
            if (kind == Critter.Bomb)
            {
                if (hit)
                {
                    p.Star(c, r * 1.25f, r * 0.55f, Orange);
                    p.Star(c, r * 0.8f, r * 0.35f, Spark);
                    return;
                }
                p.Circle(c, r * 0.9f, new Color(0.12f, 0.12f, 0.14f));
                p.Circle(c + new Vector2(-r * 0.32f, r * 0.32f), r * 0.2f, new Color(1, 1, 1, 0.25f));
                p.Rect(new Rect(c.x - r * 0.2f, c.y + r * 0.83f, r * 0.4f, r * 0.22f), new Color(0.32f, 0.32f, 0.35f));
                p.Line(c + new Vector2(0, r * 1.05f), c + new Vector2(r * 0.35f, r * 1.38f), r * 0.09f, new Color(0.85f, 0.75f, 0.55f));
                p.Circle(c + new Vector2(r * 0.4f, r * 1.43f), r * 0.15f, Orange);
                p.Circle(c + new Vector2(r * 0.4f, r * 1.43f), r * 0.07f, Spark);
                return;
            }

            bool golden = kind == Critter.Golden;
            var body = golden ? GoldBody : MoleBody;
            if (golden && !hit) p.Circle(c, r * 1.4f, new Color(1, 0.9f, 0.3f, 0.3f));
            p.Rect(new Rect(c.x - r, c.y - s, 2 * r, s), body);       // body continues into the hole
            p.Circle(c, r, body);
            p.Ellipse(c + new Vector2(0, -r * 0.38f), r * 0.52f, r * 0.36f, Color.Lerp(body, Color.white, 0.35f));
            p.Circle(c + new Vector2(0, -r * 0.16f), r * 0.14f, new Color(0.95f, 0.45f, 0.55f));   // nose
            p.Rect(new Rect(c.x - r * 0.09f, c.y - r * 0.5f, r * 0.18f, r * 0.16f), Color.white); // teeth
            foreach (float sx in new[] { -1f, 1f })
            {
                var e = c + new Vector2(sx * r * 0.4f, r * 0.22f);
                if (hit)
                {
                    float d = r * 0.12f;
                    p.Line(e + new Vector2(-d, d), e + new Vector2(d, -d), r * 0.09f, Ink);
                    p.Line(e + new Vector2(-d, -d), e + new Vector2(d, d), r * 0.09f, Ink);
                }
                else
                {
                    p.Circle(e, r * 0.13f, Ink);
                    p.Circle(e + new Vector2(r * 0.04f, r * 0.04f), r * 0.045f, Color.white);
                }
            }
            if (golden && !hit)
            {
                var b = c + new Vector2(0, r * 0.82f);
                var crown = new[]
                {
                    new Vector2(-0.5f, 0), new Vector2(-0.55f, 0.5f), new Vector2(-0.25f, 0.22f), new Vector2(0, 0.6f),
                    new Vector2(0.25f, 0.22f), new Vector2(0.55f, 0.5f), new Vector2(0.5f, 0),
                };
                for (int i = 0; i < crown.Length; i++) crown[i] = b + crown[i] * r;
                p.Polygon(crown, Crown, b + new Vector2(0, r * 0.1f));
                p.Polyline(crown, r * 0.06f, CrownEdge, closed: true);
            }
        }

        // --- Card icons: drawn into the given rect -----------------------------------

        public static void Mole(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height) * 1.6f;
            // Hole + mole clipped by drawing the mole first and the lip/dirt in front.
            p.Ellipse(new Vector2(r.center.x, r.yMin + s * 0.08f), s * 0.36f, s * 0.11f, new Color(0.22f, 0.13f, 0.07f));
            float rr = s * 0.27f * 0.75f;
            var moleC = new Vector2(r.center.x, r.yMin + s * 0.08f + rr * 1.15f);
            p.Rect(new Rect(moleC.x - rr, r.yMin + s * 0.08f, 2 * rr, rr * 1.15f), MoleBody);
            p.Circle(moleC, rr, MoleBody);
            p.Ellipse(moleC + new Vector2(0, -rr * 0.38f), rr * 0.52f, rr * 0.36f, Color.Lerp(MoleBody, Color.white, 0.35f));
            p.Circle(moleC + new Vector2(0, -rr * 0.16f), rr * 0.14f, new Color(0.95f, 0.45f, 0.55f));
            p.Circle(moleC + new Vector2(-rr * 0.4f, rr * 0.22f), rr * 0.13f, Ink);
            p.Circle(moleC + new Vector2(rr * 0.4f, rr * 0.22f), rr * 0.13f, Ink);
            var lip = Painter.EllipsePoints(new Vector2(r.center.x, r.yMin + s * 0.08f), s * 0.36f, s * 0.11f, Mathf.PI, Mathf.PI * 2, 24);
            p.Polyline(lip, s * 0.045f, new Color(0.5f, 0.33f, 0.17f));
        }

        public static void Tap(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            p.Ring(c, s * 0.42f, s * 0.05f, new Color(1, 1, 1, 0.35f));
            p.Ring(c, s * 0.29f, s * 0.06f, new Color(1, 1, 1, 0.7f));
            p.Circle(c, s * 0.15f, Color.white);
        }

        public static void Bolt(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            var col = new Color32(0xff, 0xd6, 0x0a, 0xff);
            // Two convex pieces make the zig-zag.
            p.Polygon(new[] { P(0.12f, 0.48f), P(-0.26f, -0.02f), P(0.04f, -0.02f), P(0.2f, 0.48f) }, col);
            p.Polygon(new[] { P(-0.04f, 0.06f), P(0.26f, 0.06f), P(-0.12f, -0.48f) }, col);
        }

        public static void Trophy(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            var gold = new Color32(0xff, 0xc8, 0x1e, 0xff);
            var dark = new Color32(0xc8, 0x8a, 0x00, 0xff);
            p.Ring(P(-0.27f, 0.18f), s * 0.11f, s * 0.06f, dark);
            p.Ring(P(0.27f, 0.18f), s * 0.11f, s * 0.06f, dark);
            p.Polygon(new[] { P(-0.3f, 0.4f), P(0.3f, 0.4f), P(0.22f, 0.02f), P(0.1f, -0.08f), P(-0.1f, -0.08f), P(-0.22f, 0.02f) }, gold);
            p.Rect(new Rect(P(-0.06f, -0.28f), new Vector2(0.12f, 0.22f) * s), dark);
            p.RoundedRect(new Rect(P(-0.22f, -0.42f), new Vector2(0.44f, 0.14f) * s), s * 0.03f, gold);
        }
    }
}
