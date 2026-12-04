using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// One hole on a Whack-a-Mole board: the dirt pit, the critter (clipped at the rim by a
    /// stencil mask so it rises out of the ground) and the front lip drawn over it.
    /// </summary>
    public class HoleView : MonoBehaviour
    {
        const float Rim = 0.24f;          // rim height from the bottom, as a fraction of the hole
        const float HiddenY = -1.08f;     // deep enough that no part (bomb spark, crown) peeks out

        public Icons.Critter Kind { get; private set; }
        /// <summary>Whose mole it is: a player index, or -1 for none (golden, bombs, decoys).</summary>
        public int Team { get; private set; } = -1;
        Color? teamColor;
        /// <summary>The ground colour the hole is dug into (the player's zone colour).</summary>
        public Color Ground = Palette.Grass;
        public bool Up { get; private set; }     // visible above the rim, and whackable
        public bool Hit { get; private set; }
        public int Ttl;                          // ticks until it ducks back down

        RectTransform rt, critterRT;
        ShapeGraphic critter;

        // Rise animation: 0 = hidden below the rim, 1 = fully up.
        float rise, from, to, t, dur;
        bool back;
        float squashT = -1, upTime;

        public RectTransform Rect => rt;
        /// <summary>The critter's head, for aiming effects.</summary>
        public RectTransform CritterRect => critterRT;

        public static HoleView Create(Transform parent, Color ground)
        {
            var rt = UI.Rect("Hole", parent);
            var hv = rt.gameObject.AddComponent<HoleView>();
            hv.Ground = ground;
            hv.Build(rt);
            return hv;
        }

        void Build(RectTransform root)
        {
            rt = root;
            UI.Shape(rt, (p, r) =>
            {
                var c = new Vector2(r.center.x, r.yMin + r.height * Rim);
                float rx = r.width * 0.4f, ry = r.height * 0.14f;
                p.Ellipse(c + new Vector2(0, -ry * 0.12f), rx * 1.2f, ry * 1.32f, Palette.A(Palette.Darken(Ground, 0.25f), 0.28f));   // soft glow
                p.Ellipse(c, rx, ry, Palette.Darken(Ground, 0.34f));                                     // ring
                p.Ellipse(c + new Vector2(0, -ry * 0.04f), rx * 0.8f, ry * 0.7f, Palette.Darken(Ground, 0.14f));   // inside
            }, "Dirt");

            // Clip region: everything above the rim line.
            var clip = UI.Rect("Clip", rt);
            clip.anchorMin = new Vector2(-0.2f, Rim);
            clip.anchorMax = new Vector2(1.2f, 1.6f);
            clip.offsetMin = clip.offsetMax = Vector2.zero;
            UI.ClipChildren(clip);   // stencil mask, so holes in rotated zones still show their critter

            // The critter's rect equals the hole's rect, then slides vertically.
            critterRT = UI.Rect("Critter", clip);
            // Same rect as the hole, expressed in the (wider, taller) clip's anchors.
            critterRT.anchorMin = new Vector2(0.2f / 1.4f, -Rim / (1.6f - Rim));
            critterRT.anchorMax = new Vector2(1.2f / 1.4f, (1 - Rim) / (1.6f - Rim));
            critterRT.offsetMin = critterRT.offsetMax = Vector2.zero;
            critterRT.pivot = new Vector2(0.5f, 0.2f);   // squash from near the rim
            critter = critterRT.gameObject.AddComponent<ShapeGraphic>();
            critter.raycastTarget = false;
            critter.Paint = (p, r) =>
                Icons.PaintCritter(p, new Vector2(r.center.x, r.yMin + r.height * 0.62f), r.height, Kind, Hit, upTime, -1, teamColor);

            UI.Shape(rt, (p, r) =>
            {
                var c = new Vector2(r.center.x, r.yMin + r.height * Rim);
                float rx = r.width * 0.4f, ry = r.height * 0.14f;
                // Front half of the ring, drawn over the critter so it rises out of the hole.
                var pts = Painter.EllipsePoints(c, rx * 0.9f, ry * 0.85f, Mathf.PI * 1.02f, Mathf.PI * 1.98f, 32);
                p.Polyline(pts, ry * 0.24f, Palette.Darken(Ground, 0.34f));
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
                float w = Mathf.Sin(upTime * 9f) * 0.03f;
                critterRT.localScale = new Vector3(1 + w, 1 - w, 1);
            }
        }

        void Place()
        {
            float s = rt.rect.height;
            critterRT.anchoredPosition = new Vector2(0, Mathf.LerpUnclamped(HiddenY, 0f, rise) * s);
            critter.enabled = rise > 0.01f || dur > 0;   // nothing (e.g. a bomb's spark) can peek out while hidden
        }

        void OnRectTransformDimensionsChange()
        {
            if (critterRT != null) Place();
        }
    }
}
