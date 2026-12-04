using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// One hole on a Whack-a-Mole board, seen from above: a round tone-on-tone ring dug into the
    /// player's colour. A critter pops up *inside* the ring (scales in with a bounce) and always fits
    /// within it, then shrinks back down when it ducks.
    /// </summary>
    public class HoleView : MonoBehaviour
    {
        public Icons.Critter Kind { get; private set; }
        /// <summary>Whose mole it is: a player index, or -1 for none (golden, bombs, decoys).</summary>
        public int Team { get; private set; } = -1;
        public bool Up { get; private set; }     // visible and whackable
        public bool Hit { get; private set; }
        public int Ttl;                          // ticks until it ducks back down
        /// <summary>The ground colour the hole is dug into (the player's zone colour).</summary>
        public Color Ground = Palette.Grass;

        Color? teamColor;
        RectTransform rt, critterRT;
        ShapeGraphic critter;

        // Pop animation: 0 = hidden, 1 = fully up.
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

        /// <summary>Ring radius for a hole rect: the hole is always round, whatever the rect's shape.</summary>
        static float RingRadius(Rect r) => Mathf.Min(r.width, r.height) * 0.46f;

        void Build(RectTransform root)
        {
            rt = root;
            UI.Shape(rt, (p, r) =>
            {
                float R = RingRadius(r);
                var c = r.center;
                p.Circle(c, R * 1.16f, Palette.A(Palette.Darken(Ground, 0.25f), 0.22f));   // soft glow
                p.Circle(c, R, Palette.Darken(Ground, 0.34f));                              // ring
                p.Circle(c, R * 0.85f, Palette.Darken(Ground, 0.14f));                      // inside
            }, "Hole");

            critterRT = UI.Rect("Critter", rt).Stretch();
            critterRT.pivot = new Vector2(0.5f, 0.5f);
            critter = critterRT.gameObject.AddComponent<ShapeGraphic>();
            critter.raycastTarget = false;
            critter.Paint = (p, r) =>
                Icons.PaintCritterRound(p, r.center, RingRadius(r) * 0.86f, Kind, Hit, upTime, teamColor);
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
            squashT = -1;
            critter.Redraw();
            Animate(1, 0.24f, true);
        }

        public void Duck()
        {
            Up = false;
            Animate(0, 0.16f, false);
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
            }
            Place();
        }

        void Place()
        {
            critter.enabled = rise > 0.01f || dur > 0;
            float s = Mathf.Max(0, rise);
            if (squashT >= 0)
            {
                squashT += Time.deltaTime;
                float k = Mathf.Clamp01(squashT / 0.22f);
                var sq = Vector3.LerpUnclamped(new Vector3(1.25f, 0.7f, 1), new Vector3(0.92f, 0.92f, 1), Ease.OutElastic(k));
                critterRT.localScale = sq * s;
                if (k >= 1) squashT = -1;
            }
            else if (Up && !Hit && dur <= 0)
            {
                float w = Mathf.Sin(upTime * 9f) * 0.03f;   // idle wobble so moles feel alive
                critterRT.localScale = new Vector3((1 + w) * s, (1 - w) * s, 1);
            }
            else critterRT.localScale = new Vector3(s, s, 1);
        }
    }
}
