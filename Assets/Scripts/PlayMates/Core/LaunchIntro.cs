using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// The opening animation (about 2.5 s), played once when the app starts, over the home page:
    /// the big red button pops up, four players' fingers arrive one at a time (each tap sends a
    /// ripple in that player's colour), "HUDDLE UP" drops in, then the button grows to fill the
    /// screen and fades into home. Set <see cref="Preview"/> and <see cref="T"/> to scrub it.
    /// </summary>
    public class LaunchIntro : MonoBehaviour
    {
        public bool Preview;
        public float T;
        public const float Duration = 2.5f;

        ShapeGraphic art;
        TextMeshProUGUI title;
        RectTransform titleRT;
        int tapsPlayed;
        bool whooshed;

        static readonly Color InkTone = Palette.Hex(0x353E70);
        static readonly Color[] Skin = { Palette.Hex(0xF6D2B4), Palette.Hex(0xC98C5E), Palette.Hex(0x8E5B3D), Palette.Hex(0xE8B48C) };
        static readonly Vector2[] Dirs = { new Vector2(-1, 1).normalized, new Vector2(1, 1).normalized, new Vector2(-1, -1).normalized, new Vector2(1, -1).normalized };

        static float TapAt(int k) => 0.3f + k * 0.27f;   // when finger k arrives

        public static LaunchIntro Create(bool preview = false)
        {
            var go = new GameObject("LaunchIntro", typeof(RectTransform));
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 900;
            go.AddComponent<GraphicRaycaster>();   // swallow taps until home is showing
            var intro = go.AddComponent<LaunchIntro>();
            intro.Preview = preview;
            intro.Build((RectTransform)go.transform);
            return intro;
        }

        void Build(RectTransform root)
        {
            art = UI.Shape(root, Paint, "Art");
            art.rectTransform.Stretch();
            art.raycastTarget = true;
            title = UI.Text(root, "HUDDLE <color=#FFC93C>UP</color>", 100, Palette.Cream, TextLook.Outline, "Title");
            title.richText = true;
            titleRT = title.rectTransform;
            titleRT.anchorMin = new Vector2(0.08f, 0.5f);
            titleRT.anchorMax = new Vector2(0.92f, 0.5f);
            titleRT.sizeDelta = new Vector2(titleRT.sizeDelta.x, 200);
            title.enableAutoSizing = true;
            title.fontSizeMin = 20; title.fontSizeMax = 400;
            Apply();
        }

        void Update()
        {
            if (!Preview)
            {
                // Cap the step: the first frames after launch can take long, and would skip the show.
                T += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
                while (tapsPlayed < 4 && T >= TapAt(tapsPlayed) + 0.22f)
                {
                    Sfx.Play(Sfx.Id.Tap, 0.7f, 0.9f + tapsPlayed * 0.12f, 0);
                    Haptics.Play(tapsPlayed == 3 ? Haptics.Kind.Medium : Haptics.Kind.Light);
                    tapsPlayed++;
                }
                if (!whooshed && T >= 2.0f) { whooshed = true; Sfx.Play(Sfx.Id.Whoosh, 0.6f); }
                if (T >= Duration) { Destroy(gameObject); return; }
                if (T >= 2.2f) art.raycastTarget = false;   // let early taps through as it fades
            }
            Apply();
        }

        public void Apply()
        {
            // Fade out at the end. Set here, never inside Paint: changing a graphic's colour while
            // its mesh is being rebuilt is refused by Unity.
            float fade = 1 - Ph(Ph(T, 2.0f, 2.5f), 0.55f, 1f);
            if (!Mathf.Approximately(art.color.a, fade)) art.color = new Color(1, 1, 1, fade);
            art.Redraw();
            float u = ((RectTransform)transform).rect.width;
            float k = Ph(T, 1.45f, 1.85f);
            float exit = Ph(T, 2.0f, 2.5f);
            titleRT.anchoredPosition = new Vector2(0, -u * 0.62f + (1 - Ease.OutElastic(k)) * u * 1.1f - exit * u * 0.2f);
            title.alpha = (k > 0 ? 1 : 0) * (1 - Ph(exit, 0f, 0.5f));
        }

        static float Ph(float t, float a, float b) => Mathf.Clamp01((t - a) / (b - a));

        void Paint(Painter p, Rect r)
        {
            float u = r.width;
            var c = r.center + new Vector2(0, u * 0.12f);
            float exit = Ph(T, 2.0f, 2.5f);

            float btn = Ease.OutBack(Ph(T, 0f, 0.35f)), press = 0, ringK = -1;
            Color ringCol = Palette.Cream;
            var fin = new float[4];
            for (int k = 0; k < 4; k++)
            {
                float a = TapAt(k);
                fin[k] = Ease.OutCubic(Ph(T, a, a + 0.22f));
                float tap = Ph(T, a + 0.2f, a + 0.38f);
                if (tap > 0 && tap < 1) press = Mathf.Max(press, Mathf.Sin(Mathf.PI * tap) * 0.7f);
            }
            for (int k = 3; k >= 0; k--)
            {
                float rk = Ph(T, TapAt(k) + 0.2f, TapAt(k) + 0.7f);
                if (rk > 0 && rk < 1) { ringK = rk; ringCol = PlayerStyle.Color(k); break; }
            }

            // Exit: the fingers pull away and the button swells over the screen, then it all fades.
            float out_ = Ease.InCubic(Ph(exit, 0f, 0.6f));
            for (int i = 0; i < 4; i++) fin[i] *= 1 - out_;
            btn *= 1 + out_ * 6f;

            float s = u * 0.85f;
            p.Rect(r, Palette.Ink);
            p.Circle(c, s * 0.36f * Mathf.Min(btn, 1.2f), InkTone);
            if (ringK > 0 && ringK < 1)
                p.Annulus(c, s * (0.22f + ringK * 0.5f), s * 0.05f * (1 - ringK), Palette.A(ringCol, 1 - ringK), 64);

            float br = s * 0.25f * btn;
            if (br > 0.5f)
            {
                p.Circle(c, br, Palette.Darken(Palette.Bad, 0.3f));
                var top = c + new Vector2(0, s * 0.012f * Mathf.Min(btn, 1f) * (1 - press * 1.6f));
                p.Circle(top, br * 0.86f, Palette.Bad);
                p.Ellipse(top + new Vector2(-br * 0.28f, br * 0.32f), br * 0.28f, br * 0.14f, new Color(1, 1, 1, 0.45f));
            }

            for (int k = 0; k < 4; k++)
            {
                if (fin[k] <= 0.001f) continue;
                var d = Dirs[k];
                float off = (1 - fin[k]) * s * 0.9f - press * s * 0.035f;
                var tip = c + d * (s * 0.19f + off);
                var knuckle = c + d * (s * 0.42f + off);
                var cuff = c + d * (s * 0.48f + off);
                Capsule(p, knuckle, tip, s * 0.11f, Skin[k]);
                p.Circle(tip + d * s * 0.012f, s * 0.03f, Palette.Lighten(Skin[k], 0.45f));
                Capsule(p, cuff, c + d * (s * 1.3f + off), s * 0.19f, PlayerStyle.Color(k));
            }
        }

        static void Capsule(Painter p, Vector2 a, Vector2 b, float w, Color c)
        {
            p.Line(a, b, w, c);
            p.Circle(a, w / 2, c);
            p.Circle(b, w / 2, c);
        }
    }
}
