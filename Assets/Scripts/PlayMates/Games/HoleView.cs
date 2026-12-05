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
        const float WidthK = 0.86f;      // head radius as a fraction of the hole's half-width: the mole fills the hole
        const float HeadUp = 1.15f;      // head centre above the rim when fully up, in head radii
        const float HideDepth = 2.8f;    // how far it sinks when hidden, in head radii (crown/spark included)

        /// <summary>Head radius for a hole rect: the mole is as wide as the hole's opening.</summary>
        static float HeadR(Rect r) => Radii(r).x * WidthK;

        public Icons.Critter Kind { get; private set; }
        /// <summary>Whose mole it is: a player index, or -1 for none (golden, bombs, decoys).</summary>
        public int Team { get; private set; } = -1;
        public bool Up { get; private set; }     // visible above the rim, and whackable
        public bool Hit { get; private set; }
        public int Ttl;                          // ticks until it ducks back down
        /// <summary>The ground colour the hole is dug into (the player's zone colour).</summary>
        public Color Ground = Palette.Grass;

        Color? teamColor;
        RectTransform rt, critterRT;
        ShapeGraphic critter;

        // Rise animation: 0 = hidden below the rim, 1 = fully up.
        float rise, from, to, t, dur;
        bool back;
        float squashT = -1, upTime;

        public RectTransform Rect => rt;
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
                var c = new Vector2(r.center.x, r.yMin + r.height * Rim);
                var rad = Radii(r);
                p.Ellipse(c, rad.x * 1.14f, rad.y * 1.3f, Palette.A(Palette.Darken(Ground, 0.25f), 0.22f));   // soft glow
                p.Ellipse(c, rad.x, rad.y, Palette.Darken(Ground, 0.34f));                                    // ring
                p.Ellipse(c + new Vector2(0, rad.y * 0.08f), rad.x * 0.84f, rad.y * 0.72f, Palette.Darken(Ground, 0.55f));   // pit
            }, "Dirt");

            // Clip region: everything above the rim line.
            var clip = UI.Rect("Clip", rt);
            clip.anchorMin = new Vector2(-0.2f, Rim);
            clip.anchorMax = new Vector2(1.2f, 1.6f);
            clip.offsetMin = clip.offsetMax = Vector2.zero;
            UI.ClipChildren(clip);   // stencil mask, so holes in rotated zones still show their critter

            // The critter's rect equals the hole's rect (expressed in the wider, taller clip's anchors),
            // then slides vertically.
            critterRT = UI.Rect("Critter", clip);
            critterRT.anchorMin = new Vector2(0.2f / 1.4f, -Rim / (1.6f - Rim));
            critterRT.anchorMax = new Vector2(1.2f / 1.4f, (1 - Rim) / (1.6f - Rim));
            critterRT.offsetMin = critterRT.offsetMax = Vector2.zero;
            critterRT.pivot = new Vector2(0.5f, Rim);   // squash from the rim
            critter = critterRT.gameObject.AddComponent<ShapeGraphic>();
            critter.raycastTarget = false;
            critter.Paint = (p, r) =>
                Icons.PaintCritter(p, new Vector2(r.center.x, r.yMin + r.height * Rim + HeadR(r) * HeadUp), HeadR(r) / 0.27f, Kind, Hit, upTime, -1, teamColor);

            // Front lip of the ring, over the critter's body so it rises out of the hole.
            UI.Shape(rt, (p, r) =>
            {
                var c = new Vector2(r.center.x, r.yMin + r.height * Rim);
                var rad = Radii(r);
                var pts = Painter.EllipsePoints(c, rad.x * 0.92f, rad.y * 0.86f, Mathf.PI * 1.02f, Mathf.PI * 1.98f, 32);
                p.Polyline(pts, rad.y * 0.3f, Palette.Darken(Ground, 0.34f));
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
            Ttl = ticks;
            upTime = 0;
            critterRT.localScale = Vector3.one;
            squashT = -1;
            critter.Redraw();
            Animate(1, 0.26f, true);
        }

        public void Duck()
        {
            Up = false;
            Animate(0, 0.18f, false);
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
                critter.Redraw();   // golden sparkles, bomb spark and dizzy stars animate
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
                critterRT.localEulerAngles = new Vector3(0, 0, Mathf.MoveTowardsAngle(critterRT.localEulerAngles.z, 0, 120f * Time.deltaTime));
        }

        void Place()
        {
            critterRT.anchoredPosition = new Vector2(0, Mathf.LerpUnclamped(-HideDepth * HeadR(rt.rect), 0f, rise));
            critter.enabled = rise > 0.01f || dur > 0;   // nothing can peek out while hidden
        }

        void OnRectTransformDimensionsChange()
        {
            if (critterRT != null) Place();
        }
    }
}
