using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// One hole on a Whack-a-Mole board: the dirt pit, the critter (clipped at the rim by a
    /// RectMask2D so it rises out of the ground) and the front lip drawn over it.
    /// </summary>
    public class HoleView : MonoBehaviour
    {
        const float Rim = 0.22f;   // rim height from the bottom, as a fraction of the hole

        public Icons.Critter Kind { get; private set; }
        public bool Up { get; private set; }     // visible above the rim, and whackable
        public bool Hit { get; private set; }
        public int Ttl;                          // ticks until it ducks back down

        RectTransform rt, critterRT;
        ShapeGraphic critter;

        // Rise animation: 0 = hidden below the rim, 1 = fully up.
        float rise, from, to, t, dur;
        bool back;
        // Squash on hit.
        float squashT = -1;

        public static HoleView Create(Transform parent)
        {
            var rt = UI.Rect("Hole", parent);
            var hv = rt.gameObject.AddComponent<HoleView>();
            hv.Build(rt);
            return hv;
        }

        void Build(RectTransform root)
        {
            rt = root;
            var dirt = new Color(0.22f, 0.13f, 0.07f);
            var lip = new Color(0.5f, 0.33f, 0.17f);

            UI.Shape(rt, (p, r) =>
                p.Ellipse(new Vector2(r.center.x, r.yMin + r.height * Rim), r.width * 0.45f, r.height * 0.15f, dirt), "Dirt");

            // Clip region: everything above the rim line.
            var clip = UI.Rect("Clip", rt);
            clip.anchorMin = new Vector2(0, Rim);
            clip.anchorMax = Vector2.one;
            clip.offsetMin = clip.offsetMax = Vector2.zero;
            UI.ClipChildren(clip);   // stencil mask, so holes in rotated zones still show their critter

            // The critter's rect equals the hole's rect (expressed in the clip's anchors), then slides vertically.
            critterRT = UI.Rect("Critter", clip);
            critterRT.anchorMin = new Vector2(0, -Rim / (1 - Rim));
            critterRT.anchorMax = new Vector2(1, 1);
            critterRT.offsetMin = critterRT.offsetMax = Vector2.zero;
            critter = critterRT.gameObject.AddComponent<ShapeGraphic>();
            critter.raycastTarget = false;
            critter.Paint = (p, r) => Icons.PaintCritter(p, r.center, r.height, Kind, Hit);

            UI.Shape(rt, (p, r) =>
            {
                var pts = Painter.EllipsePoints(new Vector2(r.center.x, r.yMin + r.height * Rim),
                    r.width * 0.45f, r.height * 0.15f, Mathf.PI, Mathf.PI * 2, 32);
                p.Polyline(pts, r.height * 0.07f, lip);
            }, "Lip");

            Place();
        }

        public void PopUp(Icons.Critter kind, int ticks)
        {
            Kind = kind;
            Up = true;
            Hit = false;
            Ttl = ticks;
            critterRT.localScale = Vector3.one;
            squashT = -1;
            critter.Redraw();
            Animate(1, 0.24f, true);
        }

        public void Duck()
        {
            Up = false;
            Animate(0, 0.18f, false);
        }

        public void Whack(int points)
        {
            Hit = true;
            Ttl = 3;   // show the dazed face briefly, then duck
            critter.Redraw();
            squashT = 0;
            StartCoroutine(FloatText(points > 0 ? $"+{points}" : points.ToString(), points > 0 ? Palette.Good : Palette.Bad));
        }

        void Animate(float target, float duration, bool overshoot)
        {
            from = rise; to = target; t = 0; dur = duration; back = overshoot;
        }

        void Update()
        {
            if (dur > 0)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float e = back ? EaseOutBack(k) : k * k;
                rise = Mathf.LerpUnclamped(from, to, e);
                if (k >= 1) dur = 0;
                Place();
            }
            if (squashT >= 0)
            {
                squashT += Time.deltaTime;
                float k = Mathf.Clamp01(squashT / 0.18f);
                critterRT.localScale = Vector3.LerpUnclamped(new Vector3(1.15f, 0.8f, 1), new Vector3(0.88f, 0.88f, 1), EaseOutBack(k));
                if (k >= 1) squashT = -1;
            }
        }

        void Place()
        {
            float s = rt.rect.height;
            critterRT.anchoredPosition = new Vector2(0, Mathf.LerpUnclamped(-0.7f, 0.04f, rise) * s);
        }

        void OnRectTransformDimensionsChange()
        {
            if (critterRT != null) Place();
        }

        static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1;
            return 1 + c3 * Mathf.Pow(x - 1, 3) + c1 * Mathf.Pow(x - 1, 2);
        }

        IEnumerator FloatText(string text, Color color)
        {
            float s = rt.rect.height;
            var label = UI.Text(rt, text, s * 0.3f, color, true, "Points").Outlined(0.25f);
            var lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0, 0.62f);
            lrt.anchorMax = new Vector2(1, 1);
            lrt.offsetMin = lrt.offsetMax = Vector2.zero;
            float t0 = 0;
            while (t0 < 0.6f)
            {
                t0 += Time.deltaTime;
                float pop = Mathf.Clamp01(t0 / 0.15f);
                lrt.localScale = Vector3.one * Mathf.LerpUnclamped(0.5f, 1f, EaseOutBack(pop));
                lrt.anchoredPosition = new Vector2(0, s * 0.2f * (t0 / 0.6f));
                label.alpha = t0 < 0.3f ? 1 : 1 - (t0 - 0.3f) / 0.3f;
                yield return null;
            }
            Destroy(label.gameObject);
        }
    }
}
