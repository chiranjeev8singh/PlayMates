using System.Collections.Generic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Pipe Twist for 1–4 players.
    ///
    /// Each zone has a grid of pipe tiles with a tap above the top-left tile and a bucket under the
    /// bottom-right one. A tap on a tile turns it a quarter turn clockwise. The first to join the tap
    /// to the bucket wins the layout (+1): water runs through their pipes while everyone else freezes,
    /// then a new layout comes. First to <see cref="Target"/> wins. A layout nobody joins in
    /// <see cref="LayoutSeconds"/> scores nothing.
    ///
    /// Every seat at the same level gets the very same layout and scramble (one seed per layout and
    /// level), so the race is fair. Seat levels: KID 3×3 with fatter pipes and a wobble hint on a wrong
    /// tile now and then; NORMAL 4×4; PRO 4 wide × 5 tall with tee pieces and no hints. A BOT seat
    /// plays a NORMAL board, turning one wrong tile at a time.
    /// Solo is a time attack: solve <see cref="Target"/> layouts as fast as you can.
    /// </summary>
    public class PipeTwistGame : MiniGame
    {
        public const int Target = 5;
        public const float LayoutSeconds = 45f;
        const int MaxLayouts = 9;          // backstop: after this many layouts the best score wins
        const float BreakSeconds = 1.9f;   // the water runs, then the next layout
        const float HintEvery = 6f;        // KID: a wrong tile wobbles after this long without a join
        const float FlowStep = 0.07f;      // seconds for the water to fill one tile

        // ── Game state (plain fields, so a Wi-Fi host could sync it later) ───────────────────
        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        public override int ScoreTarget => Target;
        /// <summary>Each seat's own copy of the current layout.</summary>
        public PipeBoard[] Boards { get; private set; }
        /// <summary>The match's seed: with the layout number and a seat's level it rebuilds any board.</summary>
        public int MatchSeed;
        /// <summary>Layouts dealt so far (the current one included).</summary>
        public int LayoutNo { get; private set; }
        public float LayoutLeft { get; private set; }
        /// <summary>True between layouts, while the winner's water runs.</summary>
        public bool Between { get; private set; }
        /// <summary>Who joined the current layout first (-1: nobody yet).</summary>
        public int LayoutWinner { get; private set; } = -1;
        float breakLeft, clock, layoutStart, finishSeconds = -1;
        int[] levels;
        int[] turns, joins;
        float[] fastest;
        float[] botAt, hintAt;
        bool anyBot;

        // ── Views ─────────────────────────────────────────────────────────────────────────
        ZoneHeader[] headers;
        RectTransform[] boardRTs;
        PipeTileView[][] tiles;
        ShapeGraphic[] ends;
        float[] bucketFill;
        ZoneBanner[] banners;
        RoundedBox[] scrims;
        List<int> flow;          // the winning water path, tap to bucket
        int flowSeat = -1;
        float flowT;
        int shownSecs = -1;

        static readonly Color WaterCol = Palette.Hex(0x8FE6FF);
        static readonly Color[] Splash = { Palette.Hex(0x8FE6FF), Palette.Cream, Palette.Hex(0xC9F4FF) };

        public override bool BestIsTime => true;
        public override float RoundSeconds => finishSeconds;
        public override string BestKeySuffix =>
            PlayerCount == 1 && levels != null && levels[0] != SeatLevels.Normal ? "." + SeatLevels.Tag(levels[0]).ToLowerInvariant() : "";

        /// <summary>Board size (columns, rows) and whether tees are dealt, for a seat level.</summary>
        public static (int cols, int rows, bool tees) Size(int level) =>
            level == SeatLevels.Kid ? (3, 3, false) : level == SeatLevels.Pro ? (4, 5, true) : (4, 4, false);

        /// <summary>The level a seat's board is built for (a bot plays a normal board).</summary>
        int BoardLevel(int seat) => levels[seat] == SeatLevels.Bot ? SeatLevels.Normal : levels[seat];

        /// <summary>The seed of layout <paramref name="layout"/> for <paramref name="level"/>: the same for every seat at that level.</summary>
        public static int LayoutSeed(int matchSeed, int layout, int level) => unchecked(matchSeed * 7919 + layout * 104729 + level * 31);

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                Scores = new int[n];
                levels = new int[n];
                for (int s = 0; s < n; s++) levels[s] = SeatLevels.Get(s, n);
                turns = new int[n]; joins = new int[n];
                fastest = new float[n];
                botAt = new float[n]; hintAt = new float[n];
                for (int s = 0; s < n; s++) if (levels[s] == SeatLevels.Bot) anyBot = true;
                Boards = new PipeBoard[n];
                Huds = headers = new ZoneHeader[n];
                boardRTs = new RectTransform[n];
                tiles = new PipeTileView[n][];
                ends = new ShapeGraphic[n];
                bucketFill = new float[n];
                banners = new ZoneBanner[n];
                scrims = new RoundedBox[n];
                MatchSeed = Random.Range(1, int.MaxValue);
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: true, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);

            var (cols, rows, _) = Size(BoardLevel(i));
            var area = UI.Rect("BoardArea", zone).Stretch(Compact ? 14 : 24, headerH + 6, Compact ? 14 : 24, SoloLayout ? 100 : 44);
            var boardRT = UI.Rect("Board", area);
            var fitter = boardRT.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = cols / (rows + TapRows + BucketRows);
            boardRTs[i] = boardRT;

            var col = PlayerStyle.Color(i);
            var back = Palette.Lighten(col, 0.1f);
            var pipe = PlayerStyle.Tone(i, 0.55f);
            bool kid = levels[i] == SeatLevels.Kid;
            var views = new PipeTileView[cols * rows];
            for (int cell = 0; cell < views.Length; cell++)
            {
                var rt = UI.Rect($"Tile{cell}", boardRT).Anchor(CellMin(cell, cols, rows), CellMax(cell, cols, rows));
                var v = rt.gameObject.AddComponent<PipeTileView>();
                v.raycastTarget = false;
                v.Back = back;
                v.Pipe = pipe;
                v.WaterCol = WaterCol;
                v.Width = kid ? 0.36f : 0.26f;
                views[cell] = v;
            }
            tiles[i] = views;

            // The tap and the bucket, drawn over the whole board rect (they sit in its top and bottom bands).
            int seat = i;
            ends[i] = UI.Shape(boardRT, (p, r) => PaintEnds(p, r, seat), "TapAndBucket");
            ends[i].rectTransform.SetAsFirstSibling();

            scrims[i] = ZoneBanner.Scrim(this, zone, i);
            banners[i] = new ZoneBanner(zone, Compact, new Vector2(0.5f, 1f), new Vector2(0, -(SoloLayout ? 130 : 70)), -4f);
        }

        // Board bands, in tile heights: the tap's band above the grid and the bucket's below it.
        const float TapRows = 0.65f, BucketRows = 0.8f;

        static Vector2 CellMin(int cell, int cols, int rows)
        {
            float total = rows + TapRows + BucketRows;
            int c = cell % cols, r = cell / cols;
            return new Vector2((float)c / cols, (BucketRows + rows - 1 - r) / total);
        }

        static Vector2 CellMax(int cell, int cols, int rows)
        {
            float total = rows + TapRows + BucketRows;
            int c = cell % cols, r = cell / cols;
            return new Vector2((float)(c + 1) / cols, (BucketRows + rows - r) / total);
        }

        protected override void OnStart()
        {
            DealLayout();
            Refresh();
        }

        /// <summary>The next layout for everyone: the same seed per level, so equal seats get equal boards.</summary>
        void DealLayout()
        {
            LayoutNo++;
            LayoutLeft = LayoutSeconds;
            layoutStart = clock;
            Between = false;
            LayoutWinner = -1;
            flow = null;
            flowSeat = -1;
            var made = new Dictionary<int, PipeBoard>();
            for (int s = 0; s < PlayerCount; s++)
            {
                int level = BoardLevel(s);
                if (!made.TryGetValue(level, out var master))
                {
                    var (cols, rows, tees) = Size(level);
                    master = PipeBoard.Generate(LayoutSeed(MatchSeed, LayoutNo, level), cols, rows, tees);
                    made[level] = master;
                }
                Boards[s] = master.Clone();
                var b = Boards[s];
                for (int cell = 0; cell < b.Count; cell++)
                {
                    var v = tiles[s][cell];
                    v.Shape = b.Shape[cell];
                    v.Water = false;
                    v.SetTurns(b.Turns[cell]);
                }
                bucketFill[s] = 0;
                ends[s].Redraw();
                scrims[s].gameObject.SetActive(false);
                banners[s].Hide();
                botAt[s] = clock + Random.Range(1.2f, 1.8f);   // a bot looks first
                hintAt[s] = clock + HintEvery;
            }
        }

        protected override void Tick(float dt)
        {
            clock += dt;
            if (Between)
            {
                breakLeft -= dt;
                if (breakLeft <= 0)
                {
                    if (LayoutNo >= MaxLayouts) { Finish(Scores); return; }
                    DealLayout();
                    Sfx.Play(Sfx.Id.Pop, 0.7f, 1.1f);
                }
                Refresh();
                return;
            }
            LayoutLeft -= dt;
            if (anyBot) BotStep();
            if (Between || Done) return;
            for (int s = 0; s < PlayerCount; s++)
                if (levels[s] == SeatLevels.Kid && clock >= hintAt[s]) Hint(s);
            if (LayoutLeft <= 0) TimeUp();
            Refresh();
        }

        protected override void Update()
        {
            base.Update();
            // The water runs tile by tile (cosmetic, so it keeps going through the win moment).
            if (flow == null || flowSeat < 0) return;
            flowT += Time.unscaledDeltaTime;
            int filled = Mathf.Min(flow.Count, Mathf.FloorToInt(flowT / FlowStep) + 1);
            var views = tiles[flowSeat];
            for (int k = 0; k < filled; k++)
                if (!views[flow[k]].Water) { views[flow[k]].Water = true; views[flow[k]].Redraw(); }
            if (filled >= flow.Count && bucketFill[flowSeat] < 1f)
            {
                bool first = bucketFill[flowSeat] <= 0f;
                bucketFill[flowSeat] = Mathf.MoveTowards(bucketFill[flowSeat], 1f, Time.unscaledDeltaTime * 3f);
                ends[flowSeat].Redraw();
                if (first) PlaySplash(flowSeat);
            }
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (Between || levels[player] == SeatLevels.Bot) return;
            int cell = CellAt(player, screenPos);
            if (cell >= 0) TurnTile(player, cell);
        }

        /// <summary>The tile under a screen point on a seat's board, or -1. Works in the board's own
        /// space, so the 180° zones need nothing special; a tap in a gap between tiles still counts.</summary>
        int CellAt(int player, Vector2 screenPos)
        {
            var rt = boardRTs[player];
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out var local)) return -1;
            var r = rt.rect;
            if (r.width <= 0 || r.height <= 0) return -1;
            var b = Boards[player];
            float fx = (local.x - r.xMin) / r.width;
            float units = (local.y - r.yMin) / r.height * (b.Rows + TapRows + BucketRows) - BucketRows;
            int c = Mathf.FloorToInt(fx * b.Cols);
            int row = b.Rows - 1 - Mathf.FloorToInt(units);
            if (c < 0 || c >= b.Cols || units < 0 || row < 0 || row >= b.Rows) return -1;
            return row * b.Cols + c;
        }

        /// <summary>Turn <paramref name="cell"/> on <paramref name="player"/>'s board a quarter turn. Public for tests.</summary>
        public void TurnTile(int player, int cell)
        {
            if (Done || Between) return;
            var b = Boards[player];
            b.Turn(cell);
            turns[player]++;
            var v = tiles[player][cell];
            v.Spin();
            Spring.Pop(v.transform, 2.5f);
            Sfx.Play(Sfx.Id.Click, PlayerCount > 1 ? 0.6f : 0.9f, 1.15f);
            if (PlayerCount == 1) Haptics.Play(Haptics.Kind.Light);   // one phone, many hands: only the big moments buzz
            Fx.Layer?.Ring(v.rectTransform.position, Palette.A(Palette.Cream, 0.7f), v.rectTransform.rect.width * 0.45f, 0.25f);
            hintAt[player] = clock + HintEvery;
            if (b.Connected) Joined(player);
        }

        /// <summary>First to join the tap to the bucket: +1, water runs, everyone else freezes.</summary>
        void Joined(int player)
        {
            Scores[player]++;
            joins[player]++;
            float took = clock - layoutStart;
            if (fastest[player] <= 0 || took < fastest[player]) fastest[player] = took;
            LayoutWinner = player;
            Between = true;
            breakLeft = BreakSeconds;
            flow = Boards[player].FlowPath();
            flowSeat = player;
            flowT = 0;
            headers[player].SetScore(Scores[player]);
            Sfx.Play(Sfx.Id.Clank, 0.8f, 1.2f);
            Sfx.Play(Sfx.Id.Correct, 1f, 1f, 0f);
            Haptics.Play(Haptics.Kind.Medium);
            banners[player].Show(PlayerCount == 1 ? "JOINED!" : "CONNECTED!", Palette.Cream, PlayerStyle.Color(player));
            var zone = Zones[player];
            Fx.FloatText(this, zone, (Vector2)zone.InverseTransformPoint(boardRTs[player].position), "+1", Palette.Gold, Compact ? 58 : 76, 70f);
            if (Scores[player] >= Target)
            {
                // The match is won: the win moment dims the others itself.
                finishSeconds = clock;
                Refresh();
                Finish(Scores);
                return;
            }
            for (int s = 0; s < PlayerCount; s++)
                if (s != player) scrims[s].gameObject.SetActive(true);
        }

        void TimeUp()
        {
            Between = true;
            breakLeft = BreakSeconds * 0.8f;
            Sfx.Play(Sfx.Id.Wrong, 0.6f);
            for (int s = 0; s < PlayerCount; s++)
                banners[s].Show("TOO SLOW!", PlayerStyle.Tone(s, 0.3f), Palette.Cream);
        }

        /// <summary>KID: a tile that still points the wrong way gives a little wobble.</summary>
        void Hint(int s)
        {
            hintAt[s] = clock + HintEvery;
            var b = Boards[s];
            var wrong = new List<int>();
            for (int cell = 0; cell < b.Count; cell++)
                if (b.OnPath(cell) && !b.RightWay(cell)) wrong.Add(cell);
            if (wrong.Count == 0) return;
            var v = tiles[s][wrong[Random.Range(0, wrong.Count)]];
            Shaker.Shake(v.rectTransform, 7f);
            Spring.Pop(v.transform, 3f);
        }

        // ── Bots ────────────────────────────────────────────────────────────────────────
        // A bot turns one wrong tile at a time at a human pace, and now and then fiddles with the wrong
        // one, so a quick human can beat it.
        void BotStep()
        {
            for (int s = 0; s < PlayerCount && !Between && !Done; s++)
            {
                if (levels[s] != SeatLevels.Bot || clock < botAt[s]) continue;
                var b = Boards[s];
                int pick = -1, seen = 0;
                bool fiddle = Random.value < 0.15f;
                for (int cell = 0; cell < b.Count; cell++)
                {
                    bool want = fiddle ? !b.OnPath(cell) : b.OnPath(cell) && !b.RightWay(cell);
                    if (want && Random.Range(0, ++seen) == 0) pick = cell;
                }
                botAt[s] = clock + Random.Range(0.45f, 0.85f);
                if (pick >= 0) TurnTile(s, pick);
            }
        }

        void Refresh()
        {
            int secs = Mathf.Max(0, Mathf.CeilToInt(LayoutLeft));
            bool newSecs = secs != shownSecs;
            shownSecs = secs;
            for (int i = 0; i < PlayerCount; i++)
            {
                headers[i].SetScore(Scores[i]);
                if (newSecs) headers[i].SetTimer(secs.ToString(), Begun && !Between && secs <= 10);
                if (!Done) headers[i].SetToGo(Target - Scores[i] == 1 ? 1 : 0);
            }
            if (newSecs && Begun && !Between && secs <= 5 && secs > 0) Sfx.Play(Sfx.Id.Tick, 0.8f, 1.2f, 0f);
        }

        void PlaySplash(int s)
        {
            var end = ends[s].rectTransform;
            var r = end.rect;
            var b = Boards[s];
            // The bucket sits under the last column.
            var local = new Vector2(r.xMax - r.width / b.Cols * 0.5f, r.yMin + r.height * BucketRows * 0.6f / (b.Rows + TapRows + BucketRows));
            var world = end.TransformPoint(local);
            Sfx.Play(Sfx.Id.Pop, 0.9f, 0.8f);
            Sfx.Play(Sfx.Id.Golden, 0.5f, 1.2f);
            Haptics.Play(Haptics.Kind.Heavy);
            if (Fx.Layer == null) return;
            Fx.Layer.Burst(world, 16, Splash, UIParticles.Kind.Circle, 520, 18, 0.6f, 1200, UpOf(s), 120);
            Fx.Layer.Burst(world, 10, Fx.GoldSparks, UIParticles.Kind.Star, 640, 22, 0.7f, 0, UpOf(s));
        }

        /// <summary>The tap above the top-left tile and the bucket under the bottom-right one.</summary>
        void PaintEnds(Painter p, Rect r, int seat)
        {
            var b = Boards[seat];
            if (b == null) return;
            float cw = r.width / b.Cols, ch = r.height / (b.Rows + TapRows + BucketRows);
            float pipeW = cw * (levels[seat] == SeatLevels.Kid ? 0.36f : 0.26f);
            var steel = Palette.Paper;
            var shade = Palette.Hex(0xC9D6E8);
            // Tap: a stub pipe down into the first tile, a spout block, and a gold wheel handle.
            float tx = r.xMin + cw * 0.5f, top = r.yMax, gridTop = r.yMax - ch * TapRows;
            p.Rect(new Rect(tx - pipeW * 0.5f, gridTop - 2, pipeW, ch * TapRows * 0.6f), steel);
            var spout = new Rect(tx - cw * 0.3f, top - ch * TapRows * 0.62f, cw * 0.6f, ch * TapRows * 0.42f);
            p.RoundedRect(spout, spout.height * 0.4f, steel);
            p.RoundedRect(new Rect(spout.x, spout.y, spout.width, spout.height * 0.3f), spout.height * 0.15f, shade);
            var wheel = new Vector2(spout.xMax + cw * 0.08f, spout.center.y + spout.height * 0.15f);
            p.Circle(wheel, ch * TapRows * 0.2f, Palette.Gold);
            p.Circle(wheel, ch * TapRows * 0.08f, Palette.Darken(Palette.Gold, 0.3f));

            // Bucket: a stub out of the last tile, then a cream pail that fills with water on a win.
            float bx = r.xMax - cw * 0.5f, gridBottom = r.yMin + ch * BucketRows;
            p.Rect(new Rect(bx - pipeW * 0.5f, gridBottom - ch * BucketRows * 0.3f, pipeW, ch * BucketRows * 0.3f + 2), steel);
            float rimY = gridBottom - ch * BucketRows * 0.3f, baseY = r.yMin + ch * 0.04f;
            float wTop = cw * 0.38f, wBase = cw * 0.28f;
            p.Polygon(new[]
            {
                new Vector2(bx - wBase, baseY), new Vector2(bx + wBase, baseY),
                new Vector2(bx + wTop, rimY), new Vector2(bx - wTop, rimY),
            }, steel);
            float fill = bucketFill[seat];
            if (fill > 0)
            {
                float h = (rimY - baseY) * 0.82f * fill, inset = cw * 0.05f;
                float wAt = Mathf.Lerp(wBase, wTop, h / (rimY - baseY)) - inset;
                p.Polygon(new[]
                {
                    new Vector2(bx - wBase + inset, baseY + inset), new Vector2(bx + wBase - inset, baseY + inset),
                    new Vector2(bx + wAt, baseY + inset + h), new Vector2(bx - wAt, baseY + inset + h),
                }, WaterCol);
            }
            p.RoundedRect(new Rect(bx - wTop - cw * 0.04f, rimY - ch * 0.05f, (wTop + cw * 0.04f) * 2, ch * 0.1f), ch * 0.05f, shade);
        }

        // ── Results ─────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (turns == null || seat < 0 || seat >= turns.Length) return null;
            string who = levels[seat] == SeatLevels.Bot ? "Bot · " : "";
            if (joins[seat] == 0) return $"{who}{turns[seat]} turns · no joins";
            return $"{who}{joins[seat]} joined · best {fastest[seat]:0.0}s";
        }

        /// <summary>QUICK TWIST (fastest single join) and BUSY HANDS (most turns), to different seats.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (turns == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int quick = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (fastest[s] > 0 && (quick < 0 || fastest[s] < fastest[quick])) quick = s;
                if (quick >= 0) list.Add((quick, "QUICK TWIST"));
                int busy = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (s != quick && turns[s] > 0 && (busy < 0 || turns[s] > turns[busy])) busy = s;
                if (busy >= 0) list.Add((busy, "BUSY HANDS"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        // ── Card and help pictures ──────────────────────────────────────────────────────

        /// <summary>The game card: a tap, a bendy pipe full of water and a bucket.</summary>
        public static void Card(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            float w = s * 0.11f;
            var dark = Palette.A(Palette.Ink, 0.25f);
            // Four tiles behind.
            for (int k = 0; k < 4; k++)
            {
                var at = P(k % 2 == 0 ? -0.19f : 0.19f, k < 2 ? 0.14f : -0.24f);
                p.RoundedRect(new Rect(at.x - s * 0.17f, at.y - s * 0.17f, s * 0.34f, s * 0.34f), s * 0.06f, Palette.A(Palette.Cream, 0.3f));
            }
            // The pipe: down from the tap, across, and down into the bucket.
            var path = new List<Vector2> { P(-0.19f, 0.42f) };
            path.AddRange(Painter.EllipsePoints(P(0f, 0.05f), s * 0.19f, s * 0.19f, Mathf.PI, Mathf.PI * 1.5f, 8));   // down, then right
            path.AddRange(Painter.EllipsePoints(P(0f, -0.33f), s * 0.19f, s * 0.19f, Mathf.PI * 0.5f, 0f, 8));       // right, then down
            path.Add(P(0.19f, -0.38f));
            p.Polyline(path, w * 1.5f, dark);
            p.Polyline(path, w, WaterCol);
            // Tap and bucket.
            p.RoundedRect(new Rect(c.x - s * 0.3f, c.y + s * 0.38f, s * 0.22f, s * 0.1f), s * 0.04f, Palette.Cream);
            p.Circle(P(-0.06f, 0.43f), s * 0.045f, Palette.Gold);
            p.Polygon(new[] { P(0.1f, -0.48f), P(0.28f, -0.48f), P(0.31f, -0.34f), P(0.07f, -0.34f) }, Palette.Cream);
            p.Polygon(new[] { P(0.12f, -0.46f), P(0.26f, -0.46f), P(0.28f, -0.38f), P(0.1f, -0.38f) }, WaterCol);
        }

        /// <summary>Help row: one elbow tile with a turn arrow.</summary>
        public static void TurnIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height) * 0.74f;
            var tile = new Rect(r.center.x - s / 2, r.center.y - s / 2, s, s);
            p.RoundedRect(tile, s * 0.18f, Palette.A(Palette.Teal, 0.35f));
            PipeTileView.PaintPipe(p, tile, PipeBoard.Elbow, s * 0.26f, Palette.Darken(Palette.Teal, 0.5f));
            var arc = Painter.EllipsePoints(tile.center, s * 0.62f, s * 0.62f, Mathf.PI * 0.95f, Mathf.PI * 0.55f, 10);
            p.Polyline(arc, s * 0.07f, Palette.Ink);
            var tip = arc[arc.Count - 1];
            p.Polygon(new[] { tip + new Vector2(-s * 0.1f, s * 0.05f), tip + new Vector2(s * 0.12f, s * 0.0f), tip + new Vector2(-s * 0.06f, -s * 0.12f) }, Palette.Ink);
        }

        /// <summary>Help row: a bucket full of water.</summary>
        public static void BucketIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            p.Polygon(new[] { P(-0.24f, -0.3f), P(0.24f, -0.3f), P(0.32f, 0.22f), P(-0.32f, 0.22f) }, Palette.Hex(0xC9D6E8));
            p.Polygon(new[] { P(-0.2f, -0.26f), P(0.2f, -0.26f), P(0.26f, 0.12f), P(-0.26f, 0.12f) }, WaterCol);
            p.RoundedRect(new Rect(c.x - s * 0.36f, c.y + s * 0.18f, s * 0.72f, s * 0.09f), s * 0.04f, Palette.Ink);
            p.Circle(P(0.3f, 0.36f), s * 0.05f, WaterCol);
            p.Circle(P(-0.26f, 0.4f), s * 0.035f, WaterCol);
        }
    }

    /// <summary>
    /// One Pipe Twist tile: a soft square in a lighter tone with its pipe in a darker one (and water
    /// once it flows). The pipe is drawn unturned; the tile's own rotation shows its turns, and it
    /// eases round a quarter turn at a time.
    /// </summary>
    public class PipeTileView : ShapeGraphic
    {
        public int Shape = PipeBoard.Straight;
        public Color Back, Pipe, WaterCol;
        /// <summary>Pipe width as a fraction of the tile.</summary>
        public float Width = 0.26f;
        public bool Water;
        int spins;
        float angle;

        protected override void Awake() { base.Awake(); Paint = Draw; }

        /// <summary>Jump straight to <paramref name="turns"/> quarter turns (a new layout).</summary>
        public void SetTurns(int turns)
        {
            spins = turns;
            angle = -90f * turns;
            rectTransform.localEulerAngles = new Vector3(0, 0, angle);
            Redraw();
        }

        /// <summary>One more quarter turn clockwise (eased).</summary>
        public void Spin() => spins++;

        void Update()
        {
            float target = -90f * spins;
            if (Mathf.Approximately(angle, target)) return;
            angle = Mathf.MoveTowards(angle, target, Time.unscaledDeltaTime * 900f);
            rectTransform.localEulerAngles = new Vector3(0, 0, angle);
        }

        void Draw(Painter p, Rect r)
        {
            float gap = Mathf.Max(2f, r.width * 0.035f);
            var face = new Rect(r.x + gap, r.y + gap, r.width - gap * 2, r.height - gap * 2);
            p.RoundedRect(face, r.width * 0.16f, Back);
            float w = r.width * Width;
            PaintPipe(p, r, Shape, w, Pipe);
            if (Water) PaintPipe(p, r, Shape, w * 0.55f, WaterCol);
        }

        static readonly List<Vector2> arcBuf = new List<Vector2>(16);

        /// <summary>A pipe piece, unturned, reaching the middle of each open side of <paramref name="r"/>.
        /// An elbow is a quarter circle round its corner; anything else is spokes from the centre.</summary>
        public static void PaintPipe(Painter p, Rect r, int shape, float width, Color col)
        {
            var c = r.center;
            float h = r.width * 0.5f;
            if (shape == PipeBoard.Elbow)
            {
                // N + E: a quarter circle centred on the top-right corner.
                var corner = new Vector2(r.xMax, r.yMax);
                Painter.EllipsePoints(arcBuf, corner, h, h, Mathf.PI, Mathf.PI * 1.5f, 12);
                // Segments with round joints inside only: the two ends stay square on the tile edges,
                // so they meet the next tile's pipe cleanly and never poke into a neighbour.
                for (int k = 0; k + 1 < arcBuf.Count; k++)
                {
                    p.Line(arcBuf[k], arcBuf[k + 1], width, col);
                    if (k > 0) p.Circle(arcBuf[k], width / 2, col);
                }
                return;
            }
            if ((shape & PipeBoard.N) != 0) p.Rect(new Rect(c.x - width / 2, c.y, width, h), col);
            if ((shape & PipeBoard.S) != 0) p.Rect(new Rect(c.x - width / 2, r.yMin, width, h), col);
            if ((shape & PipeBoard.E) != 0) p.Rect(new Rect(c.x, c.y - width / 2, h, width), col);
            if ((shape & PipeBoard.W) != 0) p.Rect(new Rect(r.xMin, c.y - width / 2, h, width), col);
            p.Circle(c, width * (shape == PipeBoard.Tee ? 0.75f : 0.5f), col);
        }
    }
}
