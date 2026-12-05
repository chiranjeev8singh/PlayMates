using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>Vertical gradient with slowly spinning sunburst rays and an optional polka-dot sheen.</summary>
    public class Backdrop : ShapeGraphic
    {
        public Color Top = Palette.SkyTop, Bottom = Palette.SkyBottom;
        public Color RayColor = new Color(1, 1, 1, 0.08f);
        public int Rays = 0;
        public float SpinDegPerSec = 0f;
        public Vector2 Pivot = new Vector2(0.5f, 0.66f);   // ray centre, fraction of the rect
        public bool Dots = false;
        float angle;

        public static Backdrop Create(Transform parent, Color top, Color bottom, string name = "Backdrop")
        {
            var rt = UI.Rect(name, parent).Stretch();
            var b = rt.gameObject.AddComponent<Backdrop>();
            b.Top = top;
            b.Bottom = bottom;
            b.raycastTarget = false;
            return b;
        }

        void Update()
        {
            if (SpinDegPerSec == 0 && !Dots) return;
            angle += SpinDegPerSec * Mathf.Deg2Rad * Time.unscaledDeltaTime;
            Redraw();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var p = new Painter(vh, color);
            var r = rectTransform.rect;
            p.GradientRect(r, Bottom, Top);
            var c = new Vector2(r.xMin + r.width * Pivot.x, r.yMin + r.height * Pivot.y);
            float reach = Mathf.Sqrt(r.width * r.width + r.height * r.height);
            float step = Mathf.PI * 2 / Rays;
            for (int k = 0; k < Rays && Rays > 1; k += 1)
                if (k % 2 == 0) p.Wedge(c, reach, angle + k * step, angle + (k + 1) * step, RayColor);
            if (Dots)
            {
                float gap = 64f, dr = 7f;
                var dot = new Color(1, 1, 1, 0.07f);
                float drift = (Time.unscaledTime * 10f) % gap;
                for (float y = r.yMin - gap; y < r.yMax + gap; y += gap)
                {
                    int row = Mathf.RoundToInt((y - r.yMin) / gap);
                    for (float x = r.xMin + (row % 2 == 0 ? 0 : gap / 2); x < r.xMax + gap; x += gap)
                        p.Ellipse(new Vector2(x, y + drift), dr, dr, dot);
                }
            }
        }
    }

    /// <summary>
    /// A UI particle system drawn in one mesh (Unity's ParticleSystem doesn't render inside a
    /// Screen Space - Overlay canvas). Particles live in a fixed pool; nothing is instantiated per effect.
    /// </summary>
    public class UIParticles : ShapeGraphic
    {
        public enum Kind { Circle, Star, Confetti, Ring, Smoke }

        struct P
        {
            public Vector2 pos, vel, grav;
            public float life, max, size, rot, spin, drag, flutter;
            public Color col;
            public Kind kind;
        }

        const int Capacity = 600;
        readonly P[] ps = new P[Capacity];
        int count;

        // Ambient drifting "floaties" (home screen).
        public float AmbientPerSecond;
        float ambientAcc;

        public int Alive => count;

        public static UIParticles Create(Transform parent, string name = "Fx")
        {
            var rt = UI.Rect(name, parent).Stretch();
            var fx = rt.gameObject.AddComponent<UIParticles>();
            fx.raycastTarget = false;
            return fx;
        }

        /// <summary>Burst at a world position (any RectTransform's position works).</summary>
        /// <param name="up">The direction that is "up" for the player who caused it (zones can be rotated).</param>
        public void Burst(Vector3 world, int n, Color[] colors, Kind kind, float speed = 600f, float size = 16f,
            float life = 0.6f, float gravity = 1400f, Vector2? up = null, float spreadDeg = 360f, float drag = 2f)
        {
            Vector2 local = rectTransform.InverseTransformPoint(world);
            var u = (up ?? Vector2.up).normalized;
            float baseAng = Mathf.Atan2(u.y, u.x);
            for (int i = 0; i < n && count < Capacity; i++)
            {
                float a = baseAng + Mathf.Deg2Rad * UnityEngine.Random.Range(-spreadDeg / 2, spreadDeg / 2);
                float sp = speed * UnityEngine.Random.Range(0.45f, 1f);
                ps[count++] = new P
                {
                    pos = local,
                    vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp,
                    grav = -u * gravity,
                    life = 0,
                    max = life * UnityEngine.Random.Range(0.75f, 1.2f),
                    size = size * UnityEngine.Random.Range(0.7f, 1.25f),
                    rot = UnityEngine.Random.Range(0, Mathf.PI * 2),
                    spin = UnityEngine.Random.Range(-8f, 8f),
                    drag = drag,
                    flutter = UnityEngine.Random.Range(5f, 11f),
                    col = colors[UnityEngine.Random.Range(0, colors.Length)],
                    kind = kind,
                };
            }
        }

        /// <summary>One expanding ring (impact shockwave).</summary>
        public void Ring(Vector3 world, Color col, float radius = 80f, float life = 0.35f)
        {
            if (count >= Capacity) return;
            ps[count++] = new P
            {
                pos = rectTransform.InverseTransformPoint(world), max = life, size = radius, col = col, kind = Kind.Ring,
            };
        }

        /// <summary>Full-screen confetti shower from the top edge.</summary>
        public void Confetti(int n = 90)
        {
            var r = rectTransform.rect;
            for (int i = 0; i < n && count < Capacity; i++)
            {
                ps[count++] = new P
                {
                    pos = new Vector2(UnityEngine.Random.Range(r.xMin, r.xMax), r.yMax + UnityEngine.Random.Range(0, 200)),
                    vel = new Vector2(UnityEngine.Random.Range(-120, 120), UnityEngine.Random.Range(-500, -150)),
                    grav = new Vector2(0, -500),
                    max = UnityEngine.Random.Range(2.2f, 3.4f),
                    size = UnityEngine.Random.Range(14f, 24f),
                    rot = UnityEngine.Random.Range(0, Mathf.PI * 2),
                    spin = UnityEngine.Random.Range(-6f, 6f),
                    drag = 0.6f,
                    flutter = UnityEngine.Random.Range(5f, 11f),
                    col = Palette.Confetti[UnityEngine.Random.Range(0, Palette.Confetti.Length)],
                    kind = Kind.Confetti,
                };
            }
        }

        public void Clear() => count = 0;

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            if (AmbientPerSecond > 0)
            {
                ambientAcc += AmbientPerSecond * dt;
                var r = rectTransform.rect;
                while (ambientAcc >= 1 && count < Capacity)
                {
                    ambientAcc -= 1;
                    var kind = UnityEngine.Random.value < 0.5f ? Kind.Confetti : (UnityEngine.Random.value < 0.5f ? Kind.Star : Kind.Circle);
                    ps[count++] = new P
                    {
                        pos = new Vector2(UnityEngine.Random.Range(r.xMin, r.xMax), r.yMin - 30),
                        vel = new Vector2(UnityEngine.Random.Range(-25, 25), UnityEngine.Random.Range(60, 130)),
                        max = UnityEngine.Random.Range(7f, 12f),
                        size = UnityEngine.Random.Range(10f, 20f),
                        rot = UnityEngine.Random.Range(0, Mathf.PI * 2),
                        spin = UnityEngine.Random.Range(-1.5f, 1.5f),
                        flutter = UnityEngine.Random.Range(1.5f, 3f),
                        col = Palette.A(Palette.Confetti[UnityEngine.Random.Range(0, Palette.Confetti.Length)], 0.45f),
                        kind = kind,
                    };
                }
            }
            if (count == 0) return;
            for (int i = count - 1; i >= 0; i--)
            {
                ref var q = ref ps[i];
                q.life += dt;
                if (q.life >= q.max) { ps[i] = ps[--count]; continue; }
                q.vel += q.grav * dt;
                q.vel *= 1f / (1f + q.drag * dt);
                q.pos += q.vel * dt;
                q.rot += q.spin * dt;
            }
            Redraw();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var p = new Painter(vh, color);
            for (int i = 0; i < count; i++)
            {
                var q = ps[i];
                float t = q.life / q.max;
                var col = q.col;
                switch (q.kind)
                {
                    case Kind.Ring:
                    {
                        float e = Ease.OutCubic(t);
                        col.a *= 1 - t;
                        p.Annulus(q.pos, q.size * (0.3f + 0.9f * e), q.size * 0.22f * (1 - t) + 2, col);
                        break;
                    }
                    case Kind.Smoke:
                    {
                        col.a *= (1 - t) * 0.8f;
                        p.Circle(q.pos, q.size * (0.6f + t), col);
                        break;
                    }
                    default:
                    {
                        // Shrink to nothing over the last 40% so nothing pops out of existence.
                        float s = q.size * Mathf.Clamp01((1 - t) / 0.4f);
                        if (s < 0.5f) break;
                        if (q.kind == Kind.Circle) p.Circle(q.pos, s * 0.5f, col);
                        else if (q.kind == Kind.Star) p.Star(q.pos, s * 0.62f, s * 0.27f, col, 5, q.rot);
                        else p.RotRect(q.pos, new Vector2(s, s * 0.55f), q.rot, col, Mathf.Cos(q.life * q.flutter));
                        break;
                    }
                }
            }
        }
    }

    /// <summary>Shared effects for whichever screen is showing.</summary>
    public static class Fx
    {
        /// <summary>The current screen's top particle layer (set by the screen that owns it).</summary>
        public static UIParticles Layer;

        public static readonly Color[] HitStars = { Palette.Gold, Palette.Cream, Palette.Orange };
        public static readonly Color[] GoldSparks = { Palette.Gold, Palette.Cream, Palette.Hex(0xFFE58A) };
        public static readonly Color[] Fire = { Palette.Orange, Palette.Bad, Palette.Gold };
        public static readonly Color[] SmokeCols = { new Color(0.35f, 0.3f, 0.45f, 0.8f), new Color(0.5f, 0.45f, 0.6f, 0.7f) };

        // Pools for the per-hit effects. A pooled object stays (inactive) under the zone it last
        // played in; when a round ends the zones are destroyed with it, so dead entries are just
        // skipped. Nothing here outlives its screen, and no GameObject is made or destroyed per hit
        // once the pool has warmed up.
        static readonly Stack<TextMeshProUGUI> freeTexts = new Stack<TextMeshProUGUI>();
        static readonly Stack<RoundedBox> freeFlashes = new Stack<RoundedBox>();

        /// <summary>Pooled objects ready for reuse (tests).</summary>
        public static int PooledTexts => freeTexts.Count;
        public static int PooledFlashes => freeFlashes.Count;

        static T Take<T>(Stack<T> pool, Transform parent) where T : Component
        {
            while (pool.Count > 0)
            {
                var item = pool.Pop();
                if (item == null) continue;   // its old zone was destroyed
                var rt = (RectTransform)item.transform;
                if (rt.parent != parent) rt.SetParent(parent, false);
                rt.SetAsLastSibling();
                item.gameObject.SetActive(true);
                return item;
            }
            return null;
        }

        /// <summary>Text that pops in, rises (toward the reader's "up") and fades. Parent it inside the
        /// player's zone so it is the right way up for them.</summary>
        public static void FloatText(MonoBehaviour host, RectTransform parent, Vector2 anchoredPos, string text, Color col,
            float size = 54f, float rise = 90f, float duration = 0.75f)
        {
            var label = Take(freeTexts, parent);
            if (label == null) label = UI.Text(parent, text, size, col, TextLook.Outline, "FloatText");
            else
            {
                label.text = text;
                label.fontSize = size;
                label.color = col;
            }
            var rt = label.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(300, size * 1.4f);
            rt.anchoredPosition = anchoredPos;
            rt.localScale = Vector3.one * 0.3f;
            label.alpha = 1f;
            host.StartCoroutine(FloatRoutine(label, anchoredPos, rise, duration));
        }

        static IEnumerator FloatRoutine(TextMeshProUGUI label, Vector2 start, float rise, float duration)
        {
            var rt = label.rectTransform;
            for (float t = 0; t < duration && label != null; t += Time.deltaTime)
            {
                float k = t / duration;
                rt.localScale = Vector3.one * Mathf.LerpUnclamped(0.3f, 1f, Ease.OutBack(Mathf.Clamp01(t / 0.18f)));
                rt.anchoredPosition = start + new Vector2(0, rise * Ease.OutCubic(k));
                label.alpha = k < 0.55f ? 1f : 1f - (k - 0.55f) / 0.45f;
                yield return null;
            }
            if (label == null) yield break;
            label.gameObject.SetActive(false);
            freeTexts.Push(label);
        }

        /// <summary>A full-rect colour flash that fades out (bomb, go, win).</summary>
        public static void Flash(MonoBehaviour host, Transform parent, Color col, float duration = 0.25f)
        {
            var box = Take(freeFlashes, parent);
            if (box == null) box = UI.Box(parent, col, 0, "Flash");
            else
            {
                box.rectTransform.Stretch();
                box.SetFill(col);
            }
            box.color = Color.white;
            host.StartCoroutine(FlashRoutine(box, col, duration));
        }

        static IEnumerator FlashRoutine(RoundedBox box, Color col, float duration)
        {
            yield return Ease.Tween(duration, k => { if (box != null) box.color = new Color(1, 1, 1, 1 - k); }, Ease.OutCubic);
            if (box == null) yield break;
            box.gameObject.SetActive(false);
            freeFlashes.Push(box);
        }
    }

    /// <summary>
    /// Circle-wipe transition between screens: the ink closes in on the centre, the screen
    /// swaps underneath, and the circle opens again. Blocks taps while running.
    /// </summary>
    public class Transition : ShapeGraphic
    {
        float open = 1f;   // 0 = fully covered, 1 = fully open
        public bool Busy { get; private set; }

        public static Transition Create(Transform parent)
        {
            var rt = UI.Rect("Transition", parent).Stretch();
            var t = rt.gameObject.AddComponent<Transition>();
            t.raycastTarget = false;
            return t;
        }

        public void Run(MonoBehaviour host, Action swap)
        {
            if (Busy) return;
            host.StartCoroutine(RunRoutine(swap));
        }

        IEnumerator RunRoutine(Action swap)
        {
            Busy = true;
            raycastTarget = true;
            transform.SetAsLastSibling();
            Sfx.Play(Sfx.Id.Whoosh);
            yield return Ease.Tween(0.28f, k => { open = 1 - k; Redraw(); }, Ease.InCubic);
            swap();
            transform.SetAsLastSibling();
            yield return null;
            yield return Ease.Tween(0.34f, k => { open = k; Redraw(); }, Ease.OutCubic);
            raycastTarget = false;
            Busy = false;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (open >= 0.999f) return;
            var p = new Painter(vh, color);
            var r = rectTransform.rect;
            float reach = Mathf.Sqrt(r.width * r.width + r.height * r.height) * 0.5f + 4;
            float hole = reach * open;
            float w = reach - hole + 8;
            p.Annulus(r.center, hole + w / 2, w, Palette.Ink, 72);
            if (open > 0.02f) p.Annulus(r.center, hole + 6, 12, Palette.Gold, 72);   // gold rim on the iris
        }
    }
}
