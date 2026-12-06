using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Wait for green, then tap. First tap wins the round (+1); tapping early is a
    /// false start (−1). Three rounds.</summary>
    public class ReactionGame : MiniGame
    {
        const int Rounds = 3;
        public enum Phase { Waiting, Go, RoundOver }

        public Phase State { get; private set; }
        public int Round { get; private set; } = 1;
        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        int winner = -1;
        float timer;       // counts down to Go (Waiting) or to the next round (RoundOver)
        float goTime;      // Time.time when the light turned green
        float winTime;

        ZoneHeader[] headers;
        ShapeGraphic[] lights;
        TextMeshProUGUI[] mainLabels;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                Scores = new int[PlayerCount];
                Huds = headers = new ZoneHeader[PlayerCount];
                HudPips = true;
                lights = new ShapeGraphic[PlayerCount];
                mainLabels = new TextMeshProUGUI[PlayerCount];
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0);
            float headerH = ZoneHeader.Height(Compact);

            var body = UI.Rect("Body", zone).Stretch(16, headerH + 6, 16, PlayerCount == 1 ? 100 : 44);
            var lightRT = UI.Rect("Light", body);
            lightRT.anchorMin = new Vector2(0.5f, 0.42f);
            lightRT.anchorMax = new Vector2(0.5f, 1f);
            float w = Compact ? 120 : 170;
            lightRT.sizeDelta = new Vector2(w, 0);
            lights[i] = UI.Shape(lightRT, (p, r) => PaintLight(p, r, State), "TrafficLight");

            mainLabels[i] = UI.Text(body, "", Compact ? 48 : 70, Palette.Cream, TextLook.Outline, "Main");
            mainLabels[i].rectTransform.anchorMin = new Vector2(0, 0.05f);
            mainLabels[i].rectTransform.anchorMax = new Vector2(1, 0.4f);
            mainLabels[i].textWrappingMode = TextWrappingModes.Normal;
        }

        static void PaintLight(Painter p, Rect r, Phase state)
        {
            float o = 4f;
            float cw = Mathf.Min(r.width, r.height / 2.6f);
            var box = new Rect(r.center.x - cw / 2, r.center.y - cw * 1.25f, cw, cw * 2.5f);
            p.RoundedRect(box, cw * 0.3f, Palette.Ink);
            float lr = cw * 0.3f;
            var cols = new[] { Palette.Bad, Palette.Gold, Palette.Good };
            for (int k = 0; k < 3; k++)
            {
                var c = new Vector2(box.center.x, box.yMax - cw * 0.42f - k * cw * 0.83f);
                bool on = (k == 0 && state == Phase.Waiting) || (k == 2 && state == Phase.Go) || (k == 1 && state == Phase.RoundOver);
                if (on) p.Circle(c, lr * 1.7f, Palette.A(cols[k], 0.35f));
                p.OutlinedCircle(c, lr, on ? cols[k] : Palette.Darken(cols[k], 0.65f), o * 0.8f);
                if (on) p.Ellipse(c + new Vector2(-lr * 0.3f, lr * 0.35f), lr * 0.35f, lr * 0.22f, new Color(1, 1, 1, 0.5f));
            }
        }

        protected override void OnStart()
        {
            State = Phase.Waiting;
            Refresh();
        }

        protected override void OnBegin() => StartRound();

        void StartRound()
        {
            State = Phase.Waiting;
            winner = -1;
            timer = Random.Range(1.5f, 4f);
            SetBackdrops(false);
            Refresh();
        }

        protected override void Update()
        {
            base.Update();
            // "Wait..." breathes so the screen never looks frozen.
            if (State == Phase.Waiting && mainLabels != null)
                foreach (var l in mainLabels) l.alpha = 0.6f + 0.4f * Mathf.Sin(Time.time * 6f);
        }

        protected override void Tick(float dt)
        {
            if (State == Phase.Go) return;
            timer -= dt;
            if (timer > 0) return;
            if (State == Phase.Waiting)
            {
                State = Phase.Go;
                goTime = Time.time;
                SetBackdrops(true);
                Sfx.Play(Sfx.Id.Go, 1f, 1f, 0);
                Haptics.Play(Haptics.Kind.Medium);
                for (int i = 0; i < PlayerCount; i++)
                {
                    Fx.Flash(this, ZoneEdgeOf(i), Palette.A(Palette.Cream, 0.6f), 0.18f);
                    Spring.Pop(mainLabels[i].transform, 9f);
                }
                Refresh();
            }
            else if (Round >= Rounds)
            {
                Finish(Scores);
            }
            else
            {
                Round++;
                StartRound();
            }
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            switch (State)
            {
                case Phase.Waiting:
                    Scores[player]--;   // false start
                    Sfx.Play(Sfx.Id.Wrong);
                    Haptics.Play(Haptics.Kind.Error);
                    Shake(player, 18f);
                    Fx.FloatText(this, Zones[player], new Vector2(0, -40), "Too soon! -1", Palette.Bad, Compact ? 40 : 56);
                    break;
                case Phase.Go:
                    Scores[player]++;
                    winner = player;
                    winTime = Time.time - goTime;
                    State = Phase.RoundOver;
                    timer = 1.4f;
                    Sfx.Play(Sfx.Id.Correct);
                    Haptics.Play(Haptics.Kind.Heavy);
                    Burst(player, mainLabels[player].rectTransform, 22, Palette.Confetti, UIParticles.Kind.Star, 800, 24, 0.8f);
                    Spring.Pop(mainLabels[player].transform, 8f);
                    for (int i = 0; i < PlayerCount; i++) headers[i].SetMood(i == player ? Icons.Mood.Cool : Icons.Mood.Sad, 1.3f);
                    break;
                default:
                    return;
            }
            Refresh();
        }

        void SetBackdrops(bool go)
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                var bd = Backdrops[i];
                bd.Top = bd.Bottom = go ? Palette.Hex(0x3DBE7A) : PlayerStyle.Tone(i, 0.35f);
                bd.Redraw();
            }
        }

        void Refresh()
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                lights[i].Redraw();
                headers[i].SetTimer($"{Round}/{Rounds}", false);
                headers[i].SetPips(State == Phase.RoundOver || Done ? Round : Round - 1, Rounds);   // rounds finished
                headers[i].SetScore(Scores[i]);
                var l = mainLabels[i];
                l.alpha = 1;
                switch (State)
                {
                    case Phase.Waiting:
                        l.text = Begun ? "Wait for green..." : "Get ready!";
                        l.color = Palette.Cream;
                        break;
                    case Phase.Go:
                        l.text = "TAP!";
                        l.color = Palette.Gold;
                        break;
                    default:
                        l.text = winner == i ? $"FASTEST!\n<size=70%>{winTime:0.000}s</size>" : "Too slow!";
                        l.color = winner == i ? Palette.Gold : Palette.Cream;
                        break;
                }
            }
        }
    }
}
