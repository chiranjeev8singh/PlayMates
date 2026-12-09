using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Wi-Fi play's view of everyone else: a row of small tone pills, one per seat (emblem + score),
    /// so a player who only sees their own board still knows the race. The leader's pill wears a
    /// crown, and this phone's own seat is drawn a little larger. Each pill grows a thin underline
    /// as its score closes on the target.
    /// </summary>
    public class ScoreStrip
    {
        /// <summary>The strip's height, for laying out around it.</summary>
        public const float Height = 64;

        public readonly RectTransform Root;
        readonly TextMeshProUGUI[] texts;
        readonly RectTransform[] crowns, pills, bots;
        readonly float[] progress;
        readonly ShapeGraphic[] bars;
        readonly int[] shownScores;
        int shownLeader = -2;

        ScoreStrip(RectTransform root, int players)
        {
            Root = root;
            texts = new TextMeshProUGUI[players];
            crowns = new RectTransform[players];
            pills = new RectTransform[players];
            bots = new RectTransform[players];
            progress = new float[players];
            bars = new ShapeGraphic[players];
            shownScores = new int[players];
            for (int i = 0; i < players; i++) shownScores[i] = int.MinValue;
        }

        /// <summary>A strip stretched along the bottom of <paramref name="parent"/>; the caller places it.</summary>
        public static ScoreStrip Create(RectTransform parent, int players, int mySeat)
        {
            var root = UI.Rect("ScoreStrip", parent);
            root.anchorMin = Vector2.zero;
            root.anchorMax = new Vector2(1, 0);
            root.pivot = new Vector2(0.5f, 0);
            root.sizeDelta = new Vector2(0, Height);
            var strip = new ScoreStrip(root, players);

            const float w = 118, h = 48, gap = 14, mine = 1.18f;
            float total = 0;
            for (int i = 0; i < players; i++) total += (i == mySeat ? w * mine : w) + (i > 0 ? gap : 0);
            float x = -total / 2;
            for (int i = 0; i < players; i++)
            {
                float k = i == mySeat ? mine : 1f;
                var rt = UI.Rect($"Seat{i}", root);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(w * k, h * k);
                rt.anchoredPosition = new Vector2(x + w * k / 2, 0);
                x += w * k + gap;
                strip.pills[i] = rt;

                UI.Chunky(rt, PlayerStyle.Tone(i, 0.12f), h * k / 2, 0, "Pill");
                int seat = i;
                var ink = Palette.Cream;
                var eRT = UI.Rect("Emblem", rt);
                eRT.anchorMin = eRT.anchorMax = new Vector2(0, 0.5f);
                eRT.pivot = new Vector2(0, 0.5f);
                eRT.sizeDelta = new Vector2(30 * k, 30 * k);
                eRT.anchoredPosition = new Vector2(12 * k, 0);
                UI.Shape(eRT, (p, r) => Icons.Emblem(p, r.center, r.width * 0.36f, seat, ink), "Icon");
                var t = UI.Text(rt, "0", 36 * k, ink, TextLook.Plain, "Score");
                t.rectTransform.offsetMin = new Vector2(34 * k, 0);
                strip.texts[i] = t;

                // A thin underline that fills towards the target.
                var bar = UI.Shape(rt, (p, r) =>
                {
                    float f = strip.progress[seat];
                    if (f <= 0.001f) return;
                    float bw = (r.width - 2 * r.height) * f;
                    p.RoundedRect(new Rect(r.x + r.height, r.y, Mathf.Max(r.height, bw), r.height), r.height / 2, Palette.A(Palette.Cream, 0.85f));
                }, "Bar");
                var brt = bar.rectTransform;
                brt.anchorMin = new Vector2(0, 0);
                brt.anchorMax = new Vector2(1, 0);
                brt.pivot = new Vector2(0.5f, 0);
                brt.sizeDelta = new Vector2(-h * k * 0.3f, 5 * k);
                brt.anchoredPosition = new Vector2(0, 4 * k);
                strip.bars[i] = bar;

                var crown = UI.Rect("Crown", rt);
                crown.anchorMin = crown.anchorMax = new Vector2(0.5f, 1f);
                crown.sizeDelta = new Vector2(38 * k, 28 * k);
                crown.anchoredPosition = new Vector2(0, 8 * k);
                UI.Shape(crown, (p, r) => Icons.Crown(p, new Vector2(r.center.x, r.yMin + 2), r.width * 0.9f, 0), "Icon");
                crown.localScale = Vector3.zero;
                strip.crowns[i] = crown;
            }
            return strip;
        }

        /// <summary>A small bot face on a seat's pill (top-right corner): its player left and a bot plays on.</summary>
        public void SetBot(int seat)
        {
            if (seat < 0 || seat >= pills.Length || bots[seat] != null) return;
            var pill = pills[seat];
            float k = pill.sizeDelta.y / 48f;
            var rt = UI.Rect("Bot", pill);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(34 * k, 34 * k);
            rt.anchoredPosition = new Vector2(-6 * k, -2 * k);
            var tone = PlayerStyle.Tone(seat, 0.12f);
            UI.Shape(rt, (p, r) => PaintBotFace(p, r, tone), "Face");
            bots[seat] = rt;
            Spring.Pop(rt, 6f);
        }

        /// <summary>A robot head in a dark disc: square face, two eyes, an antenna.</summary>
        static void PaintBotFace(Painter p, Rect r, Color eyes)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            p.Circle(c, s * 0.5f, Palette.Ink);
            var head = new Rect(c.x - s * 0.26f, c.y - s * 0.24f, s * 0.52f, s * 0.4f);
            p.Line(new Vector2(c.x, head.yMax), new Vector2(c.x, head.yMax + s * 0.1f), s * 0.05f, Palette.Cream);
            p.Circle(new Vector2(c.x, head.yMax + s * 0.12f), s * 0.05f, Palette.Cream);
            p.RoundedRect(head, s * 0.09f, Palette.Cream);
            p.Circle(new Vector2(c.x - s * 0.11f, head.center.y + s * 0.02f), s * 0.055f, eyes);
            p.Circle(new Vector2(c.x + s * 0.11f, head.center.y + s * 0.02f), s * 0.055f, eyes);
        }

        /// <summary>Shows each seat's score, crowns <paramref name="leader"/> (-1: nobody), and fills the
        /// underlines towards <paramref name="target"/> (0: no target, no underline).</summary>
        public void Set(int[] scores, int leader, int target)
        {
            if (scores == null) return;
            for (int i = 0; i < texts.Length && i < scores.Length; i++)
            {
                if (scores[i] == shownScores[i]) continue;
                bool popIt = shownScores[i] != int.MinValue;
                shownScores[i] = scores[i];
                texts[i].text = scores[i].ToString();
                progress[i] = target > 0 ? Mathf.Clamp01((float)scores[i] / target) : 0f;
                bars[i].Redraw();
                if (popIt) Spring.Pop(pills[i], 3f);
            }
            if (leader == shownLeader) return;
            shownLeader = leader;
            for (int i = 0; i < crowns.Length; i++)
            {
                bool on = i == leader;
                Spring.On(crowns[i]).SetRest(on ? Vector3.one : Vector3.zero);
                if (on) Spring.Pop(crowns[i], 6f);
                else crowns[i].localScale = Vector3.zero;
            }
        }
    }
}
