using System.Collections.Generic;
using PlayMates.Logic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Tug of War for 1–4 players: a rope runs top to bottom down the middle of the screen with a big knot
    /// on it. Mash your pad to pull; drag the knot over your line (dashed, a seventh of the way in from
    /// your end) to win. Bottom against top: 2 players one each, 4 players 2 v 2 (teammates' taps add up),
    /// 3 players P1 + P2 against P3, whose taps count 1.5×. Solo: you against a bot at the top. A steady
    /// rhythm beats wild mashing: taps faster than ~9 a second add nothing. After 30 s the knot's side wins.
    /// The rope itself is <see cref="RopeSim"/> (plain C#), so a Wi-Fi host could run it later.
    /// </summary>
    public class TugOfWarGame : MiniGame
    {
        public const float RoundLength = 30f;
        const float SoloPull = 1.5f;   // 3 players: the one on their own pulls this hard
        const float KidPull = 1.25f;   // a KID seat's taps count a little extra

        public RopeSim Rope { get; private set; }
        public float TimeLeft { get; private set; } = RoundLength;
        public override int ScoreTarget => 100;                 // % of the way to your line: 100 is a win
        public override int TeamOf(int seat) => PlayerCount >= 3 ? (seat < 2 ? 0 : 1) : -1;   // bottom pair vs top
        public override bool BestIsTime => PlayerCount == 1;    // solo: how fast you beat the bot
        public override float RoundSeconds => finishSeconds;
        public override string BestKeySuffix => PlayerCount == 1 ? (Difficulty == 0 ? ".easy" : Difficulty == 2 ? ".hard" : "") : "";
        protected override int[] HudScores => shown;

        int[] levels, shown, pulls, wasted;
        float[] weights;
        float finishSeconds = -1;
        int shownSecs = -1;
        // Bots (BOT seats, or the solo opponent as tapper PlayerCount): next tap, and burst timing.
        readonly List<int> bots = new List<int>(4);
        float[] botWait, botBurst, botBurstIn;
        int botSide = -1;   // solo: the bot's side (top)

        // View
        ZoneHeader[] headers;
        ArcadeButton[] pads;
        ArcadeButton botPad;
        RectTransform board, knotAt;
        CanvasGroup boardFade;
        ShapeGraphic rope;
        float lastKnot;

        /// <summary>Which end a seat pulls for: 0 the bottom, 1 the top.</summary>
        public int SideOf(int seat) => PlayerCount == 2 ? seat : PlayerCount == 1 ? 0 : seat < 2 ? 0 : 1;
        /// <summary>The seat whose score carries a side's result (one per side, so team totals aren't doubled).</summary>
        int Captain(int side) => PlayerCount >= 3 ? (side == 0 ? 0 : 2) : side;

        float BotRate => Difficulty == 0 ? 4.5f : Difficulty == 2 ? 7.2f : 6f;
        float BotBurstLength => Difficulty == 0 ? 0.5f : Difficulty == 2 ? 1.1f : 0.8f;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Rope == null)
            {
                int n = PlayerCount;
                Rope = new RopeSim(n + 1);   // every seat, plus the solo bot
                Rope.Spring = Difficulty == 0 ? 0.03f : Difficulty == 2 ? 0.06f : 0.04f;   // how fast it slides back
                levels = new int[n]; shown = new int[n];
                pulls = new int[n + 1]; wasted = new int[n + 1];
                weights = new float[n + 1];
                botWait = new float[n + 1]; botBurst = new float[n + 1]; botBurstIn = new float[n + 1];
                for (int s = 0; s < n; s++)
                {
                    levels[s] = SeatLevels.Get(s, n);
                    weights[s] = (n == 3 && s == 2 ? SoloPull : 1f) * (levels[s] == SeatLevels.Kid ? KidPull : 1f);
                    if (levels[s] == SeatLevels.Bot) bots.Add(s);
                }
                if (n == 1)
                {
                    bots.Add(n);
                    weights[n] = 1f;
                    botSide = 1;
                }
                foreach (int b in bots) { botWait[b] = Random.Range(0.1f, 0.4f); botBurstIn[b] = Random.Range(2f, 4f); }
                Huds = headers = new ZoneHeader[n];
                pads = new ArcadeButton[n];
            }

            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, emblem: PlayerCount > 1);
            // The pad: off to one side of the rope in a full-width zone, centred in a quarter.
            bool wide = !Compact;
            float size = (Compact ? 190f : 250f) * (levels[i] == SeatLevels.Kid ? 1.15f : 1f);
            var anchor = PlayerCount == 1 ? new Vector2(0.72f, 0.3f) : new Vector2(wide ? 0.72f : 0.5f, 0.56f);
            pads[i] = MakePad(zone, i, anchor, size, levels[i] == SeatLevels.Bot ? "BOT" : "PULL!");
            if (PlayerCount == 1)
            {
                // The bot's pad, across the table at the top: dimmer, upside down (it faces the bot).
                botPad = MakePad(zone, 0, new Vector2(0.28f, 0.72f), size * 0.8f, "BOT");
                botPad.transform.localEulerAngles = new Vector3(0, 0, 180);
                botPad.color = new Color(1, 1, 1, 0.75f);
            }
        }

        ArcadeButton MakePad(RectTransform zone, int seat, Vector2 anchor, float size, string label)
        {
            var rt = UI.Rect("Pad", zone);
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(size, size * 0.9f);
            var pad = rt.gameObject.AddComponent<ArcadeButton>();
            pad.Fill = PlayerStyle.Color(seat);
            pad.raycastTarget = false;
            var text = UI.Text(rt, label, Compact ? 44 : 56, Palette.Cream, TextLook.Outline, "Label");
            text.rectTransform.anchorMin = new Vector2(0, 0.3f);
            return pad;
        }

        protected override void OnStart()
        {
            // The rope crosses every zone (and zones clip their own content), so it lives on a layer above them.
            board = UI.Rect("Rope", transform).Stretch();
            board.SetAsLastSibling();
            rope = UI.Shape(board, PaintRope, "Rope");
            knotAt = UI.Rect("Knot", board);
            knotAt.anchorMin = knotAt.anchorMax = new Vector2(0.5f, 0.5f);
            knotAt.sizeDelta = new Vector2(60, 60);
            AddLineLabels();
            // Faint during the countdown (it crosses the 3-2-1 discs), solid from GO.
            boardFade = board.gameObject.AddComponent<CanvasGroup>();
            boardFade.alpha = 0.35f;
            boardFade.blocksRaycasts = false;
            RefreshHuds();
        }

        protected override void OnBegin() => boardFade.alpha = 1f;

        /// <summary>Who each line belongs to, just outside it, facing that end's players.</summary>
        void AddLineLabels()
        {
            string bottom = PlayerCount == 1 ? "YOUR LINE" : PlayerCount == 2 ? "P1 LINE" : "TEAM P1 + P2";
            string top = PlayerCount == 1 ? "BOT LINE" : PlayerCount == 2 ? "P2 LINE" : PlayerCount == 3 ? "P3 LINE · ×1.5" : "TEAM P3 + P4";
            for (int side = 0; side < 2; side++)
            {
                var t = UI.Text(board, side == 0 ? bottom : top, Compact ? 26 : 30, Palette.A(Palette.Cream, 0.9f), TextLook.Outline, "LineLabel");
                var rt = t.rectTransform;
                rt.anchorMin = new Vector2(0, side == 0 ? 1f / 7f : 6f / 7f);
                rt.anchorMax = new Vector2(1, side == 0 ? 1f / 7f : 6f / 7f);
                rt.sizeDelta = new Vector2(0, 40);
                // Beyond the line (toward the screen edge), and off the rope.
                rt.anchoredPosition = new Vector2(side == 0 ? -150 : 150, side == 0 ? -30 : 30);
                if (side == 1 && PlayerCount > 1) rt.localEulerAngles = new Vector3(0, 0, 180);
            }
        }

        // ── The round ──────────────────────────────────────────────────────────────────────

        protected override void Tick(float dt)
        {
            TimeLeft = Mathf.Max(0, TimeLeft - dt);
            BotStep(dt);
            Rope.Step(dt);
            PlaceKnot();
            RefreshHuds();
            int won = Rope.Winner;
            if (won >= 0) { Win(won); return; }
            if (TimeLeft <= 0) End();
        }

        /// <summary>Finish the round. The rope layer sits above every zone, so it fades back first:
        /// the win moment's pill and words (drawn in the zones) must not be striped by the rope.</summary>
        void End()
        {
            StartCoroutine(Ease.Tween(0.3f, k => { if (boardFade) boardFade.alpha = Mathf.Lerp(1f, 0.15f, k); }, Ease.OutCubic));
            Finish(Scores());
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (levels[player] == SeatLevels.Bot) return;   // the phone plays this seat
            Pull(player, SideOf(player), pads[player], true);
        }

        /// <summary>One tap on a pad: it counts unless it came too fast (then it only presses the pad).</summary>
        void Pull(int tapper, int side, ArcadeButton pad, bool human)
        {
            pad.Hit();
            bool counted = Rope.Tap(tapper, side, weights[tapper]);
            if (!counted) { wasted[tapper]++; return; }
            pulls[tapper]++;
            var rt = (RectTransform)pad.transform;
            Sfx.Play(Sfx.Id.Tap, human ? 0.7f : 0.35f, 0.85f + 0.3f * Mathf.Clamp01(Rope.Pull[side] / 5f), 0.04f);
            if (human) Haptics.Play(Haptics.Kind.Light);
            Fx.Layer?.Ring(rt.position, Palette.A(Palette.Cream, 0.7f), rt.rect.width * 0.4f, 0.28f);
        }

        // ── Bots ───────────────────────────────────────────────────────────────────────────

        /// <summary>Bots tap at a steady rate with the odd burst (difficulty sets both).</summary>
        void BotStep(float dt)
        {
            foreach (int b in bots)
            {
                botBurstIn[b] -= dt;
                if (botBurstIn[b] <= 0)
                {
                    botBurst[b] = BotBurstLength;
                    botBurstIn[b] = Random.Range(2.5f, 4.5f) + BotBurstLength;
                }
                float rate = BotRate + (botBurst[b] > 0 ? 2.5f : 0f);
                botBurst[b] -= dt;
                botWait[b] -= dt;
                if (botWait[b] > 0) continue;
                botWait[b] += Random.Range(0.85f, 1.15f) / rate;
                bool solo = b == PlayerCount;
                Pull(b, solo ? botSide : SideOf(b), solo ? botPad : pads[b], false);
            }
        }

        // ── Ending ─────────────────────────────────────────────────────────────────────────

        /// <summary>Each seat's result: its side's progress (on the side's captain only, so team totals
        /// aren't counted twice).</summary>
        int[] Scores()
        {
            var s = new int[PlayerCount];
            for (int side = 0; side < 2; side++)
            {
                int c = Captain(side);
                if (c < PlayerCount) s[c] = Rope.Progress(side);
            }
            return s;
        }

        void Win(int side)
        {
            finishSeconds = RoundLength - TimeLeft;
            Sfx.Play(Sfx.Id.Boom, 0.6f, 1.3f);
            Sfx.Play(Sfx.Id.Correct);
            Haptics.Play(Haptics.Kind.Heavy);
            int zone = Captain(side) < PlayerCount ? Captain(side) : 0;
            Burst(zone, knotAt, 24, Palette.Confetti, UIParticles.Kind.Star, 900, 24, 0.8f, 600);
            Fx.Layer?.Ring(knotAt.position, Palette.Gold, 160f, 0.45f);
            var z = Zones[zone];
            Fx.FloatText(this, z, (Vector2)z.InverseTransformPoint(knotAt.position) - z.rect.center, "SNAP!", Palette.Gold, Compact ? 70 : 96, 60f, 1f);
            End();
        }

        // ── View ───────────────────────────────────────────────────────────────────────────

        void RefreshHuds()
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                shown[i] = Rope.Progress(SideOf(i));
                headers[i].SetScore(shown[i]);
            }
            int secs = Mathf.CeilToInt(TimeLeft);
            if (secs == shownSecs) return;
            bool hurry = Begun && secs <= 5;
            if (hurry && secs > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0f);
            shownSecs = secs;
            foreach (var h in headers) h.SetTimer(secs.ToString(), hurry);
        }

        /// <summary>Where the knot is drawn: between the two lines, by <see cref="RopeSim.Knot"/>.</summary>
        float KnotY(Rect r)
        {
            float mid = r.center.y, line = r.height * (0.5f - 1f / 7f);
            return mid + Rope.Knot * line;
        }

        void PlaceKnot()
        {
            if (Mathf.Abs(Rope.Knot - lastKnot) < 0.0005f) return;
            lastKnot = Rope.Knot;
            var r = board.rect;
            knotAt.anchoredPosition = new Vector2(0, KnotY(r) - r.center.y);
            rope.Redraw();
        }

        /// <summary>The two dashed goal lines, the rope down the middle (its twists slide with the knot),
        /// and the knot, wobbling a little when it moves fast.</summary>
        void PaintRope(Painter p, Rect r)
        {
            if (Rope == null) return;
            var dash = Palette.A(Palette.Cream, 0.7f);
            float lineH = Compact ? 6f : 8f;
            foreach (float y in new[] { r.yMin + r.height / 7f, r.yMax - r.height / 7f })
                for (float x = r.xMin + 8; x < r.xMax; x += 44)
                    p.RoundedRect(new Rect(x, y - lineH / 2, 26, lineH), lineH / 2, dash);

            float w = Compact ? 18f : 22f;
            float cx = r.center.x;
            float y0 = r.yMin + 30, y1 = r.yMax - 30;
            var ropeCol = Palette.Fuse;
            var twist = Palette.Darken(Palette.Fuse, 0.35f);
            p.RoundedRect(new Rect(cx - w / 2, y0, w, y1 - y0), w / 2, ropeCol);
            // Twist ticks, shifted with the knot so the rope looks like it is being hauled.
            float step = w * 0.9f;
            float shift = (KnotY(r) - r.center.y) % step;
            for (float y = y0 + w / 2 + shift; y < y1 - w / 2; y += step)
            {
                if (y < y0 + w / 2) continue;
                p.Line(new Vector2(cx - w * 0.38f, y - w * 0.3f), new Vector2(cx + w * 0.38f, y + w * 0.3f), w * 0.14f, twist);
            }

            // The knot.
            float ky = KnotY(r);
            float wob = Mathf.Min(0.08f, Mathf.Abs(Rope.Velocity) * 0.25f) * Mathf.Sin(Time.time * 30f);
            float kr = (Compact ? 30f : 38f) * (1f + wob);
            var kc = new Vector2(cx, ky);
            p.Circle(kc - new Vector2(0, kr * 0.12f), kr * 1.04f, Palette.A(Palette.Ink, 0.18f));
            p.Circle(kc, kr, Palette.Darken(Palette.Fuse, 0.22f));
            p.Circle(kc, kr * 0.8f, Palette.Fuse);
            for (int k = 0; k < 2; k++)
            {
                var arc = Painter.EllipsePoints(kc + new Vector2(0, -kr * (0.25f + 0.28f * k)), kr * (0.55f - 0.12f * k), kr * (0.42f - 0.1f * k), Mathf.PI * 0.18f, Mathf.PI * 0.82f, 12);
                p.Polyline(arc, kr * 0.13f, twist);
            }
        }

        // ── Results ────────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (pulls == null || seat < 0 || seat >= PlayerCount) return null;
            string line = $"{pulls[seat]} pulls";
            if (wasted[seat] >= 5) line += $" · {wasted[seat]} too fast";
            return line;
        }

        /// <summary>STRONG ARM (most counted pulls) and NICE RHYTHM (fewest wasted taps, among those who pulled).</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (pulls == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int a = -1;
                for (int s = 0; s < PlayerCount; s++) if (pulls[s] > 0 && (a < 0 || pulls[s] > pulls[a])) a = s;
                if (a >= 0) list.Add((a, "STRONG ARM"));
                int b = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (s != a && pulls[s] >= 20 && (b < 0 || wasted[s] < wasted[b])) b = s;
                if (b >= 0) list.Add((b, "NICE RHYTHM"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        /// <summary>The game card picture: a rope with its knot between two coloured posts.</summary>
        public static void Card(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            float h = s * 0.09f;
            p.RoundedRect(new Rect(c.x - s * 0.46f, c.y - s * 0.24f, s * 0.1f, s * 0.48f), s * 0.05f, PlayerStyle.Color(0));
            p.RoundedRect(new Rect(c.x + s * 0.36f, c.y - s * 0.24f, s * 0.1f, s * 0.48f), s * 0.05f, PlayerStyle.Color(1));
            p.RoundedRect(new Rect(c.x - s * 0.38f, c.y - h / 2, s * 0.76f, h), h / 2, Palette.Fuse);
            var twist = Palette.Darken(Palette.Fuse, 0.35f);
            for (float x = c.x - s * 0.34f; x < c.x + s * 0.34f; x += h * 0.9f)
                p.Line(new Vector2(x - h * 0.3f, c.y - h * 0.38f), new Vector2(x + h * 0.3f, c.y + h * 0.38f), h * 0.14f, twist);
            var kc = c + new Vector2(-s * 0.08f, 0);
            float kr = s * 0.13f;
            p.Circle(kc, kr, Palette.Darken(Palette.Fuse, 0.22f));
            p.Circle(kc, kr * 0.8f, Palette.Fuse);
            // An arrow: the knot is going that way.
            p.Line(c + new Vector2(-s * 0.1f, s * 0.24f), c + new Vector2(-s * 0.3f, s * 0.24f), s * 0.035f, Palette.Cream);
            p.Line(c + new Vector2(-s * 0.3f, s * 0.24f), c + new Vector2(-s * 0.23f, s * 0.3f), s * 0.035f, Palette.Cream);
            p.Line(c + new Vector2(-s * 0.3f, s * 0.24f), c + new Vector2(-s * 0.23f, s * 0.18f), s * 0.035f, Palette.Cream);
        }
    }
}
