using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>Tap as fast as you can for 10 seconds after GO. Each player smashes a giant arcade button.</summary>
    public class TapRaceGame : MiniGame
    {
        public int[] Taps { get; private set; }
        protected override int[] HudScores => Taps;
        public int TimeLeft = 10;
        public bool Started => Begun;

        ZoneHeader[] headers;
        ArcadeButton[] buttons;
        TextMeshProUGUI[] counts;
        RectTransform[] crowns;
        float acc;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Taps == null)
            {
                Taps = new int[PlayerCount];
                Huds = headers = new ZoneHeader[PlayerCount];
                HudCrown = false;   // Tap Race shows its own crown over the big count
                buttons = new ArcadeButton[PlayerCount];
                counts = new TextMeshProUGUI[PlayerCount];
                crowns = new RectTransform[PlayerCount];
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0);
            float headerH = ZoneHeader.Height(Compact);

            var area = UI.Rect("ButtonArea", zone).Stretch(20, headerH + 10, 20, PlayerCount == 1 ? 100 : 44);
            var btnRT = UI.Rect("Arcade", area);
            var fit = btnRT.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1.1f;
            btnRT.localScale = Vector3.one * 0.86f;
            buttons[i] = btnRT.gameObject.AddComponent<ArcadeButton>();
            buttons[i].Fill = PlayerStyle.Color(i);
            buttons[i].raycastTarget = false;

            counts[i] = UI.Text(btnRT, "TAP!", Compact ? 72 : 110, Palette.Cream, TextLook.Outline, "Count");
            counts[i].rectTransform.Stretch(0, 0, 0, 0);
            counts[i].rectTransform.anchorMin = new Vector2(0, 0.28f);

            var crown = UI.Rect("Crown", btnRT);
            crown.anchorMin = crown.anchorMax = new Vector2(0.5f, 1f);
            crown.sizeDelta = new Vector2(Compact ? 70 : 100, Compact ? 70 : 100);
            crown.anchoredPosition = new Vector2(0, 10);
            UI.Shape(crown, (p, r) => Icons.Crown(p, new Vector2(r.center.x, r.yMin + r.height * 0.2f), r.width * 0.9f, 3.5f), "Icon");
            Bob.On(crown, 6f, 1.1f, i * 0.3f, 6f);
            crown.gameObject.SetActive(false);
            crowns[i] = crown;
        }

        protected override void OnStart() => Refresh();

        protected override void Tick(float dt)
        {
            if (TimeLeft <= 0) return;
            acc += dt;
            if (acc < 1f) return;
            acc -= 1f;
            TimeLeft--;
            if (TimeLeft <= 3 && TimeLeft > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0);
            Refresh();
            if (TimeLeft == 0) Finish(Taps);
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (TimeLeft <= 0) return;
            Taps[player]++;
            var b = buttons[player];
            b.Hit();
            Spring.Kick(counts[player].transform, new Vector2(3.5f, 3.5f));
            Sfx.Play(Sfx.Id.Tap, 0.8f, 1f + Mathf.Min(Taps[player], 60) * 0.008f, 0.03f);
            Haptics.Play(Haptics.Kind.Light);
            var rt = (RectTransform)b.transform;
            Fx.Layer?.Ring(rt.position, Palette.A(PlayerStyle.Color(player), 0.9f), rt.rect.width * 0.42f, 0.32f);
            if (Taps[player] % 5 == 0)
                Burst(player, rt, 6, Fx.HitStars, UIParticles.Kind.Star, 650, 20, 0.5f, 1400, 140);
            Refresh();
        }

        void Refresh()
        {
            int best = 0;
            foreach (var t in Taps) best = Mathf.Max(best, t);
            for (int i = 0; i < PlayerCount; i++)
            {
                counts[i].text = Begun ? Taps[i].ToString() : "TAP!";
                headers[i].SetTimer(TimeLeft.ToString(), Begun && TimeLeft <= 3);
                headers[i].SetScore(Taps[i]);
                bool lead = PlayerCount > 1 && Taps[i] > 0 && Taps[i] == best;
                if (crowns[i].gameObject.activeSelf != lead)
                {
                    crowns[i].gameObject.SetActive(lead);
                    if (lead) Spring.Pop(crowns[i], 6f);
                }
            }
        }
    }

    /// <summary>A giant round arcade button: ink outline, dark base, glossy top that sinks on each hit.</summary>
    public class ArcadeButton : ShapeGraphic
    {
        public Color Fill = Color.red;
        float press;

        public void Hit() { press = 1f; Redraw(); }

        void Update()
        {
            if (press <= 0) return;
            press = Mathf.MoveTowards(press, 0, Time.deltaTime * 9f);
            Redraw();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var p = new Painter(vh, color);
            var r = rectTransform.rect;
            float rx = r.width * 0.46f, ry = r.height * 0.36f;
            float depth = r.height * 0.12f;
            var baseC = new Vector2(r.center.x, r.center.y - depth * 0.5f);
            // Flat, tone-on-tone: a dark socket ring, the cap's side, then its lighter top face.
            p.Ellipse(baseC - new Vector2(0, depth * 0.35f), rx * 1.12f, ry * 1.16f, Palette.Darken(Fill, 0.3f));
            float sink = depth * 0.75f * press;
            var topC = new Vector2(r.center.x, r.center.y + depth * 0.5f - sink);
            var side = Palette.Darken(Fill, 0.5f);
            p.Ellipse(baseC, rx, ry, side);
            p.Rect(new Rect(baseC.x - rx, baseC.y, rx * 2, topC.y - baseC.y), side);
            p.Ellipse(topC, rx, ry, Palette.Lighten(Fill, 0.18f));
            p.Ellipse(topC + new Vector2(-rx * 0.3f, ry * 0.35f), rx * 0.42f, ry * 0.26f, new Color(1, 1, 1, 0.3f));
        }
    }
}
