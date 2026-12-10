using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Color Call for 1–4 players. A colour word shows in the middle printed in a different ink; everyone
    /// races to tap the right colour on their own buttons. The rule is TAP THE INK, until a "FLIP!" swaps
    /// it to TAP THE WORD (and back).
    /// First right tap +1 and a new word 0.4 s later · a wrong tap −1 (never below 0) and that player sits
    /// out the rest of the word · nobody gets it in time: a new word.
    /// With company it's first to <see cref="Target"/>, or the highest score when the 45 s run out; the
    /// word panel sits on the seam with the word printed twice, once facing each side.
    /// Solo is 45 s against the clock: every 5 in a row earns a bonus point, and words come quicker as
    /// the run grows.
    /// Buttons are a row of 4 for 1–2 players and a 2×2 grid in the 3–4 player quadrants, in a different
    /// order for every player so nobody can copy. The difficulty slider is KID (4 colours, always the
    /// ink), NORMAL (the rule flips now and then) or PRO (6 colours, a flip every few words, less time).
    /// All the round's state is in plain fields with a seeded generator, so it could be synced later.
    /// </summary>
    public class ColorCallGame : MiniGame
    {
        public const int Target = 10;
        const float RoundLength = 45f;
        const float NextWordDelay = 0.4f, FlipWarning = 0.8f;
        const int StreakBonusEvery = 5;

        static readonly string[] Names = { "RED", "BLUE", "GREEN", "YELLOW", "PURPLE", "ORANGE" };
        static readonly Color[] Inks = { Palette.Bad, Palette.SkyBottom, Palette.Good, Palette.Gold, Palette.Purple, Palette.Orange };

        public enum Phase { Ready, Live, Warning, Between }

        // ── The round, in plain fields ───────────────────────────────────────────────────
        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        /// <summary>Seeds the word generator. Set before Init to replay a round (0: pick one).</summary>
        public int Seed;
        public Phase State { get; private set; }
        /// <summary>The word shown and the ink it is printed in (indices into the colour list; never equal).</summary>
        public int Word { get; private set; }
        public int Ink { get; private set; }
        /// <summary>The rule: tap the word's colour (after a FLIP) rather than the ink.</summary>
        public bool TapWord { get; private set; }
        /// <summary>The colour that scores right now.</summary>
        public int Answer => TapWord ? Word : Ink;
        public int WordNo { get; private set; }
        /// <summary>Per seat: tapped a wrong colour, so out until the next word.</summary>
        public bool[] Locked { get; private set; }
        /// <summary>Per seat: which colour each of their buttons is (shuffled per player).</summary>
        public int[][] Order { get; private set; }
        public float TimeLeft { get; private set; } = RoundLength;
        public int Colours => Difficulty == 2 ? 6 : 4;
        System.Random rng;
        float phaseLeft;      // seconds left of the word (Live), the warning or the pause before the next word
        float clock, shownAt;
        int wordsSinceFlip;
        int shownSecs = -1;

        public override int ScoreTarget => PlayerCount > 1 ? Target : 0;
        public override bool UsesCentre => true;

        float WordSeconds
        {
            get
            {
                float t = Difficulty switch { 0 => 3.5f, 2 => 2.2f, _ => 3f };
                // Solo: the word timeout shrinks as the run grows.
                if (PlayerCount == 1) t = Mathf.Max(t * 0.6f, t - 0.1f * streaks[0]);
                return t;
            }
        }

        // Round stats per seat, for the results.
        int[] taps, right, wrong, streaks, bestStreak;
        float[] fastest;   // quickest right tap after its word showed, in seconds (0: none yet)

        ZoneHeader[] headers;
        RectTransform[][] cells;      // [player][button]: the tap area
        ShapeGraphic[][] balls;       // [player][button]
        int[][] marks;                // [player][button]: 0 none, 1 right (tick), 2 wrong (cross)
        float[][] markUntil;
        CanvasGroup[] trays;
        RectTransform panel;
        CanvasGroup panelGroup;
        readonly List<TextMeshProUGUI> wordLabels = new List<TextMeshProUGUI>(2);
        readonly List<TextMeshProUGUI> ruleLabels = new List<TextMeshProUGUI>(2);

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                rng = new System.Random(Seed != 0 ? Seed : Random.Range(1, int.MaxValue));
                Scores = new int[n];
                Locked = new bool[n];
                Order = new int[n][];
                taps = new int[n]; right = new int[n]; wrong = new int[n]; streaks = new int[n]; bestStreak = new int[n];
                fastest = new float[n];
                Huds = headers = new ZoneHeader[n];
                cells = new RectTransform[n][];
                balls = new ShapeGraphic[n][];
                marks = new int[n][];
                markUntil = new float[n][];
                trays = new CanvasGroup[n];
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: PlayerCount > 1, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);

            // This player's buttons, in their own order.
            int count = Colours;
            var order = new int[count];
            for (int k = 0; k < count; k++) order[k] = k;
            for (int k = count - 1; k > 0; k--)
            {
                int j = rng.Next(k + 1);
                (order[k], order[j]) = (order[j], order[k]);
            }
            Order[i] = order;

            // 1–2 players: a row of 4 (or 3×2 for PRO's six). 3–4 players: a 2×2 grid (or 3×2) in the quadrant.
            int cols = Compact ? (count == 4 ? 2 : 3) : (count == 4 ? 4 : 3);
            int rows = count / cols;
            float areaH = Compact ? (count == 4 ? 320 : 230) : (count == 4 ? 180 : 330);
            var area = UI.Rect("ButtonArea", zone);
            area.anchorMin = Vector2.zero;
            area.anchorMax = new Vector2(1, 0);
            area.pivot = new Vector2(0.5f, 0);
            area.offsetMin = new Vector2(16, headerH + (SoloLayout ? 30 : 8));
            area.offsetMax = new Vector2(-16, headerH + (SoloLayout ? 30 : 8) + areaH);
            var trayRT = UI.Rect("Tray", area);
            var fit = trayRT.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fit.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)cols / rows;
            UI.Box(trayRT, PlayerStyle.Tone(i, 0.2f), Compact ? 44 : 56, "TrayBox");
            trays[i] = trayRT.gameObject.AddComponent<CanvasGroup>();
            trays[i].blocksRaycasts = false;

            cells[i] = new RectTransform[count];
            balls[i] = new ShapeGraphic[count];
            marks[i] = new int[count];
            markUntil[i] = new float[count];
            for (int k = 0; k < count; k++)
            {
                int col = k % cols, row = k / cols;
                var cell = UI.Rect($"Button{k}", trayRT).Anchor(
                    new Vector2((float)col / cols, 1f - (float)(row + 1) / rows),
                    new Vector2((float)(col + 1) / cols, 1f - (float)row / rows));
                cells[i][k] = cell;
                int seat = i, slot = k;
                balls[i][k] = UI.Shape(cell, (p, r) => PaintBall(p, r, Inks[Order[seat][slot]], marks[seat][slot]), "Ball");
            }
        }

        protected override void OnStart()
        {
            // The word panel: on the seam over every zone with the word printed twice (one copy faces each
            // side), or alone in the top half of a solo player's screen.
            bool solo = SoloLayout;
            panel = UI.Rect("WordPanel", solo ? Zones[0] : (RectTransform)transform);
            if (solo) panel.Anchor(new Vector2(0.06f, 0.42f), new Vector2(0.94f, 0.7f));
            else
            {
                panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
                panel.sizeDelta = Compact ? new Vector2(340, 250) : new Vector2(460, 300);
            }
            panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
            panelGroup.blocksRaycasts = false;
            UI.Box(panel, Palette.Ink, Compact ? 44 : 56, "Box");
            if (solo) BuildFace(UI.Rect("Face", panel).Stretch(), 120, 34);
            else
            {
                float word = Compact ? 60 : 78, rule = Compact ? 20 : 25;
                BuildFace(UI.Rect("Near", panel).Anchor(Vector2.zero, new Vector2(1, 0.5f)), word, rule);
                var far = UI.Rect("Far", panel).Anchor(new Vector2(0, 0.5f), Vector2.one);
                far.localEulerAngles = new Vector3(0, 0, 180);   // faces the players on the other side
                BuildFace(far, word, rule);
            }
            State = Phase.Ready;
            ShowPanel();
            Refresh();
        }

        /// <summary>One reading of the panel: the word above, the rule line below it.</summary>
        void BuildFace(RectTransform face, float wordSize, float ruleSize)
        {
            var w = UI.Text(face, "", wordSize, Palette.Cream, TextLook.Outline, "Word");
            w.rectTransform.anchorMin = new Vector2(0, 0.3f);
            w.rectTransform.offsetMin = new Vector2(12, 0);
            w.rectTransform.offsetMax = new Vector2(-12, 0);
            w.enableAutoSizing = true;
            w.fontSizeMin = wordSize * 0.5f;
            w.fontSizeMax = wordSize;
            wordLabels.Add(w);
            var r = UI.Text(face, "", ruleSize, Palette.A(Palette.Cream, 0.7f), TextLook.Plain, "Rule");
            r.rectTransform.anchorMax = new Vector2(1, 0.32f);
            r.rectTransform.offsetMin = new Vector2(10, 4);
            r.rectTransform.offsetMax = new Vector2(-10, 0);
            ruleLabels.Add(r);
        }

        protected override void OnBegin() => NextWord();

        protected override void Update()
        {
            base.Update();
            // Ticks and crosses on the buttons fade after a moment.
            if (marks == null) return;
            for (int i = 0; i < marks.Length; i++)
                for (int k = 0; k < marks[i].Length; k++)
                    if (marks[i][k] != 0 && Time.time > markUntil[i][k]) SetMark(i, k, 0);
            if (Done && panelGroup != null && panelGroup.alpha > 0)
                panelGroup.alpha = Mathf.MoveTowards(panelGroup.alpha, 0, Time.deltaTime * 4f);   // out of the way of the win moment
        }

        protected override void Tick(float dt)
        {
            clock += dt;
            TimeLeft -= dt;
            if (TimeLeft <= 0)
            {
                TimeLeft = 0;
                Refresh();
                End();
                return;
            }
            phaseLeft -= dt;
            if (phaseLeft <= 0)
            {
                switch (State)
                {
                    case Phase.Live: TimeOut(); break;
                    case Phase.Warning: ShowWord(); break;
                    case Phase.Between: NextWord(); break;
                }
            }
            Refresh();
        }

        /// <summary>The next word, sometimes after a "FLIP!" that swaps the rule.</summary>
        void NextWord()
        {
            WordNo++;
            wordsSinceFlip++;
            bool flip = Difficulty switch
            {
                0 => false,
                2 => wordsSinceFlip >= 3 && rng.NextDouble() < 0.4,
                _ => wordsSinceFlip >= 5 && rng.NextDouble() < 0.15,
            };
            if (!flip)
            {
                ShowWord();
                return;
            }
            // The rule flips: a gold slam and a short warning before the word shows.
            TapWord = !TapWord;
            wordsSinceFlip = 0;
            State = Phase.Warning;
            phaseLeft = FlipWarning;
            ShowPanel();
            Spring.Pop(panel, 10f);
            Sfx.Play(Sfx.Id.Whoosh, 0.7f, 1.2f);
            Sfx.Play(Sfx.Id.Beep, 0.8f, 1.5f, 0);
            Haptics.Play(Haptics.Kind.Medium);
            for (int i = 0; i < PlayerCount; i++)
            {
                Shake(i, 10f);
                Fx.Flash(this, ZoneEdgeOf(i), Palette.A(Palette.Gold, 0.35f), 0.3f);
            }
        }

        /// <summary>A fresh word in a different ink; everyone can tap again.</summary>
        void ShowWord()
        {
            int n = Colours;
            int word, ink;
            int tries = 0;
            do
            {
                word = rng.Next(n);
                ink = rng.Next(n - 1);
                if (ink >= word) ink++;   // the ink is never the word's own colour
            } while (word == Word && ink == Ink && ++tries < 10);   // not the same card twice in a row
            Word = word;
            Ink = ink;
            for (int i = 0; i < PlayerCount; i++)
            {
                Locked[i] = false;
                trays[i].alpha = 1f;
            }
            State = Phase.Live;
            phaseLeft = WordSeconds;
            shownAt = clock;
            ShowPanel();
            Spring.Pop(panel, 4f);
            Sfx.Play(Sfx.Id.Pop, 0.5f, 1.1f);
        }

        /// <summary>Nobody got it in time.</summary>
        void TimeOut()
        {
            if (PlayerCount == 1) SetStreak(0, 0);
            Between(0.25f);
            foreach (var w in wordLabels) w.alpha = 0.35f;
            Sfx.Play(Sfx.Id.Miss, 0.5f, 0.9f);
        }

        void Between(float seconds)
        {
            State = Phase.Between;
            phaseLeft = seconds;
            for (int i = 0; i < PlayerCount; i++) trays[i].alpha = 1f;
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            var row = cells[player];
            for (int k = 0; k < row.Length; k++)
                if (Contains(row[k], screenPos))
                {
                    Tap(player, k);
                    return;
                }
        }

        /// <summary><paramref name="player"/> taps their button <paramref name="k"/>. Public for tests.</summary>
        public void Tap(int player, int k)
        {
            if (Done || !Begun || State != Phase.Live) return;
            if (Locked[player])
            {
                Spring.Squash(balls[player][k].transform, 3f);
                Sfx.Play(Sfx.Id.Miss, 0.4f, 0.8f);
                return;
            }
            taps[player]++;
            Spring.Pop(balls[player][k].transform, 6f);
            Sfx.Play(Sfx.Id.Tap, 0.6f, 1.1f);
            if (Order[player][k] == Answer) Right(player, k);
            else Wrong(player, k);
        }

        /// <summary>First right tap: +1 (a solo streak of 5 earns a bonus), and the next word comes.</summary>
        void Right(int player, int k)
        {
            right[player]++;
            float react = clock - shownAt;
            if (fastest[player] <= 0 || react < fastest[player]) fastest[player] = react;
            SetStreak(player, streaks[player] + 1);
            int pts = 1;
            bool bonus = PlayerCount == 1 && streaks[player] % StreakBonusEvery == 0;
            if (bonus) pts++;
            Scores[player] += pts;
            SetMark(player, k, 1);
            Between(NextWordDelay);

            Sfx.Play(Sfx.Id.Correct, 1f, 1f + 0.03f * Mathf.Min(streaks[player], 10));
            Haptics.Play(Haptics.Kind.Medium);
            var ball = (RectTransform)balls[player][k].transform;
            Burst(player, ball, 12, new[] { Palette.Good, Palette.Cream, Palette.Gold }, UIParticles.Kind.Star, 600, 22, 0.5f);
            Fx.Layer?.Ring(ball.position, Palette.Cream, ball.rect.width * 0.45f, 0.3f);
            Say(player, bonus ? "+1  STREAK +1" : "+1", bonus ? Palette.Gold : Palette.Cream);
            Spring.Pop(panel, 3f);
            headers[player].SetScore(Scores[player]);
            if (PlayerCount > 1 && Scores[player] >= Target) End();   // the winning tap ends it, not the next tick
        }

        /// <summary>A wrong colour: −1 (never below 0) and this player is out until the next word.</summary>
        void Wrong(int player, int k)
        {
            wrong[player]++;
            SetStreak(player, 0);
            Scores[player] = Mathf.Max(0, Scores[player] - 1);
            SetMark(player, k, 2);
            Sfx.Play(Sfx.Id.Wrong);
            Haptics.Play(Haptics.Kind.Error);
            Shake(player, 14f);
            Say(player, "-1", Palette.Cream);
            headers[player].SetScore(Scores[player]);
            if (PlayerCount == 1)
            {
                Between(NextWordDelay);   // solo: on to the next word
                return;
            }
            Locked[player] = true;
            trays[player].alpha = 0.45f;
            bool allOut = true;
            for (int i = 0; i < PlayerCount; i++) if (!Locked[i]) allOut = false;
            if (allOut) Between(NextWordDelay);
        }

        void SetStreak(int player, int n)
        {
            streaks[player] = n;
            if (n > bestStreak[player]) bestStreak[player] = n;
            headers[player].SetStreak(n);
        }

        void SetMark(int player, int k, int mark)
        {
            marks[player][k] = mark;
            markUntil[player][k] = Time.time + 0.45f;
            balls[player][k].Redraw();
        }

        /// <summary>Floating text over a player's buttons, the right way up for them.</summary>
        void Say(int player, string text, Color col)
        {
            var zone = Zones[player];
            var tray = (RectTransform)trays[player].transform;
            var at = (Vector2)zone.InverseTransformPoint(tray.position) + new Vector2(0, tray.rect.height * 0.5f + 40);
            Fx.FloatText(this, zone, at, text, col, Compact ? 46 : 60, 50f);
        }

        void End()
        {
            if (Done) return;
            Finish(Scores);
        }

        /// <summary>The panel shows the word in its ink (or FLIP! during the warning) and the rule.</summary>
        void ShowPanel()
        {
            string word, rule;
            Color wordCol, ruleCol;
            switch (State)
            {
                case Phase.Ready:
                    word = "READY?";
                    wordCol = Palette.Cream;
                    rule = TapWord ? "TAP THE WORD" : "TAP THE INK COLOUR";
                    ruleCol = Palette.A(Palette.Cream, 0.7f);
                    break;
                case Phase.Warning:
                    word = "FLIP!";
                    wordCol = Palette.Gold;
                    rule = TapWord ? "NOW TAP THE WORD" : "BACK TO THE INK";
                    ruleCol = Palette.Gold;
                    break;
                default:
                    word = Names[Word];
                    wordCol = Inks[Ink];
                    rule = TapWord ? "FLIP! TAP THE WORD" : "TAP THE INK COLOUR";
                    ruleCol = TapWord ? Palette.Gold : Palette.A(Palette.Cream, 0.7f);
                    break;
            }
            foreach (var w in wordLabels)
            {
                w.text = word;
                w.color = wordCol;
                w.alpha = 1f;
            }
            foreach (var r in ruleLabels)
            {
                r.text = rule;
                r.color = ruleCol;
            }
        }

        void Refresh()
        {
            int secs = Mathf.CeilToInt(TimeLeft);
            bool timerChanged = secs != shownSecs;
            if (timerChanged && Begun && secs <= 5 && secs > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0);
            shownSecs = secs;
            for (int i = 0; i < PlayerCount; i++)
            {
                if (timerChanged) headers[i].SetTimer(secs.ToString(), Begun && secs <= 5);
                headers[i].SetScore(Scores[i]);
                if (PlayerCount > 1 && !Done) headers[i].SetToGo(Target - Scores[i]);
            }
        }

        // ── Art ─────────────────────────────────────────────────────────────────────────

        /// <summary>A glossy colour button: a darker base, the ball, a shine; a white halo with a tick
        /// (right) or a cross (wrong) just after a tap.</summary>
        static void PaintBall(Painter p, Rect r, Color col, int mark)
        {
            float s = Mathf.Min(r.width, r.height);
            float rad = s * 0.38f;
            var c = r.center + new Vector2(0, s * 0.02f);
            if (mark != 0) p.Circle(c, rad * 1.2f, Palette.A(Palette.Cream, 0.9f));
            p.Circle(c - new Vector2(0, rad * 0.1f), rad, Palette.Darken(col, 0.3f));
            p.Circle(c, rad, col);
            p.Ellipse(c + new Vector2(-rad * 0.38f, rad * 0.4f), rad * 0.28f, rad * 0.16f, Palette.A(Palette.Cream, 0.5f));
            if (mark == 0) return;
            p.Circle(c, rad * 0.5f, Palette.Cream);
            var g = new Rect(c.x - rad * 0.55f, c.y - rad * 0.55f, rad * 1.1f, rad * 1.1f);
            if (mark == 1) Glyphs.Tick(p, g, Palette.Good);
            else Glyphs.Cross(p, g, Palette.Bad);
        }

        /// <summary>A navy word tile: three rounded "letters" in an ink that isn't the word.</summary>
        static void PaintWordTile(Painter p, Rect tile, Color ink)
        {
            p.RoundedRect(tile, tile.height * 0.28f, Palette.Ink);
            float lw = tile.width * 0.2f, gap = tile.width * 0.06f, lh = tile.height * 0.42f;
            float x = tile.center.x - (lw * 3 + gap * 2) / 2;
            for (int k = 0; k < 3; k++)
                p.RoundedRect(new Rect(x + k * (lw + gap), tile.center.y - lh / 2, lw, lh), lw * 0.3f, ink);
        }

        /// <summary>The game card: a word tile in a mismatched ink over a row of four colour buttons.</summary>
        public static void PaintCardIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            PaintWordTile(p, new Rect(c.x - s * 0.4f, c.y, s * 0.8f, s * 0.36f), Palette.Bad);
            for (int k = 0; k < 4; k++)
                PaintBall(p, new Rect(c.x - s * 0.44f + k * s * 0.22f, c.y - s * 0.3f, s * 0.22f, s * 0.22f), Inks[(k + 1) % 4], 0);
        }

        /// <summary>Help row: the word tile alone.</summary>
        public static void PaintWordIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            PaintWordTile(p, new Rect(r.center.x - s * 0.45f, r.center.y - s * 0.2f, s * 0.9f, s * 0.4f), Palette.SkyBottom);
        }

        /// <summary>Help row: a button with a tick.</summary>
        public static void PaintRightIcon(Painter p, Rect r) => PaintBall(p, r, Palette.SkyBottom, 1);

        /// <summary>Help row: a button with a cross.</summary>
        public static void PaintWrongIcon(Painter p, Rect r) => PaintBall(p, r, Palette.Good, 2);

        /// <summary>Help row: the gold FLIP sign, two arrows chasing each other.</summary>
        public static void PaintFlipIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            p.Circle(c, s * 0.42f, Palette.Gold);
            float w = s * 0.07f;
            p.Line(c + new Vector2(-s * 0.2f, s * 0.1f), c + new Vector2(s * 0.14f, s * 0.1f), w, Palette.Ink);
            p.Polygon(new[] { c + new Vector2(s * 0.12f, s * 0.2f), c + new Vector2(s * 0.26f, s * 0.1f), c + new Vector2(s * 0.12f, 0) }, Palette.Ink);
            p.Line(c + new Vector2(s * 0.2f, -s * 0.1f), c + new Vector2(-s * 0.14f, -s * 0.1f), w, Palette.Ink);
            p.Polygon(new[] { c + new Vector2(-s * 0.12f, 0), c + new Vector2(-s * 0.26f, -s * 0.1f), c + new Vector2(-s * 0.12f, -s * 0.2f) }, Palette.Ink);
        }

        // ── Results ─────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (taps == null || seat < 0 || seat >= taps.Length) return null;
            if (taps[seat] == 0) return "No taps";
            string line = $"{right[seat]} right · {wrong[seat]} wrong";
            if (bestStreak[seat] >= 2) line += $" · best ×{bestStreak[seat]}";
            return line;
        }

        /// <summary>Up to three fun awards, each to a different player where possible:
        /// QUICKEST (fastest right tap), SHARPEST (accuracy), ON FIRE (longest run).</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (taps == null || PlayerCount < 2) return null;
                int n = PlayerCount;
                var given = new bool[n];
                var list = new List<(int, string)>(3);
                void Give(string title, System.Func<int, float> value, float min)
                {
                    if (list.Count >= Mathf.Min(3, n)) return;
                    int pick = -1;
                    for (int s = 0; s < n; s++)
                        if (!given[s] && value(s) >= min && (pick < 0 || value(s) > value(pick))) pick = s;
                    if (pick < 0) return;
                    given[pick] = true;
                    list.Add((pick, title));
                }
                Give("QUICKEST", s => fastest[s] > 0 ? 1f / fastest[s] : -1f, 0f);
                Give("SHARPEST", s => taps[s] >= 4 ? (float)right[s] / taps[s] : -1f, 0.75f);
                Give("ON FIRE", s => bestStreak[s], 3);
                return list.Count > 0 ? list.ToArray() : null;
            }
        }
    }
}
