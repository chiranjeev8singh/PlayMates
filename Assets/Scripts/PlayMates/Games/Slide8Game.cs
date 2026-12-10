using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Slide 8 for 1–4 players.
    ///
    /// Each zone has a sliding picture puzzle of that seat's own scene (their colour, their emblem,
    /// a hard-hat mole and a sun). Tap a tile in the gap's row or column and the tiles between slide
    /// into the gap. The first to rebuild their picture wins it (+1), then everyone gets a new scramble.
    /// First to <see cref="Target"/> wins. When <see cref="PuzzleSeconds"/> run out, whoever has the most
    /// of their picture in place takes the point (a tie scores nothing).
    ///
    /// The pictures differ but the scramble doesn't: every seat at the same level gets the same tile
    /// scramble (one seed per puzzle and level), so it takes the same moves to solve. Seat levels:
    /// KID 2×3 with a 6-slide scramble and faint numbers; NORMAL 3×3, 20 slides, faint numbers;
    /// PRO 3×3, 40 slides, no numbers. A BOT seat plays a NORMAL board.
    /// Solo is a time attack: solve <see cref="Target"/> pictures as fast as you can.
    /// </summary>
    public class Slide8Game : MiniGame
    {
        public const int Target = 3;
        public const float PuzzleSeconds = 60f;
        const int MaxPuzzles = 5;          // backstop: after this many pictures the best score wins
        const float BreakSeconds = 2.1f;

        // ── Game state (plain fields, so a Wi-Fi host could sync it later) ───────────────────
        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        public override int ScoreTarget => Target;
        /// <summary>Each seat's own copy of the current scramble.</summary>
        public SlideBoard[] Boards { get; private set; }
        /// <summary>The match's seed: with the puzzle number and a seat's level it rebuilds any board.</summary>
        public int MatchSeed;
        /// <summary>Pictures dealt so far (the current one included).</summary>
        public int PuzzleNo { get; private set; }
        public float PuzzleLeft { get; private set; }
        /// <summary>True between pictures.</summary>
        public bool Between { get; private set; }
        float breakLeft, clock, puzzleStart, finishSeconds = -1;
        int[] levels;
        int[] moves, solves, solveMoves, puzzleMoves;
        float[] fastest;
        float[] botAt;
        int[] botStep;
        bool anyBot;

        // ── Views ─────────────────────────────────────────────────────────────────────────
        ZoneHeader[] headers;
        RectTransform[] boardRTs;
        SlideTileView[][] tiles;   // [seat][tile id]; the gap's tile only shows once solved
        ZoneBanner[] banners;
        RoundedBox[] scrims;
        int shownSecs = -1;

        public override bool BestIsTime => true;
        public override float RoundSeconds => finishSeconds;
        public override string BestKeySuffix =>
            PlayerCount == 1 && levels != null && levels[0] != SeatLevels.Normal ? "." + SeatLevels.Tag(levels[0]).ToLowerInvariant() : "";

        /// <summary>Board size and scramble length for a seat level.</summary>
        public static (int cols, int rows, int slides) Size(int level) =>
            level == SeatLevels.Kid ? (2, 3, 6) : level == SeatLevels.Pro ? (3, 3, 40) : (3, 3, 20);

        int BoardLevel(int seat) => levels[seat] == SeatLevels.Bot ? SeatLevels.Normal : levels[seat];

        /// <summary>The seed of puzzle <paramref name="puzzle"/> for <paramref name="level"/>: the same for every seat at that level.</summary>
        public static int PuzzleSeed(int matchSeed, int puzzle, int level) => unchecked(matchSeed * 6151 + puzzle * 92821 + level * 17);

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                Scores = new int[n];
                levels = new int[n];
                for (int s = 0; s < n; s++) levels[s] = SeatLevels.Get(s, n);
                moves = new int[n]; solves = new int[n]; solveMoves = new int[n]; puzzleMoves = new int[n];
                fastest = new float[n];
                botAt = new float[n];
                botStep = new int[n];
                for (int s = 0; s < n; s++) if (levels[s] == SeatLevels.Bot) anyBot = true;
                Boards = new SlideBoard[n];
                Huds = headers = new ZoneHeader[n];
                boardRTs = new RectTransform[n];
                tiles = new SlideTileView[n][];
                banners = new ZoneBanner[n];
                scrims = new RoundedBox[n];
                MatchSeed = Random.Range(1, int.MaxValue);
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: true, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);

            var (cols, rows, _) = Size(BoardLevel(i));
            var area = UI.Rect("BoardArea", zone).Stretch(Compact ? 16 : 28, headerH + 8, Compact ? 16 : 28, SoloLayout ? 110 : 52);
            var boardRT = UI.Rect("Board", area);
            var fitter = boardRT.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = (float)cols / rows;
            boardRTs[i] = boardRT;

            // The tray the tiles slide in: a darker tone, so the gap reads as a hole.
            UI.Box(boardRT, PlayerStyle.Tone(i, 0.3f), Compact ? 14 : 20, "Tray").rectTransform.Stretch(-6, -6, -6, -6);

            int level = BoardLevel(i);
            bool numbers = level != SeatLevels.Pro;
            float gap = Compact ? 2.5f : 3.5f;
            int seat = i;
            var views = new SlideTileView[cols * rows];
            for (int id = 0; id < views.Length; id++)
            {
                var rt = UI.Rect($"Tile{id}", boardRT);
                var v = rt.gameObject.AddComponent<SlideTileView>();
                v.Build(id, cols, rows, gap, (p, r) => PaintPicture(p, r, seat), numbers ? (id + 1).ToString() : null,
                    Palette.A(PlayerStyle.Tone(i, 0.55f), level == SeatLevels.Kid ? 0.55f : 0.4f), Compact ? 24 : 32);
                views[id] = v;
            }
            tiles[i] = views;

            scrims[i] = ZoneBanner.Scrim(this, zone, i);
            banners[i] = new ZoneBanner(zone, Compact, new Vector2(0.5f, 1f), new Vector2(0, -(SoloLayout ? 120 : 64)), -4f);
        }

        protected override void OnStart()
        {
            DealPuzzle();
            Refresh();
        }

        /// <summary>The next scramble for everyone: one seed per level, so equal seats get equal scrambles.</summary>
        void DealPuzzle()
        {
            PuzzleNo++;
            PuzzleLeft = PuzzleSeconds;
            puzzleStart = clock;
            Between = false;
            var made = new Dictionary<int, SlideBoard>();
            for (int s = 0; s < PlayerCount; s++)
            {
                int level = BoardLevel(s);
                if (!made.TryGetValue(level, out var master))
                {
                    var (cols, rows, slides) = Size(level);
                    master = SlideBoard.Scrambled(PuzzleSeed(MatchSeed, PuzzleNo, level), cols, rows, slides);
                    made[level] = master;
                }
                Boards[s] = master.Clone();
                puzzleMoves[s] = 0;
                botStep[s] = Boards[s].ScramblePath.Length - 2;   // a bot undoes the scramble, last slide first
                botAt[s] = clock + Random.Range(1.4f, 2f);
                scrims[s].gameObject.SetActive(false);
                banners[s].Hide();
                PlaceAll(s, true);
            }
        }

        /// <summary>Put every tile of a seat's board where the board says (snapping, or sliding there).</summary>
        void PlaceAll(int s, bool snap)
        {
            var b = Boards[s];
            for (int cell = 0; cell < b.Count; cell++)
            {
                int id = b.Cells[cell];
                var v = tiles[s][id];
                v.MoveTo(cell, snap);
                v.SetInPlace(id == cell && id != b.GapId);
                if (id == b.GapId) v.SetVisible(false);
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
                    if (PuzzleNo >= MaxPuzzles) { Finish(Scores); return; }
                    DealPuzzle();
                    Sfx.Play(Sfx.Id.Whoosh, 0.6f, 1.2f);
                }
                Refresh();
                return;
            }
            PuzzleLeft -= dt;
            if (anyBot) BotStep();
            if (Between || Done) return;
            if (PuzzleLeft <= 0) TimeUp();
            Refresh();
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (Between || levels[player] == SeatLevels.Bot) return;
            int cell = CellAt(player, screenPos);
            if (cell >= 0) TapCell(player, cell);
        }

        /// <summary>The cell under a screen point on a seat's board, or -1 (the board's own space, so
        /// the 180° zones need nothing special).</summary>
        int CellAt(int player, Vector2 screenPos)
        {
            var rt = boardRTs[player];
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out var local)) return -1;
            var r = rt.rect;
            if (r.width <= 0 || r.height <= 0) return -1;
            var b = Boards[player];
            int c = Mathf.FloorToInt((local.x - r.xMin) / r.width * b.Cols);
            int row = b.Rows - 1 - Mathf.FloorToInt((local.y - r.yMin) / r.height * b.Rows);
            if (c < 0 || c >= b.Cols || row < 0 || row >= b.Rows) return -1;
            return row * b.Cols + c;
        }

        /// <summary>A tap on <paramref name="cell"/> of <paramref name="player"/>'s board. Public for tests.</summary>
        public void TapCell(int player, int cell)
        {
            if (Done || Between) return;
            var b = Boards[player];
            var slid = b.Tap(cell);
            if (slid.Count == 0)
            {
                // Not in line with the gap: a little nudge so the tap isn't ignored silently.
                if (cell >= 0 && cell < b.Count && cell != b.GapCell) Spring.Squash(tiles[player][b.Cells[cell]].transform, 2f);
                return;
            }
            moves[player] += slid.Count;
            puzzleMoves[player] += slid.Count;
            foreach (var (tile, _, to) in slid)
            {
                var v = tiles[player][tile];
                v.MoveTo(to, false);
                v.SetInPlace(tile == to);
            }
            tiles[player][b.GapId].MoveTo(b.GapCell, true);
            Sfx.Play(Sfx.Id.Tap, PlayerCount > 1 ? 0.55f : 0.8f, 0.8f + 0.08f * slid.Count);
            if (PlayerCount == 1) Haptics.Play(Haptics.Kind.Light);
            if (b.Solved) Solved(player);
        }

        /// <summary>First to rebuild the picture: +1, the last piece drops in, stars, everyone else freezes.</summary>
        void Solved(int player)
        {
            Scores[player]++;
            solves[player]++;
            solveMoves[player] = solveMoves[player] == 0 ? puzzleMoves[player] : Mathf.Min(solveMoves[player], puzzleMoves[player]);
            float took = clock - puzzleStart;
            if (fastest[player] <= 0 || took < fastest[player]) fastest[player] = took;
            Between = true;
            breakLeft = BreakSeconds;
            var b = Boards[player];
            var last = tiles[player][b.GapId];
            last.MoveTo(b.GapCell, true);
            last.SetVisible(true);
            Spring.Pop(last.transform, 8f);
            Spring.Pop(boardRTs[player], 2.5f);
            headers[player].SetScore(Scores[player]);
            Sfx.Play(Sfx.Id.Correct, 1f, 1f, 0f);
            Sfx.Play(Sfx.Id.Golden, 0.6f);
            Haptics.Play(Haptics.Kind.Medium);
            banners[player].Show("SOLVED!", Palette.Cream, PlayerStyle.Color(player));
            Burst(player, boardRTs[player], 22, Fx.GoldSparks, UIParticles.Kind.Star, 820, 26, 0.8f, 600);
            var zone = Zones[player];
            Fx.FloatText(this, zone, (Vector2)zone.InverseTransformPoint(boardRTs[player].position), "+1", Palette.Gold, Compact ? 58 : 76, 70f);
            if (Scores[player] >= Target)
            {
                finishSeconds = clock;
                Refresh();
                Finish(Scores);
                return;
            }
            for (int s = 0; s < PlayerCount; s++)
                if (s != player) scrims[s].gameObject.SetActive(true);
        }

        /// <summary>Out of time: the most of the picture in place (as a share of its tiles) takes the point.</summary>
        void TimeUp()
        {
            Between = true;
            breakLeft = BreakSeconds;
            int best = -1;
            float bestShare = 0;
            bool tie = false;
            for (int s = 0; s < PlayerCount; s++)
            {
                float share = (float)Boards[s].InPlace / (Boards[s].Count - 1);
                if (share > bestShare + 0.001f) { best = s; bestShare = share; tie = false; }
                else if (best >= 0 && Mathf.Abs(share - bestShare) <= 0.001f) tie = true;
            }
            Sfx.Play(Sfx.Id.Beep, 0.8f, 0.8f, 0f);
            if (PlayerCount == 1 || best < 0 || tie)
            {
                for (int s = 0; s < PlayerCount; s++) banners[s].Show("TIME!", PlayerStyle.Tone(s, 0.3f), Palette.Cream);
                return;
            }
            Scores[best]++;
            headers[best].SetScore(Scores[best]);
            Sfx.Play(Sfx.Id.Correct, 0.8f);
            for (int s = 0; s < PlayerCount; s++)
            {
                if (s == best) banners[s].Show("MOST IN PLACE!", Palette.Cream, PlayerStyle.Color(s));
                else { banners[s].Show("TIME!", PlayerStyle.Tone(s, 0.3f), Palette.Cream); scrims[s].gameObject.SetActive(true); }
            }
            if (Scores[best] >= Target) Finish(Scores);
        }

        // ── Bots ────────────────────────────────────────────────────────────────────────
        // A bot remembers how its picture was scrambled and slides it back, a tile at a time, at a
        // human pace with the odd pause to "think".
        void BotStep()
        {
            for (int s = 0; s < PlayerCount && !Between && !Done; s++)
            {
                if (levels[s] != SeatLevels.Bot || clock < botAt[s]) continue;
                var b = Boards[s];
                botAt[s] = clock + Random.Range(0.6f, 1.05f) + (Random.value < 0.12f ? 1.4f : 0f);
                if (botStep[s] < 0) continue;
                TapCell(s, b.ScramblePath[botStep[s]--]);
            }
        }

        void Refresh()
        {
            int secs = Mathf.Max(0, Mathf.CeilToInt(PuzzleLeft));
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

        // ── The picture ─────────────────────────────────────────────────────────────────

        /// <summary>
        /// A seat's scene, filling <paramref name="r"/>: diagonal stripes in tones of the seat colour, a
        /// sun, a big seat emblem with the seat's hard-hat mole in front of it, a grassy hill and a few
        /// bubbles. Every part of it looks different, so each tile can be told apart.
        /// </summary>
        public static void PaintPicture(Painter p, Rect r, int seat)
        {
            var col = PlayerStyle.Color(seat);
            float s = Mathf.Min(r.width, r.height);
            p.Rect(r, Palette.Lighten(col, 0.16f));
            // Diagonal stripes (drawn a little past the edges; each tile clips its own piece).
            var stripe = Palette.Lighten(col, 0.3f);
            float step = s * 0.22f;
            for (float x = r.xMin - r.height; x < r.xMax; x += step * 2)
                p.Polygon(new[]
                {
                    new Vector2(x, r.yMin), new Vector2(x + step, r.yMin),
                    new Vector2(x + step + r.height, r.yMax), new Vector2(x + r.height, r.yMax),
                }, stripe);
            // Sun, top-left.
            var sun = new Vector2(r.xMin + r.width * 0.2f, r.yMax - r.height * 0.16f);
            p.Circle(sun, s * 0.17f, Palette.A(Palette.Gold, 0.35f));
            p.Circle(sun, s * 0.12f, Palette.Gold);
            // Bubbles, top-right.
            p.Circle(new Vector2(r.xMax - r.width * 0.2f, r.yMax - r.height * 0.14f), s * 0.06f, Palette.A(Palette.Cream, 0.8f));
            p.Circle(new Vector2(r.xMax - r.width * 0.1f, r.yMax - r.height * 0.27f), s * 0.035f, Palette.A(Palette.Cream, 0.7f));
            p.Circle(new Vector2(r.xMax - r.width * 0.3f, r.yMax - r.height * 0.3f), s * 0.025f, Palette.A(Palette.Cream, 0.6f));
            // A hill along the bottom, with a couple of flowers.
            var hill = Palette.Darken(col, 0.3f);
            p.Ellipse(new Vector2(r.center.x, r.yMin - r.height * 0.02f), r.width * 0.75f, r.height * 0.2f, hill);
            for (int k = 0; k < 3; k++)
            {
                var f = new Vector2(r.xMin + r.width * (0.12f + 0.38f * k), r.yMin + r.height * (k == 1 ? 0.05f : 0.09f));
                p.Star(f, s * 0.045f, s * 0.022f, Palette.Cream, 5);
                p.Circle(f, s * 0.016f, Palette.Gold);
            }
            // The seat's emblem, big, behind the mole, and the mole in the seat's hard hat.
            var mid = new Vector2(r.center.x, r.center.y - r.height * 0.02f);
            Icons.Emblem(p, mid, s * 0.36f, seat, Palette.Lighten(col, 0.5f));
            Icons.PaintCritterRound(p, mid, s * 0.24f, Icons.Critter.Mole, false, 0f, col);
        }

        // ── Results ─────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (moves == null || seat < 0 || seat >= moves.Length) return null;
            string who = levels[seat] == SeatLevels.Bot ? "Bot · " : "";
            if (solves[seat] == 0) return $"{who}{moves[seat]} slides · none solved";
            return $"{who}{solves[seat]} solved · best {fastest[seat]:0.0}s";
        }

        /// <summary>SPEEDY (fastest solve) and SMOOTH MOVES (fewest slides in a solve), to different seats.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (moves == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int quick = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (fastest[s] > 0 && (quick < 0 || fastest[s] < fastest[quick])) quick = s;
                if (quick >= 0) list.Add((quick, "SPEEDY"));
                int smooth = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (s != quick && solveMoves[s] > 0 && (smooth < 0 || solveMoves[s] < solveMoves[smooth])) smooth = s;
                if (smooth >= 0) list.Add((smooth, "SMOOTH MOVES"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        // ── Card and help pictures ──────────────────────────────────────────────────────

        /// <summary>The game card: a 3×3 tray with one gap and a tile sliding into it.</summary>
        public static void Card(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height) * 0.86f;
            var tray = new Rect(r.center.x - s / 2, r.center.y - s / 2, s, s);
            p.RoundedRect(tray, s * 0.1f, Palette.A(Palette.Ink, 0.22f));
            float cell = (s - s * 0.08f) / 3f, pad = s * 0.04f;
            for (int k = 0; k < 9; k++)
            {
                if (k == 4) continue;   // the gap
                int c = k % 3, row = k / 3;
                var t = new Rect(tray.x + pad + c * cell + 2, tray.yMax - pad - (row + 1) * cell + 2, cell - 4, cell - 4);
                bool moving = k == 5;
                if (moving) t.x -= cell * 0.35f;
                p.RoundedRect(t, cell * 0.16f, moving ? Palette.Gold : Palette.A(Palette.Cream, 0.85f));
                if (k == 0) p.Circle(t.center, cell * 0.22f, Palette.Gold);
            }
            // A little arrow on the sliding tile.
            var a = new Vector2(tray.x + pad + 2 * cell + cell * 0.15f, tray.center.y);
            p.Line(a + new Vector2(cell * 0.12f, 0), a - new Vector2(cell * 0.18f, 0), cell * 0.1f, Palette.Ink);
            p.Polygon(new[] { a - new Vector2(cell * 0.3f, 0), a + new Vector2(-cell * 0.12f, cell * 0.14f), a + new Vector2(-cell * 0.12f, -cell * 0.14f) }, Palette.Ink);
        }

        /// <summary>Help row: a corner of the seat picture (the mole in a hard hat).</summary>
        public static void PictureIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height) * 0.86f;
            var pic = new Rect(r.center.x - s / 2, r.center.y - s / 2, s, s);
            p.RoundedRect(pic, s * 0.16f, Palette.Lighten(PlayerStyle.Color(0), 0.16f));
            p.Circle(new Vector2(pic.xMin + s * 0.24f, pic.yMax - s * 0.22f), s * 0.11f, Palette.Gold);
            Icons.PaintCritterRound(p, pic.center - new Vector2(0, s * 0.04f), s * 0.32f, Icons.Critter.Mole, false, 0f, PlayerStyle.Color(0));
        }
    }

    /// <summary>
    /// One Slide 8 tile: a window onto the seat's whole picture, clipped to the tile, so the tiles
    /// together make the picture when they are home. It slides between cells, glows faintly when it
    /// is home, and can show its number in a corner as a helper.
    /// </summary>
    public class SlideTileView : MonoBehaviour
    {
        RectTransform rt;
        int cols, rows;
        Vector2 fromMin, toMin;   // anchor min of where it's sliding from / to
        float t = 1f;
        const float SlideSpeed = 9f;   // cells per second (cosmetic: the board itself has already moved)
        RoundedBox glow;
        bool visible = true;

        public void Build(int id, int cols, int rows, float gap, System.Action<Painter, Rect> paint, string number, Color numberCol, float numberSize)
        {
            this.cols = cols;
            this.rows = rows;
            rt = (RectTransform)transform;
            int hc = id % cols, hr = id / cols;
            var clip = UI.Rect("Clip", rt).Stretch(gap, gap, gap, gap);
            UI.ClipChildren(clip);
            // The whole picture, placed so this tile's home piece shows through the clip. Anchors are in
            // tile widths; the offsets make up for the clip's inset.
            var pic = UI.Rect("Picture", clip);
            var kMin = new Vector2(-hc, -(rows - 1 - hr));
            var kMax = new Vector2(cols - hc, hr + 1);
            pic.anchorMin = kMin;
            pic.anchorMax = kMax;
            pic.offsetMin = gap * (2 * kMin - Vector2.one);
            pic.offsetMax = gap * (2 * kMax - Vector2.one);
            var g = pic.gameObject.AddComponent<ShapeGraphic>();
            g.raycastTarget = false;
            g.Paint = paint;
            glow = UI.Box(clip, Palette.A(Palette.Cream, 0.16f), 0, "Home");
            glow.gameObject.SetActive(false);
            if (number != null)
            {
                var label = UI.Text(clip, number, numberSize, numberCol, TextLook.Plain, "Number");
                label.alignment = TextAlignmentOptions.TopLeft;
                label.rectTransform.Stretch(numberSize * 0.3f, 0, 0, numberSize * 0.1f);
            }
        }

        static Vector2 CellMin(int cell, int cols, int rows) =>
            new Vector2((float)(cell % cols) / cols, (float)(rows - 1 - cell / cols) / rows);

        /// <summary>Head for <paramref name="cell"/>: jump there, or slide.</summary>
        public void MoveTo(int cell, bool snap)
        {
            var target = CellMin(cell, cols, rows);
            if (snap || !visible)
            {
                fromMin = toMin = target;
                t = 1f;
                Place(target);
                return;
            }
            fromMin = CurrentMin;
            toMin = target;
            t = 0f;
        }

        Vector2 CurrentMin => rt.anchorMin;

        void Place(Vector2 min)
        {
            rt.anchorMin = min;
            rt.anchorMax = min + new Vector2(1f / cols, 1f / rows);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        public void SetInPlace(bool home) => glow.gameObject.SetActive(home);

        public void SetVisible(bool on)
        {
            visible = on;
            gameObject.SetActive(on);
        }

        void Update()
        {
            if (t >= 1f) return;
            float dist = Mathf.Max(0.0001f, Vector2.Distance(Vector2.Scale(fromMin, new Vector2(cols, rows)), Vector2.Scale(toMin, new Vector2(cols, rows))));
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime * SlideSpeed / dist);
            Place(Vector2.LerpUnclamped(fromMin, toMin, Ease.OutCubic(t)));
            if (t >= 1f) Spring.Squash(transform, 1.5f);   // a small squash as it stops
        }
    }
}
