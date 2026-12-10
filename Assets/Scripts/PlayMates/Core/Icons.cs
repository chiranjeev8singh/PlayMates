using System.Collections.Generic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Vector drawings in the house style: flat shapes, no outlines (see Palette.LineScale).</summary>
    public static class Icons
    {
        public enum Critter { Mole, Golden, Bomb, Steel, Visitor, Mischief }
        public enum Mood { Happy, Wow, Sad, Cool, Fierce }

        static Color Ink => Palette.Ink;
        static readonly Color White = Color.white;

        // Shared scratch data so animated critters (redrawn every frame) don't allocate.
        static readonly float[] Sides = { -1f, 1f };
        static readonly Vector2[] fuseBuf = new Vector2[3];
        static readonly List<Vector2> domeBuf = new List<Vector2>(24);
        static readonly List<Vector2> crownBuf = new List<Vector2>(7);
        static readonly Vector2[] CrownShape =
        {
            new Vector2(-0.5f, 0), new Vector2(-0.58f, 0.55f), new Vector2(-0.26f, 0.26f), new Vector2(0, 0.66f),
            new Vector2(0.26f, 0.26f), new Vector2(0.58f, 0.55f), new Vector2(0.5f, 0),
        };
        static readonly int[] CrownTips = { 1, 3, 5 };

        // ── Whack-a-Mole critters ────────────────────────────────────────────────────────

        /// <summary>Draws a critter whose head is centred on <paramref name="c"/> for a hole of height
        /// <paramref name="s"/>. The body continues downward, so clip it at the rim.</summary>
        /// <paramref name="team"/>: colour of the hard hat (whose mole it is); null draws no hat.
        /// <paramref name="dents"/>: how many times a steel helmet has been bopped (it cracks).
        /// <paramref name="hatTilt"/>: degrees the hard hat sits askew (+ leans left); 0 is the usual straight hat.
        /// <paramref name="missingEar"/>: true leaves off the ear on the right (Odd One Out's spot-the-difference mole).
        public static void PaintCritter(Painter p, Vector2 c, float s, Critter kind, bool hit, float time = 0, float bodyDepth = -1, Color? team = null, int dents = 0,
            float hatTilt = 0, bool missingEar = false)
        {
            float r = s * 0.27f;
            float bd = bodyDepth < 0 ? s : bodyDepth;   // how far the body extends below the head centre
            float o = Palette.Line(r * 0.09f);   // outline width
            if (kind == Critter.Bomb) { Bomb(p, c, r, o, hit, time); return; }

            bool golden = kind == Critter.Golden;
            var body = golden ? Palette.Gold : Palette.MoleBody;
            var belly = golden ? Palette.Hex(0xFFF0B0) : Palette.MoleBelly;

            if (golden && !hit)
            {
                // Soft glow + rotating sparkle rays behind the golden mole.
                p.Circle(c, r * (bd <= 0 ? 1.2f : 1.55f), Palette.A(Palette.Gold, 0.25f));
                for (int k = 0; k < 4; k++)
                {
                    float a = time * 2f + k * Mathf.PI / 2;
                    p.Star(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * (bd <= 0 ? 1.15f : 1.45f), r * 0.2f, r * 0.07f, Palette.Cream, 4, a);
                }
            }

            // Ears (behind the head).
            foreach (float sx in Sides)
                if (!missingEar || sx < 0) p.OutlinedCircle(c + new Vector2(sx * r * 0.72f, r * 0.68f), r * 0.24f, body, o);
            // Body column + head, outlined.
            p.Rect(new Rect(c.x - r - o, c.y - bd, 2 * (r + o), bd), Ink);
            p.Circle(c, r + o, Ink);
            p.Rect(new Rect(c.x - r, c.y - bd, 2 * r, bd), body);
            p.Circle(c, r, body);
            foreach (float sx in Sides)
                if (!missingEar || sx < 0) p.Circle(c + new Vector2(sx * r * 0.72f, r * 0.68f), r * 0.11f, Palette.Nose);   // inner ear

            // Belly / muzzle patch.
            p.Ellipse(c + new Vector2(0, -r * 0.42f), r * 0.6f, r * 0.42f, belly);
            if (bd > r * 0.42f) p.Rect(new Rect(c.x - r * 0.55f, c.y - bd, r * 1.1f, bd - r * 0.42f), belly);

            // Cheeks.
            foreach (float sx in Sides)
                p.Ellipse(c + new Vector2(sx * r * 0.62f, -r * 0.2f), r * 0.16f, r * 0.1f, Palette.A(Palette.Nose, 0.7f));

            // Mischief mole: a bandit's mask across the eyes.
            if (kind == Critter.Mischief)
                p.RoundedRect(new Rect(c.x - r * 0.86f, c.y + r * 0.02f, r * 1.72f, r * 0.38f), r * 0.19f, Palette.Hex(0x3A2F5C));

            // Eyes.
            foreach (float sx in Sides)
            {
                var e = c + new Vector2(sx * r * 0.36f, r * 0.2f);
                if (hit)
                {
                    float d = r * 0.13f;
                    p.Line(e + new Vector2(-d, d), e + new Vector2(d, -d), r * 0.09f, Ink);
                    p.Line(e + new Vector2(-d, -d), e + new Vector2(d, d), r * 0.09f, Ink);
                }
                else
                {
                    p.OutlinedEllipse(e, r * 0.17f, r * 0.2f, White, o * 0.6f);
                    p.Circle(e + new Vector2(sx * r * 0.03f, -r * 0.03f), r * 0.1f, Ink);
                    p.Circle(e + new Vector2(sx * r * 0.03f + r * 0.04f, r * 0.03f), r * 0.04f, White);
                }
            }

            // Nose + teeth.
            p.OutlinedEllipse(c + new Vector2(0, -r * 0.2f), r * 0.15f, r * 0.11f, Palette.Nose, o * 0.6f);
            p.Rect(new Rect(c.x - r * 0.12f - o * 0.5f, c.y - r * 0.56f - o * 0.5f, r * 0.24f + o, r * 0.2f + o * 0.5f), Ink);
            p.Rect(new Rect(c.x - r * 0.12f, c.y - r * 0.56f, r * 0.11f, r * 0.2f), White);
            p.Rect(new Rect(c.x + r * 0.01f, c.y - r * 0.56f, r * 0.11f, r * 0.2f), White);

            if (hit)
            {
                // Dizzy stars orbiting the head.
                for (int k = 0; k < 3; k++)
                {
                    float a = time * 6f + k * Mathf.PI * 2 / 3;
                    var sp = c + new Vector2(Mathf.Cos(a) * r * 0.95f, r * 1.05f + Mathf.Sin(a) * r * 0.22f);
                    p.Star(sp, r * 0.2f + o * 0.6f, r * 0.09f + o * 0.3f, Ink, 5, a);
                    p.Star(sp, r * 0.2f, r * 0.09f, Palette.Gold, 5, a);
                }
            }
            else if (golden)
            {
                Crown(p, c + new Vector2(0, r * 0.86f), r * 0.95f, o);
            }
            if (kind == Critter.Mischief) Bomb(p, c + new Vector2(r * 0.05f, r * 1.05f), r * 0.5f, o * 0.8f, false, 0f);   // carrying a bomb to send
            else if (kind == Critter.Steel) SteelHelmet(p, c, r, dents);
            else if (kind == Critter.Visitor) VisitorHat(p, c, r);
            else if (team.HasValue && !golden)
            {
                if (hatTilt == 0) HardHat(p, c, r, team.Value);
                else TiltedHardHat(p, c, r, team.Value, hatTilt);
            }
        }

        /// <summary>
        /// A critter seen popping out of a round hole from above: just the round head (no body),
        /// sized so the whole thing, hat and ears included, fits in a circle of <paramref name="radius"/>.
        /// </summary>
        public static void PaintCritterRound(Painter p, Vector2 c, float radius, Critter kind, bool hit, float time, Color? team,
            float hatTilt = 0, bool missingEar = false)
        {
            float r = radius * 0.86f;   // head radius; ears, hat and crown stay inside the radius
            PaintCritter(p, c - new Vector2(0, r * 0.1f), r / 0.27f, kind, hit, time, 0, team, 0, hatTilt, missingEar);
        }

        /// <summary>A rounded hard hat in a team colour, sitting on the head above the eyes.</summary>
        static void HardHat(Painter p, Vector2 c, float r, Color col)
        {
            var baseC = c + new Vector2(0, r * 0.4f);
            var dome = domeBuf;
            Painter.EllipsePoints(dome, baseC, r * 0.95f, r * 0.72f, 0, Mathf.PI, 22);
            p.Polygon(dome, col, baseC + new Vector2(0, r * 0.3f));
            // The seat's emblem on the front (so the hat never relies on colour alone), or the
            // plain ridge stripe for a hat that is nobody's seat (solo grey decoys); and a soft highlight.
            int seat = PlayerStyle.SeatOf(col);
            if (seat >= 0) Emblem(p, baseC + new Vector2(0, r * 0.34f), r * 0.24f, seat, Palette.Darken(col, 0.5f));
            else p.RoundedRect(new Rect(c.x - r * 0.12f, baseC.y, r * 0.24f, r * 0.7f), r * 0.1f, Palette.Darken(col, 0.18f));
            p.Ellipse(baseC + new Vector2(-r * 0.5f, r * 0.42f), r * 0.14f, r * 0.08f, new Color(1, 1, 1, 0.45f));
            // Brim.
            p.RoundedRect(new Rect(c.x - r * 1.12f, baseC.y - r * 0.12f, r * 2.24f, r * 0.22f), r * 0.11f, Palette.Darken(col, 0.3f));
        }

        /// <summary>The same hard hat knocked askew by <paramref name="degrees"/>, turned about the middle of its
        /// brim. Drawn from turned points (the straight hat's rounded rects can't turn).</summary>
        static void TiltedHardHat(Painter p, Vector2 c, float r, Color col, float degrees)
        {
            var baseC = c + new Vector2(0, r * 0.4f);
            float a = degrees * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a);
            Vector2 Turn(Vector2 q) { var d = q - baseC; return baseC + new Vector2(d.x * cs - d.y * sn, d.x * sn + d.y * cs); }
            var dome = domeBuf;
            Painter.EllipsePoints(dome, baseC, r * 0.95f, r * 0.72f, 0, Mathf.PI, 22);
            for (int k = 0; k < dome.Count; k++) dome[k] = Turn(dome[k]);
            p.Polygon(dome, col, Turn(baseC + new Vector2(0, r * 0.3f)));
            int seat = PlayerStyle.SeatOf(col);
            if (seat >= 0) Emblem(p, Turn(baseC + new Vector2(0, r * 0.34f)), r * 0.24f, seat, Palette.Darken(col, 0.5f));
            else p.RotRect(Turn(baseC + new Vector2(0, r * 0.35f)), new Vector2(r * 0.24f, r * 0.7f), a, Palette.Darken(col, 0.18f));
            p.Ellipse(Turn(baseC + new Vector2(-r * 0.5f, r * 0.42f)), r * 0.14f, r * 0.08f, new Color(1, 1, 1, 0.45f));
            // Brim: a turned bar with round ends.
            var brimC = Turn(baseC + new Vector2(0, -r * 0.01f));
            var along = new Vector2(cs, sn) * r * 1.01f;
            var brim = Palette.Darken(col, 0.3f);
            p.RotRect(brimC, new Vector2(r * 2.02f, r * 0.22f), a, brim);
            p.Circle(brimC - along, r * 0.11f, brim);
            p.Circle(brimC + along, r * 0.11f, brim);
        }

        static readonly List<Vector2> emblemBuf = new List<Vector2>(4);

        /// <summary>A seat's emblem, a shape as well as a colour: P1 circle, P2 triangle, P3 square, P4 star.
        /// <paramref name="s"/> is its half-size.</summary>
        public static void Emblem(Painter p, Vector2 c, float s, int seat, Color col)
        {
            switch (seat % 4)
            {
                case 0: p.Circle(c, s * 0.92f, col); break;
                case 1:
                    emblemBuf.Clear();
                    for (int k = 0; k < 3; k++)
                    {
                        float a = Mathf.PI / 2 + k * Mathf.PI * 2 / 3;
                        emblemBuf.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a) - 0.12f) * s * 1.2f);
                    }
                    p.Polygon(emblemBuf, col);
                    break;
                case 2: p.RoundedRect(new Rect(c.x - s * 0.82f, c.y - s * 0.82f, s * 1.64f, s * 1.64f), s * 0.2f, col); break;
                default: p.Star(c, s * 1.18f, s * 0.5f, col, 5); break;
            }
        }

        static readonly Color SteelCol = Palette.Hex(0x56617A);
        static readonly Color VisitorCol = Palette.Hex(0xFFFFFF);
        static readonly Color HiVis = Palette.Hex(0xFF8A1E);

        /// <summary>A dark steel helmet with rivets: takes two bops. Once bopped it shows a bright crack.</summary>
        static void SteelHelmet(Painter p, Vector2 c, float r, int dents)
        {
            var baseC = c + new Vector2(0, r * 0.4f);
            var dome = domeBuf;
            Painter.EllipsePoints(dome, baseC, r * 1.0f, r * 0.8f, 0, Mathf.PI, 22);
            p.Polygon(dome, SteelCol, baseC + new Vector2(0, r * 0.3f));
            // A broad shine and a row of rivets.
            p.Ellipse(baseC + new Vector2(-r * 0.42f, r * 0.46f), r * 0.24f, r * 0.12f, new Color(1, 1, 1, 0.55f));
            for (int k = -2; k <= 2; k++)
                p.Circle(baseC + new Vector2(k * r * 0.36f, r * 0.14f + (Mathf.Abs(k) == 2 ? -r * 0.02f : 0)), r * 0.07f, Palette.Hex(0xC9D1DE));
            // Brim.
            p.RoundedRect(new Rect(c.x - r * 1.14f, baseC.y - r * 0.14f, r * 2.28f, r * 0.24f), r * 0.12f, Palette.Darken(SteelCol, 0.3f));
            if (dents > 0)
            {
                // A zig-zag crack across the dome.
                var a = baseC + new Vector2(-r * 0.15f, r * 0.78f);
                var b = baseC + new Vector2(r * 0.08f, r * 0.52f);
                var d = baseC + new Vector2(-r * 0.1f, r * 0.34f);
                var e = baseC + new Vector2(r * 0.2f, r * 0.12f);
                float w = r * 0.1f;
                p.Line(a, b, w, Palette.Cream); p.Line(b, d, w, Palette.Cream); p.Line(d, e, w, Palette.Cream);
            }
        }

        /// <summary>A white visitor's hat with a hi-vis band: a guest, not anyone's mole. Leave it alone!</summary>
        static void VisitorHat(Painter p, Vector2 c, float r)
        {
            var baseC = c + new Vector2(0, r * 0.4f);
            var dome = domeBuf;
            Painter.EllipsePoints(dome, baseC, r * 0.95f, r * 0.72f, 0, Mathf.PI, 22);
            p.Polygon(dome, VisitorCol, baseC + new Vector2(0, r * 0.3f));
            // Hi-vis band across the dome, and a reflective white stripe through it.
            p.Rect(new Rect(c.x - r * 0.9f, baseC.y + r * 0.1f, r * 1.8f, r * 0.26f), HiVis);
            p.Rect(new Rect(c.x - r * 0.88f, baseC.y + r * 0.19f, r * 1.76f, r * 0.07f), Palette.Hex(0xFFE7C2));
            // Brim.
            p.RoundedRect(new Rect(c.x - r * 1.12f, baseC.y - r * 0.12f, r * 2.24f, r * 0.22f), r * 0.11f, Palette.Hex(0xDCE1EA));
        }

        static void Bomb(Painter p, Vector2 c, float r, float o, bool hit, float time)
        {
            if (hit)
            {
                p.Star(c, r * 1.5f + o, r * 0.7f + o, Ink, 10, time);
                p.Star(c, r * 1.5f, r * 0.7f, Palette.Orange, 10, time);
                p.Star(c, r * 0.95f, r * 0.45f, Palette.Gold, 8, -time);
                return;
            }
            float br = r * 0.95f;
            // Fuse first (behind the cap).
            var f0 = c + new Vector2(0, br * 1.05f);
            var f1 = c + new Vector2(br * 0.25f, br * 1.38f);
            var f2 = c + new Vector2(br * 0.5f, br * 1.42f);
            var fuse = fuseBuf;
            fuse[0] = f0; fuse[1] = f1; fuse[2] = f2;
            p.Polyline(fuse, br * 0.12f + o, Ink);
            p.Polyline(fuse, br * 0.12f, Palette.Fuse);
            // Body.
            p.OutlinedCircle(c, br, Palette.BombBody, o);
            p.Ellipse(c + new Vector2(-br * 0.35f, br * 0.38f), br * 0.26f, br * 0.18f, new Color(1, 1, 1, 0.35f));
            p.Circle(c + new Vector2(-br * 0.12f, br * 0.58f), br * 0.07f, new Color(1, 1, 1, 0.35f));
            // Cap.
            p.OutlinedRoundedRect(new Rect(c.x - br * 0.24f, c.y + br * 0.82f, br * 0.48f, br * 0.26f), br * 0.06f, Palette.Hex(0x5A5470), o * 0.8f);
            // Angry little eyes so the bomb reads as a "bad guy".
            foreach (float sx in Sides)
            {
                var e = c + new Vector2(sx * br * 0.32f, -br * 0.05f);
                p.Circle(e, br * 0.15f, White);
                p.Circle(e + new Vector2(sx * -br * 0.03f, -br * 0.02f), br * 0.08f, Ink);
                p.Line(e + new Vector2(-sx * br * 0.2f, br * 0.24f), e + new Vector2(sx * br * 0.14f, br * 0.12f), br * 0.07f, Ink);
            }
            // Flickering spark.
            float flick = 0.8f + 0.25f * Mathf.Sin(time * 40f);
            p.Star(f2, br * 0.32f * flick, br * 0.12f, Palette.Orange, 6, time * 9f);
            p.Star(f2, br * 0.18f * flick, br * 0.07f, Palette.Gold, 6, -time * 9f);
        }

        // ── Small icons ──────────────────────────────────────────────────────────────────

        public static void Crown(Painter p, Vector2 baseCenter, float w, float o, Color? fill = null)
        {
            var b = baseCenter;
            var world = crownBuf;
            world.Clear();
            foreach (var q in CrownShape) world.Add(b + q * w);
            if (o * Palette.LineScale > 0) p.Polyline(world, o * 2f, Ink, closed: true);
            p.Polygon(world, fill ?? Palette.Gold, b + new Vector2(0, w * 0.15f));
            foreach (var tip in CrownTips) p.OutlinedCircle(world[tip], w * 0.07f, Palette.Cream, o * 0.6f);
        }

        /// <summary>A round player avatar: a blob in the player's colour with a face.</summary>
        public static void Face(Painter p, Rect rect, Color col, Mood mood = Mood.Happy, float blink = 0)
        {
            float s = Mathf.Min(rect.width, rect.height);
            var c = rect.center;
            float r = s * 0.44f, o = Palette.Line(s * 0.05f);
            p.OutlinedCircle(c, r, col, o);
            p.Ellipse(c + new Vector2(-r * 0.3f, r * 0.45f), r * 0.3f, r * 0.16f, new Color(1, 1, 1, 0.35f));   // shine
            foreach (float sx in new[] { -1f, 1f })
            {
                var e = c + new Vector2(sx * r * 0.33f, r * 0.12f);
                if (mood == Mood.Cool)
                {
                    p.RoundedRect(new Rect(e.x - r * 0.24f, e.y - r * 0.12f, r * 0.48f, r * 0.24f), r * 0.08f, Ink);
                    continue;
                }
                if (mood == Mood.Sad)
                {
                    p.Line(e + new Vector2(-r * 0.12f, -r * 0.02f), e + new Vector2(r * 0.12f, r * 0.02f * -sx), r * 0.08f, Ink);
                    continue;
                }
                float eh = Mathf.Lerp(r * 0.2f, r * 0.03f, blink);
                p.Ellipse(e, r * 0.16f, eh, White);
                if (blink < 0.6f) p.Circle(e + new Vector2(0, -r * 0.03f), r * 0.09f, Ink);
            }
            if (mood == Mood.Cool) p.Line(c + new Vector2(-r * 0.12f, r * 0.12f), c + new Vector2(r * 0.12f, r * 0.12f), r * 0.07f, Ink);
            if (mood == Mood.Fierce)
                foreach (float sx in new[] { -1f, 1f })   // slanted brows
                    p.Line(c + new Vector2(sx * r * 0.52f, r * 0.42f), c + new Vector2(sx * r * 0.14f, r * 0.3f), r * 0.1f, Ink);
            // Cheeks.
            foreach (float sx in new[] { -1f, 1f })
                p.Ellipse(c + new Vector2(sx * r * 0.62f, -r * 0.18f), r * 0.14f, r * 0.08f, new Color(1, 0.55f, 0.6f, 0.55f));
            // Mouth.
            if (mood == Mood.Wow)
                p.OutlinedEllipse(c + new Vector2(0, -r * 0.36f), r * 0.16f, r * 0.2f, Palette.Hex(0x8C2340), o * 0.5f);
            else
            {
                float curve = mood == Mood.Sad ? -1f : 1f;
                var mouth = new List<Vector2>();
                for (int k = 0; k <= 10; k++)
                {
                    float x = Mathf.Lerp(-0.28f, 0.28f, k / 10f);
                    mouth.Add(c + new Vector2(x * r, (-0.3f - curve * (0.08f - x * x)) * r - (mood == Mood.Sad ? r * 0.12f : 0)));
                }
                p.Polyline(mouth, r * 0.09f, Ink);
            }
        }

        public static void Trophy(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            float o = Palette.Line(s * 0.045f);
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            var gold = Palette.Gold;
            var dark = Palette.Darken(Palette.Gold, 0.3f);
            p.Annulus(P(-0.3f, 0.18f), s * 0.11f, s * 0.06f + o * 2, Ink);
            p.Annulus(P(0.3f, 0.18f), s * 0.11f, s * 0.06f + o * 2, Ink);
            p.Annulus(P(-0.3f, 0.18f), s * 0.11f, s * 0.06f, dark);
            p.Annulus(P(0.3f, 0.18f), s * 0.11f, s * 0.06f, dark);
            var cup = new[] { P(-0.3f, 0.42f), P(0.3f, 0.42f), P(0.24f, 0.04f), P(0.1f, -0.08f), P(-0.1f, -0.08f), P(-0.24f, 0.04f) };
            p.Polyline(cup, o * 2, Ink, closed: true);
            p.Polygon(cup, gold);
            p.Polygon(new[] { P(-0.22f, 0.38f), P(-0.1f, 0.38f), P(-0.06f, 0.0f), P(-0.15f, 0.04f) }, new Color(1, 1, 1, 0.4f));
            p.OutlinedRoundedRect(new Rect(P(-0.06f, -0.28f), new Vector2(0.12f, 0.2f) * s), 0, dark, o);
            p.OutlinedRoundedRect(new Rect(P(-0.24f, -0.44f), new Vector2(0.48f, 0.16f) * s), s * 0.04f, gold, o);
            p.Star(P(0, 0.2f), s * 0.1f, s * 0.045f, Palette.Cream, 5);
        }

        public static void Medal(Painter p, Rect r, int rank)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            float o = Palette.Line(s * 0.05f);
            var col = rank switch { 0 => Palette.Gold, 1 => Palette.Hex(0xC9D3E6), 2 => Palette.Hex(0xE0915A), _ => Palette.Hex(0x8D86B5) };
            p.OutlinedCircle(c, s * 0.42f, col, o);
            p.Circle(c, s * 0.3f, Palette.Lighten(col, 0.3f));
        }

        // ── Game card icons ──────────────────────────────────────────────────────────────

        public static void MoleCard(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var ground = Palette.Grass;
            var holeC = new Vector2(r.center.x, r.yMin + s * 0.26f);
            float rx = s * 0.44f, ry = rx * 0.4f;
            p.Ellipse(holeC, rx * 1.14f, ry * 1.3f, Palette.A(Palette.Darken(ground, 0.25f), 0.3f));
            p.Ellipse(holeC, rx, ry, Palette.Darken(ground, 0.34f));
            p.Ellipse(holeC + new Vector2(0, ry * 0.08f), rx * 0.84f, ry * 0.72f, Palette.Darken(ground, 0.55f));
            // A small mole half out of the hole: head + a short body, then the front lip over it.
            float k = s * 0.95f, hr = k * 0.27f;
            PaintCritter(p, new Vector2(r.center.x, holeC.y + hr * 1.45f), k, Critter.Mole, false, 0, hr * 1.45f, PlayerStyle.Color(0));
            var lip = Painter.EllipsePoints(holeC, rx * 0.92f, ry * 0.86f, Mathf.PI * 1.02f, Mathf.PI * 1.98f, 24);
            p.Polyline(lip, ry * 0.3f, Palette.Darken(ground, 0.34f));
        }

        public static void TapCard(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center + new Vector2(0, s * 0.02f);
            float o = Palette.Line(s * 0.035f);
            p.Annulus(c, s * 0.44f, s * 0.04f, new Color(1, 1, 1, 0.45f));
            p.Annulus(c, s * 0.34f, s * 0.05f, new Color(1, 1, 1, 0.7f));
            // A big red arcade button.
            p.OutlinedEllipse(c + new Vector2(0, -s * 0.05f), s * 0.26f, s * 0.2f, Palette.Darken(Palette.Bad, 0.35f), o);
            p.OutlinedEllipse(c + new Vector2(0, s * 0.02f), s * 0.26f, s * 0.2f, Palette.Bad, o);
            p.Ellipse(c + new Vector2(-s * 0.08f, s * 0.08f), s * 0.08f, s * 0.04f, new Color(1, 1, 1, 0.5f));
            // Speed lines.
            for (int k = -1; k <= 1; k++)
                p.Line(c + new Vector2(s * (0.3f + 0.05f * Mathf.Abs(k)), s * (0.3f + 0.1f * k)),
                       c + new Vector2(s * (0.42f + 0.05f * Mathf.Abs(k)), s * (0.38f + 0.13f * k)), s * 0.035f, Palette.Cream);
        }

        public static void BoltCard(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            float o = Palette.Line(s * 0.035f);
            var bolt = new[] { P(0.1f, 0.48f), P(-0.26f, -0.04f), P(0.0f, -0.04f), P(-0.12f, -0.48f), P(0.28f, 0.08f), P(0.02f, 0.08f), P(0.2f, 0.48f) };
            p.Polyline(bolt, o * 2, Palette.Ink, closed: true);
            // Two convex halves make the zig-zag.
            p.Polygon(new[] { P(0.1f, 0.48f), P(-0.26f, -0.04f), P(0.0f, -0.04f), P(0.2f, 0.48f) }, Palette.Gold);
            p.Polygon(new[] { P(-0.04f, 0.08f), P(0.28f, 0.08f), P(-0.12f, -0.48f) }, Palette.Gold);
            p.Polygon(new[] { P(-0.035f, 0.08f), P(0.27f, 0.08f), P(0.005f, -0.04f), P(-0.04f, 0.04f) }, Palette.Gold);
            p.Polygon(new[] { P(0.12f, 0.42f), P(0.17f, 0.42f), P(-0.05f, 0.04f), P(-0.12f, 0.0f) }, new Color(1, 1, 1, 0.5f));
        }

        public static void MathCard(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            float o = Palette.Line(s * 0.035f);
            // Chalk-board tile with a plus and a times sign.
            var tile = new Rect(c.x - s * 0.4f, c.y - s * 0.32f, s * 0.8f, s * 0.64f);
            p.OutlinedRoundedRect(tile, s * 0.1f, Palette.Cream, o);
            float w = s * 0.07f;
            var a = c + new Vector2(-s * 0.17f, 0);
            p.Line(a + new Vector2(-s * 0.12f, 0), a + new Vector2(s * 0.12f, 0), w, Palette.Pink);
            p.Line(a + new Vector2(0, -s * 0.12f), a + new Vector2(0, s * 0.12f), w, Palette.Pink);
            var b = c + new Vector2(s * 0.17f, 0);
            p.Line(b + new Vector2(-s * 0.09f, -s * 0.09f), b + new Vector2(s * 0.09f, s * 0.09f), w, Palette.Teal);
            p.Line(b + new Vector2(-s * 0.09f, s * 0.09f), b + new Vector2(s * 0.09f, -s * 0.09f), w, Palette.Teal);
        }

        public static void Speaker(Painter p, Rect r, bool on)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            p.Polygon(new[] { P(-0.3f, -0.1f), P(-0.15f, -0.1f), P(0.05f, -0.28f), P(0.05f, 0.28f), P(-0.15f, 0.1f), P(-0.3f, 0.1f) }, Palette.Ink, P(-0.1f, 0));
            if (on)
            {
                p.Polyline(Painter.EllipsePoints(P(0.05f, 0), s * 0.16f, s * 0.16f, -0.8f, 0.8f, 10), s * 0.06f, Palette.Ink);
                p.Polyline(Painter.EllipsePoints(P(0.05f, 0), s * 0.3f, s * 0.3f, -0.8f, 0.8f, 12), s * 0.06f, Palette.Ink);
            }
            else
            {
                p.Line(P(0.15f, -0.13f), P(0.38f, 0.13f), s * 0.07f, Palette.Bad);
                p.Line(P(0.15f, 0.13f), P(0.38f, -0.13f), s * 0.07f, Palette.Bad);
            }
        }

        public static void Note(Painter p, Rect r, bool on)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            p.Ellipse(P(-0.16f, -0.2f), s * 0.12f, s * 0.09f, Palette.Ink);
            p.Ellipse(P(0.2f, -0.12f), s * 0.12f, s * 0.09f, Palette.Ink);
            p.Line(P(-0.06f, -0.2f), P(-0.06f, 0.3f), s * 0.06f, Palette.Ink);
            p.Line(P(0.3f, -0.12f), P(0.3f, 0.36f), s * 0.06f, Palette.Ink);
            p.Polygon(new[] { P(-0.09f, 0.3f), P(0.33f, 0.38f), P(0.33f, 0.24f), P(-0.09f, 0.16f) }, Palette.Ink);
            if (!on) p.Line(P(-0.34f, -0.34f), P(0.38f, 0.38f), s * 0.08f, Palette.Bad);
        }

        /// <summary>A rounded "back" chevron.</summary>
        public static void Back(Painter p, Rect r, Color col)
        {
            var c = r.center;
            float d = Mathf.Min(r.width, r.height) * 0.17f, w = Mathf.Min(r.width, r.height) * 0.11f;
            p.Line(c + new Vector2(d * 0.5f, d * 1.1f), c + new Vector2(-d * 0.6f, 0), w, col);
            p.Line(c + new Vector2(-d * 0.6f, 0), c + new Vector2(d * 0.5f, -d * 1.1f), w, col);
            p.Circle(c + new Vector2(-d * 0.6f, 0), w / 2, col);
        }

        public static void Cross(Painter p, Rect r)
        {
            var c = r.center;
            float d = Mathf.Min(r.width, r.height) * 0.2f, w = Mathf.Min(r.width, r.height) * 0.12f;
            p.Line(c + new Vector2(-d, d), c + new Vector2(d, -d), w, Palette.Ink);
            p.Line(c + new Vector2(-d, -d), c + new Vector2(d, d), w, Palette.Ink);
        }
    }
}
