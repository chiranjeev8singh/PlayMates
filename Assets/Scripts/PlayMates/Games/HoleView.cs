using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// One hole on a Whack-a-Mole board: a flat, tone-on-tone oval dug into the player's colour.
    /// A small critter rises up out of it (clipped at the rim by a stencil mask, with the hole's
    /// front lip drawn over its body), wobbles while it waits, squashes when whacked and sinks
    /// back down. The critter is about half the hole's width, so it always sits inside the hole.
    /// </summary>
    public class HoleView : MonoBehaviour
    {
        const float Rim = 0.3f;          // rim line (hole centre) from the bottom, as a fraction of the rect
        const float WidthK = 0.82f;      // head radius as a fraction of the hole's half-width: the mole fills the hole
        const float HeadUp = 1.15f;      // head centre above the rim when fully up, in head radii
        const float HideDepth = 2.8f;    // how far it sinks when hidden, in head radii (crown/spark included)

        /// <summary>Head radius for a hole rect: the mole is as wide as the hole's opening.</summary>
        static float HeadR(Rect r) => Radii(r).x * WidthK;

        public Icons.Critter Kind { get; private set; }
        /// <summary>Whose mole it is: a player index, or -1 for none (golden, bombs, decoys).</summary>
        public int Team { get; private set; } = -1;
        public bool Up { get; private set; }     // visible above the rim, and whackable
        public bool Hit { get; private set; }
        /// <summary>Bops a steel helmet has taken without going down (it needs two).</summary>
        public int Dents { get; private set; }
        public int Ttl;                          // ticks until it ducks back down
        /// <summary>The ground colour the hole is dug into (the player's zone colour).</summary>
        public Color Ground = Palette.Grass;

        Color? teamColor;
        RectTransform rt, critterRT;
        ShapeGraphic critter, shade, maskShape;

        // Rise animation: 0 = hidden below the rim, 1 = fully up.
        float rise, from, to, t, dur;
        bool back;
        float squashT = -1, upTime;

        public RectTransform Rect => rt;

        /// <summary>Can be whacked now: up and not yet hit, or still mostly visible in the first moment
        /// of ducking back down (a short grace, so a tap on a mole you can clearly see still counts).</summary>
        public bool Whackable => !Hit && ((Up && upTime >= MinShowSeconds) || (grace && rise > GraceRise && dur > 0 && to == 0));
        bool grace = true;   // false once another board's player has taken this critter
        /// <summary>Another board's player took this critter (it ducked with no grace): no late bop.</summary>
        public bool Taken => !grace;
        const float GraceRise = 0.5f;   // the duck eases in, so this is the first ~0.13 s of the 0.18 s sink
        /// <summary>A mole can't be hit until it has been showing this long (~4 frames at 60 fps): no hitting
        /// it on the frame it pops, before anyone can see it. The rise eases out fast, so it is well up by then.</summary>
        const float MinShowSeconds = 0.07f;

        /// <summary>Anything of the critter is showing (rising, up, or still sinking).</summary>
        public bool Visible => rise > 0.01f || dur > 0;

        /// <summary>The critter's picture changes over time (golden sparkles, bomb spark, dizzy stars),
        /// so its mesh has to be rebuilt every frame. A plain mole only moves, which needs no rebuild.</summary>
        bool AnimatedPicture => Hit || Kind == Icons.Critter.Golden || Kind == Icons.Critter.Bomb;

        /// <summary>The critter, for aiming effects.</summary>
        public RectTransform CritterRect => critterRT;

        public static HoleView Create(Transform parent, Color ground)
        {
            var rt = UI.Rect("Hole", parent);
            var hv = rt.gameObject.AddComponent<HoleView>();
            hv.Ground = ground;
            hv.Build(rt);
            return hv;
        }

        /// <summary>The hole's oval radii for a rect: wide and shallow, as if seen from above at an angle.</summary>
        static readonly Vector2 PitK = new Vector2(0.84f, 0.72f);   // opening radii, as a fraction of the ring's
        Color RingCol => Palette.Darken(Ground, 0.34f);
        Color PitCol => Palette.Darken(Ground, 0.55f);
        static Vector2 RimCentre(Rect r) => new Vector2(r.center.x, r.yMin + r.height * Rim);
        static Vector2 PitCentre(Rect r) => RimCentre(r) + new Vector2(0, Radii(r).y * 0.08f);
        /// <summary>The hole's rect inside the clip's rect (the clip spans x -0.2..1.2 and y 0..1.6 of the hole).</summary>
        static Rect HoleRectIn(Rect clip)
        {
            float w = clip.width / 1.4f, h = clip.height / 1.6f;
            return new Rect(clip.xMin + 0.2f * w, clip.yMin, w, h);
        }

        static Vector2 Radii(Rect r)
        {
            float rx = Mathf.Min(r.width * 0.46f, r.height * 0.36f);   // capped so tall moles never cover the row above
            return new Vector2(rx, rx * 0.4f);
        }

        void Build(RectTransform root)
        {
            rt = root;
            UI.Shape(rt, (p, r) =>
            {
                var c = RimCentre(r);
                var rad = Radii(r);
                p.Ellipse(c, rad.x * 1.14f, rad.y * 1.3f, Palette.A(Palette.Darken(Ground, 0.25f), 0.22f));   // soft glow
                p.Ellipse(c, rad.x, rad.y, RingCol);                                                          // ring
                p.Ellipse(PitCentre(r), rad.x * PitK.x, rad.y * PitK.y, PitCol);                              // pit
            }, "Dirt");

            // Mask: everything above the rim line, plus the hole's opening below it. So the mole's body
            // ends exactly on the front edge of the opening, as if it were standing down inside the hole.
            var clip = UI.Rect("Clip", rt);
            clip.anchorMin = new Vector2(-0.2f, 0f);
            clip.anchorMax = new Vector2(1.2f, 1.6f);
            clip.offsetMin = clip.offsetMax = Vector2.zero;
            maskShape = clip.gameObject.AddComponent<ShapeGraphic>();
            maskShape.raycastTarget = false;
            maskShape.Paint = (p, r) =>
            {
                var hole = HoleRectIn(r);
                var c = RimCentre(hole);
                var rad = Radii(hole);
                p.Rect(new Rect(r.xMin, c.y, r.width, r.yMax - c.y), Color.white);
                p.Ellipse(PitCentre(hole), rad.x * PitK.x, rad.y * PitK.y, Color.white);
            };
            clip.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;

            // The critter's rect equals the hole's rect (in the clip's anchors), then slides vertically.
            critterRT = UI.Rect("Critter", clip);
            critterRT.anchorMin = new Vector2(0.2f / 1.4f, 0f);
            critterRT.anchorMax = new Vector2(1.2f / 1.4f, 1f / 1.6f);
            critterRT.offsetMin = critterRT.offsetMax = Vector2.zero;
            critterRT.pivot = new Vector2(0.5f, Rim);   // squash from the rim
            critter = critterRT.gameObject.AddComponent<ShapeGraphic>();
            critter.raycastTarget = false;
            critter.Paint = (p, r) =>
                Icons.PaintCritter(p, new Vector2(r.center.x, r.yMin + r.height * Rim + HeadR(r) * (Kind == Icons.Critter.Bomb ? 0.45f : HeadUp)), HeadR(r) / 0.27f, Kind, Hit, upTime, -1, teamColor, Dents);
            // The critter is itself a mask, so the hole's shadow can fall on it and nowhere else.
            critterRT.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = true;

            // Shadow inside the hole: the part of the body down in the opening fades into the dark.
            // It stays fixed to the hole while the critter moves, so it is drawn against the current offset.
            var shadeRT = UI.Rect("Shade", critterRT).Stretch();
            shadeRT.pivot = new Vector2(0.5f, Rim);   // same local space as the critter
            shade = shadeRT.gameObject.AddComponent<ShapeGraphic>();
            shade.raycastTarget = false;
            shade.Paint = (p, r) =>
            {
                float off = critterRT.anchoredPosition.y;
                var hole = new Rect(r.x, r.y - off, r.width, r.height);
                var c = RimCentre(hole);
                var rad = Radii(hole);
                float x0 = c.x - rad.x * 1.3f, w = rad.x * 2.6f;
                var dark = Palette.A(PitCol, 0.75f);
                float yb = c.y - rad.y * 0.35f, yt = c.y + rad.y * 0.75f;
                p.GradientRect(new Rect(x0, yb - rad.y * 3f, w, rad.y * 3f), dark, dark);   // unfeathered, so it meets the gradient with no seam
                p.GradientRect(new Rect(x0, yb, w, yt - yb), dark, Palette.A(PitCol, 0f));
            };

            // Front edge of the opening, over the body so the join is crisp.
            UI.Shape(rt, (p, r) =>
            {
                var rad = Radii(r);
                var pts = Painter.EllipsePoints(PitCentre(r), rad.x * PitK.x, rad.y * PitK.y, Mathf.PI * 1.0f, Mathf.PI * 2.0f, 36);
                p.Polyline(pts, rad.y * 0.16f, RingCol);
            }, "Lip");

            Place();
        }

        /// <param name="team">Player index whose hat it wears; -1 no hat; -2 a grey decoy hat.</param>
        public void PopUp(Icons.Critter kind, int ticks, int team = -1)
        {
            Kind = kind;
            Team = kind == Icons.Critter.Mole ? team : -1;
            teamColor = Team >= 0 ? PlayerStyle.Color(Team) : Team == -2 ? Palette.Hex(0x9AA3B8) : (Color?)null;
            Up = true;
            Hit = false;
            Dents = 0;
            grace = true;
            Ttl = ticks;
            upTime = 0;
            critterRT.localScale = Vector3.one;
            squashT = -1;
            critter.Redraw();
            Animate(1, 0.26f, true);
        }

        /// <param name="grace">False when it was taken on another board: no late bop while it sinks.</param>
        public void Duck(float seconds = 0.18f, bool grace = true)
        {
            Up = false;
            this.grace = grace;
            Animate(0, seconds, false);
        }

        /// <summary>A bop on a steel helmet that doesn't knock it down yet: it cracks, the mole flinches,
        /// and it stays up a little longer so there's time for the second bop.</summary>
        public void Dent()
        {
            Dents++;
            Ttl = Mathf.Max(Ttl, 6);
            if (!Up)
            {
                // Bopped in the grace moment as it sank: it pops back up, so the second bop is possible.
                Up = true;
                grace = true;
                Animate(1, 0.15f, true);
            }
            critter.Redraw();
            squashT = 0.08f;   // a smaller flinch than a knock-out
        }

        public void Whack()
        {
            Hit = true;
            Ttl = 4;   // show the dazed face briefly, then duck
            critter.Redraw();
            squashT = 0;
        }

        void Animate(float target, float duration, bool overshoot)
        {
            from = rise; to = target; t = 0; dur = duration; back = overshoot;
        }

        void Update()
        {
            bool visible = rise > 0.01f || dur > 0;
            if (visible)
            {
                upTime += Time.deltaTime;
                if (AnimatedPicture) critter.Redraw();   // golden sparkles, bomb spark and dizzy stars animate
            }
            if (dur > 0)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float e = back ? Ease.OutBack(k) : k * k;
                rise = Mathf.LerpUnclamped(from, to, e);
                if (k >= 1) dur = 0;
                Place();
            }
            if (squashT >= 0)
            {
                squashT += Time.deltaTime;
                float k = Mathf.Clamp01(squashT / 0.22f);
                critterRT.localScale = Vector3.LerpUnclamped(new Vector3(1.3f, 0.65f, 1), new Vector3(0.95f, 0.95f, 1), Ease.OutElastic(k));
                if (k >= 1) squashT = -1;
            }
            else if (Up && !Hit && dur <= 0)
            {
                // Idle wobble while up, so moles feel alive.
                float w = Mathf.Sin(upTime * 9f) * 0.04f;
                critterRT.localScale = new Vector3(1 + w, 1 - w, 1);
                // ...and waves side to side, leaning from the rim.
                critterRT.localEulerAngles = new Vector3(0, 0, Mathf.Sin(upTime * 5f) * 8f);
            }
            if (!Up || Hit || dur > 0)
            {
                float z = critterRT.localEulerAngles.z;
                if (z != 0f) critterRT.localEulerAngles = new Vector3(0, 0, Mathf.MoveTowardsAngle(z, 0, 120f * Time.deltaTime));
            }
        }

        void Place()
        {
            critterRT.anchoredPosition = new Vector2(0, Mathf.LerpUnclamped(-HideDepth * HeadR(rt.rect), 0f, rise));
            bool visible = rise > 0.01f || dur > 0;
            critter.enabled = visible;   // nothing can peek out while hidden
            if (shade != null)
            {
                shade.enabled = visible;   // never draw the shadow unmasked
                shade.Redraw();            // the shadow stays fixed to the hole, so it is drawn against the offset
            }
            // An idle hole skips its stencil mask entirely (write + pop passes, and the batch breaks
            // around them). Only the graphic is switched off: with the Mask component disabled
            // instead, the white mask shape would render.
            if (maskShape != null) maskShape.enabled = visible;
        }

        void OnRectTransformDimensionsChange()
        {
            if (critterRT != null) Place();
        }
    }
}
