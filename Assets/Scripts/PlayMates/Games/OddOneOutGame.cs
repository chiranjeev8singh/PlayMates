using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Odd One Out for 1–4 players.
    ///
    /// Every zone shows a grid of hard-hat moles that all look the same, except ONE: its hat is a
    /// different shade, its hat sits crooked, or it is missing an ear. The first correct tap scores +1
    /// and ends the board for everybody; a new board comes 0.8 s later. A wrong tap freezes only that
    /// zone for a moment (no points lost). Boards grow (2x2 → 3x3 → 3x4 → 4x4 …) and the difference
    /// gets subtler every two boards; a board nobody solves in 8 s eases the next one. First to 10.
    /// Each zone gets its own layout (the odd mole is somewhere else), so nobody can copy a neighbour.
    /// KID seats get small grids and obvious differences; PRO seats get big grids and shade only.
    /// Solo: 10 boards against a 6 s clock each, the score is how many you solved.
    /// </summary>
    public class OddOneOutGame : MiniGame
    {
        public const int Target = 10;
        public const int SoloBoards = 10;
        const float BoardSeconds = 8f, SoloBoardSeconds = 6f, KidSoloBoardSeconds = 8f;
        const float NextGap = 0.8f;
        const float PlaySeconds = 90f;   // backstop: the highest score wins if nobody gets to 10

        /// <summary>What makes the odd mole different.</summary>
        public enum Odd { Shade, Tilt, Ear }

        /// <summary>One zone's board, in plain fields (so a host could send it to another phone later).</summary>
        public struct Board
        {
            public int Cols, Rows;
            /// <summary>The cell (row by row from the top-left) holding the odd mole, or -1 for none.</summary>
            public int OddIndex;
            public Odd Kind;
            public Color Hat, OddHat;
            /// <summary>Degrees the odd mole's hat is knocked askew (Tilt boards).</summary>
            public float Tilt;
        }

        // (cols, rows), easiest first. A wide zone turns them on their side.
        static readonly Vector2Int[] Grids =
        {
            new Vector2Int(2, 2), new Vector2Int(3, 3), new Vector2Int(3, 4),
            new Vector2Int(4, 4), new Vector2Int(4, 5), new Vector2Int(5, 5),
        };

        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        public override int ScoreTarget => PlayerCount > 1 ? Target : 0;
        public Board[] Boards { get; private set; }
        /// <summary>Boards dealt so far.</summary>
        public int BoardNumber { get; private set; }
        /// <summary>How hard the boards are: up one every two solved boards, down one after a timeout.</summary>
        public int Tier { get; private set; }
        /// <summary>A board is up and can be tapped.</summary>
        public bool Live { get; private set; }
        public float PlayLeft { get; private set; } = PlaySeconds;
        public float BoardLeft { get; private set; }

        bool Solo => PlayerCount == 1;
        int[] levels;
        float clock;          // game time since GO (scaled, so a pause stops it)
        float gapLeft = -1;   // counting down to the next board
        float boardStart;
        int solvedInTier;
        int shownSecs = -1;
        float[] frozenUntil, botAt;
        bool[] revealed;      // the odd mole is ringed (the board was solved or ran out)
        // Round stats: boards found, wrong taps, quickest find.
        int[] finds, wrongs;
        float[] fastest;

        ZoneHeader[] headers;
        ShapeGraphic[] grids;
        RectTransform[] gridHolders;
        TextMeshProUGUI[] status;
        FreezeCover[] covers;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                Scores = new int[n];
                Boards = new Board[n];
                levels = PuzzleKit.Levels(n);
                frozenUntil = new float[n];
                botAt = new float[n];
                revealed = new bool[n];
                finds = new int[n]; wrongs = new int[n];
                fastest = new float[n];
                for (int s = 0; s < n; s++) { botAt[s] = -1; fastest[s] = -1; }
                Huds = headers = new ZoneHeader[n];
                grids = new ShapeGraphic[n];
                gridHolders = new RectTransform[n];
                status = new TextMeshProUGUI[n];
                covers = new FreezeCover[n];
                HudPips = Solo;   // solo shows the boards played as pips
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: !Solo, emblem: !Solo);
            float headerH = ZoneHeader.Height(Compact);
            var body = UI.Rect("Body", zone).Stretch(16, headerH + 8, 16, Solo ? 100 : 44);

            // A short line on top ("FIND THE ODD ONE!", "P2 GOT IT!"), the grid under it.
            float lineH = Compact ? 40 : 56;
            status[i] = UI.Text(body, "GET READY", Compact ? 26 : 36, Palette.Cream, TextLook.Outline, "Status");
            status[i].rectTransform.TopStrip(lineH);
            status[i].enableAutoSizing = true;
            status[i].fontSizeMin = 18;
            status[i].fontSizeMax = Compact ? 26 : 36;

            var holder = UI.Rect("Grid", body).Stretch(0, 0, 0, lineH + 6);
            gridHolders[i] = holder;
            int seat = i;
            grids[i] = UI.Shape(holder, (p, r) => PaintBoard(seat, p, r), "Moles");
            covers[i] = new FreezeCover(holder, Compact, Compact ? 22 : 30);

            // Until GO every board shows the same moles with no odd one, so there is nothing to spot early.
            Boards[i] = MakeBoard(i, -1, Random.value);
        }

        protected override void OnStart() => RefreshHud();

        protected override void OnBegin() => Deal();

        // ── Boards ───────────────────────────────────────────────────────────────────

        /// <summary>Hat colours that are never a player's zone colour. Gold is too close to P4's marigold,
        /// so it sits out when P4 is playing.</summary>
        List<Color> HatColours()
        {
            var list = new List<Color> { Palette.Purple, Palette.Pink, Palette.Teal };
            if (PlayerCount < 4) list.Add(Palette.Gold);
            return list;
        }

        /// <summary>How subtle the difference is (0 obvious … 1 hardest) for a seat on the current tier.</summary>
        float Subtlety(int seat)
        {
            if (levels[seat] == SeatLevels.Kid) return 0f;
            float s = (Tier + (Difficulty == 2 ? 1 : Difficulty == 0 ? -1 : 0)) / 5f;
            if (levels[seat] == SeatLevels.Pro) s += 0.25f;
            return Mathf.Clamp01(s);
        }

        Vector2Int GridFor(int seat)
        {
            int g = Tier + (Difficulty == 2 ? 1 : 0) + (levels[seat] == SeatLevels.Pro ? 1 : 0);
            int cap = levels[seat] == SeatLevels.Kid ? 1 : levels[seat] == SeatLevels.Pro ? 5 : 3;
            if (Compact) cap = Mathf.Min(cap, levels[seat] == SeatLevels.Pro ? 2 : 1);   // small zones: moles stay big
            var grid = Grids[Mathf.Clamp(g, 0, cap)];
            // A wide zone (two players) lays the long side across.
            var r = gridHolders[seat].rect;
            if (r.width > r.height && grid.y > grid.x) grid = new Vector2Int(grid.y, grid.x);
            return grid;
        }

        /// <summary>A board for <paramref name="seat"/>. <paramref name="roll"/> (0..1) is shared by every seat
        /// this round, so seats on the same level get the same kind of difference and the same hat.</summary>
        Board MakeBoard(int seat, int oddIndex, float roll)
        {
            var grid = GridFor(seat);
            var hats = HatColours();
            var hat = hats[Mathf.Min((int)(roll * hats.Count), hats.Count - 1)];
            // KID: a crooked hat or a very different shade (both easy to see); PRO: shade only, which gets
            // the subtlest; NORMAL: any, with the missing ear now and then. The ear is the hardest to spot,
            // as the hard hat's dome covers most of an ear: only its outer edge peeks out.
            Odd kind;
            int lvl = levels[seat];
            float pick = roll * 13 % 1f;
            if (lvl == SeatLevels.Pro) kind = Odd.Shade;
            else if (lvl == SeatLevels.Kid) kind = pick < 0.5f ? Odd.Tilt : Odd.Shade;
            else kind = pick < 0.4f ? Odd.Shade : pick < 0.8f ? Odd.Tilt : Odd.Ear;
            float subtle = Subtlety(seat);
            // Shade: a lighter or darker hat, closer to the rest as the game goes on.
            float delta = Mathf.Lerp(0.42f, 0.13f, subtle);
            bool darker = roll * 29 % 1f < 0.5f;
            var oddHat = darker ? Palette.Darken(hat, delta) : Palette.Lighten(hat, delta * 1.2f);
            float tilt = (lvl == SeatLevels.Kid ? 28f : Mathf.Lerp(25f, 8f, subtle)) * (roll * 41 % 1f < 0.5f ? -1 : 1);
            return new Board { Cols = grid.x, Rows = grid.y, OddIndex = oddIndex, Kind = kind, Hat = hat, OddHat = oddHat, Tilt = tilt };
        }

        /// <summary>Deals a new board to every zone (or ends a solo run after its last board).</summary>
        void Deal()
        {
            if (Done) return;
            if (Solo && BoardNumber >= SoloBoards) { End(); return; }
            BoardNumber++;
            float roll = Random.value;
            for (int i = 0; i < PlayerCount; i++)
            {
                var g = GridFor(i);
                Boards[i] = MakeBoard(i, Random.Range(0, g.x * g.y), roll);
                revealed[i] = false;
                grids[i].Redraw();
                Spring.Pop(gridHolders[i], 3f);
                SetStatus(i, Compact ? "ODD ONE OUT?" : "FIND THE ODD ONE!", Palette.Cream);
                if (levels[i] == SeatLevels.Bot)
                    botAt[i] = clock + PuzzleKit.BotDelay(Difficulty, Mathf.Sqrt(g.x * g.y / 9f));
            }
            Live = true;
            boardStart = clock;
            BoardLeft = Solo ? (levels[0] == SeatLevels.Kid ? KidSoloBoardSeconds : SoloBoardSeconds) : BoardSeconds;
            Sfx.Play(Sfx.Id.Pop, 0.6f, 1.1f);
            RefreshHud();
        }

        // ── Play ─────────────────────────────────────────────────────────────────────

        protected override void Tick(float dt)
        {
            clock += dt;
            if (!Solo)
            {
                PlayLeft -= dt;
                if (PlayLeft <= 0) { PlayLeft = 0; End(); return; }
            }
            for (int i = 0; i < PlayerCount; i++)
                if (covers[i].Visible && clock >= frozenUntil[i]) covers[i].Hide();
            if (gapLeft > 0)
            {
                gapLeft -= dt;
                if (gapLeft <= 0) Deal();
            }
            else if (Live)
            {
                for (int i = 0; i < PlayerCount && Live && !Done; i++)
                    if (botAt[i] >= 0 && clock >= botAt[i]) BotMove(i);
                BoardLeft -= dt;
                if (Live && BoardLeft <= 0) TimeOut();
            }
            RefreshHud();
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (levels[player] == SeatLevels.Bot) return;   // the phone plays this seat
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(grids[player].rectTransform, screenPos, null, out var local)) return;
            var b = Boards[player];
            int cell = CellAt(grids[player].rectTransform.rect, b.Cols, b.Rows, local);
            if (cell >= 0) Tap(player, cell);
        }

        /// <summary><paramref name="player"/> taps cell <paramref name="cell"/> of their board. Public for tests.</summary>
        public void Tap(int player, int cell)
        {
            if (!Live || Done || clock < frozenUntil[player]) return;
            if (cell == Boards[player].OddIndex) Solve(player);
            else Wrong(player, cell);
        }

        void BotMove(int seat)
        {
            botAt[seat] = -1;
            var b = Boards[seat];
            int cells = b.Cols * b.Rows;
            if (Random.value < PuzzleKit.BotMistakes(Difficulty))
            {
                int wrong = (b.OddIndex + Random.Range(1, cells)) % cells;
                Tap(seat, wrong);
                botAt[seat] = frozenUntil[seat] + PuzzleKit.BotDelay(Difficulty, 0.5f);   // has another look
            }
            else Tap(seat, b.OddIndex);
        }

        void Solve(int player)
        {
            Live = false;
            Scores[player]++;
            finds[player]++;
            float took = clock - boardStart;
            if (fastest[player] < 0 || took < fastest[player]) fastest[player] = took;
            for (int i = 0; i < PlayerCount; i++)
            {
                revealed[i] = true;
                botAt[i] = -1;
                grids[i].Redraw();
                if (i == player) SetStatus(i, Solo ? "GOT IT!" : "YOU GOT IT!", Palette.Gold);
                else SetStatus(i, $"{PlayerStyle.Name(player)} GOT IT!", Palette.Cream);
            }
            if (++solvedInTier >= 2) { solvedInTier = 0; Tier++; }
            PlaySolve(player);
            headers[player].SetScore(Scores[player]);
            if (!Solo && Scores[player] >= Target) { End(); return; }
            gapLeft = NextGap;
        }

        void Wrong(int player, int cell)
        {
            wrongs[player]++;
            float freeze = levels[player] == SeatLevels.Kid ? 0.5f : levels[player] == SeatLevels.Pro ? 1.5f : 1f;
            frozenUntil[player] = clock + freeze;
            covers[player].Show($"FROZEN {Mathf.CeilToInt(freeze)}s");
            if (!Shows(player)) return;
            Sfx.Play(Sfx.Id.Clank, 0.6f, 1.5f);
            Sfx.Play(Sfx.Id.Wrong, 0.5f);
            if (levels[player] != SeatLevels.Bot) Haptics.Play(Haptics.Kind.Error);
            Shake(player, 10f);
            var at = CellWorld(player, cell);
            if (Fx.Layer != null)
                Fx.Layer.Burst(at, 8, new[] { Palette.Cream, Palette.Lighten(Palette.Teal, 0.6f) }, UIParticles.Kind.Star, 320, 16, 0.4f, 0, UpOf(player));
        }

        void TimeOut()
        {
            Live = false;
            for (int i = 0; i < PlayerCount; i++)
            {
                revealed[i] = true;
                botAt[i] = -1;
                grids[i].Redraw();
                SetStatus(i, "TOO SLOW! HERE IT IS", Palette.Cream);
            }
            // Nobody found it: the next board is a step easier.
            solvedInTier = 0;
            Tier = Mathf.Max(0, Tier - 1);
            Sfx.Play(Sfx.Id.Miss, 0.8f);
            gapLeft = NextGap + 0.4f;   // a moment longer, so everyone sees where it was
        }

        void End()
        {
            if (Done) return;
            Live = false;
            RefreshHud();
            Finish(Scores);
        }

        // ── Look ─────────────────────────────────────────────────────────────────────

        /// <summary>The grid's cells inside the panel: the centre of cell <paramref name="index"/> and its mole's radius.</summary>
        static (Vector2 centre, float radius) Cell(Rect r, int cols, int rows, int index)
        {
            var inner = Inner(r);
            float cw = inner.width / cols, ch = inner.height / rows;
            int col = index % cols, row = index / cols;
            var c = new Vector2(inner.x + cw * (col + 0.5f), inner.yMax - ch * (row + 0.5f));
            return (c, Mathf.Min(cw, ch) * 0.43f);
        }

        /// <summary>The cell under a local point, or -1. The whole cell counts, not just the mole.</summary>
        static int CellAt(Rect r, int cols, int rows, Vector2 local)
        {
            var inner = Inner(r);
            if (cols <= 0 || rows <= 0 || !inner.Contains(local)) return -1;
            int col = Mathf.Clamp((int)((local.x - inner.x) / (inner.width / cols)), 0, cols - 1);
            int row = Mathf.Clamp((int)((inner.yMax - local.y) / (inner.height / rows)), 0, rows - 1);
            return row * cols + col;
        }

        static Rect Inner(Rect r)
        {
            float pad = Mathf.Min(r.width, r.height) * 0.04f;
            return new Rect(r.x + pad, r.y + pad, r.width - pad * 2, r.height - pad * 2);
        }

        /// <summary>A cell's centre in world space (for effects).</summary>
        Vector3 CellWorld(int seat, int cell)
        {
            var b = Boards[seat];
            var rt = grids[seat].rectTransform;
            return rt.TransformPoint(Cell(rt.rect, b.Cols, b.Rows, cell).centre);
        }

        /// <summary>A tone panel with a tone disc under every mole. Once the board is over, the odd mole
        /// wears a white ring and the rest dim.</summary>
        void PaintBoard(int seat, Painter p, Rect r)
        {
            p.RoundedRect(r, Compact ? 22 : 30, PlayerStyle.Tone(seat, 0.12f));
            if (Boards == null) return;
            var b = Boards[seat];
            if (b.Cols <= 0 || b.Rows <= 0) return;
            var disc = PlayerStyle.Tone(seat, 0.26f);
            var dim = Palette.A(PlayerStyle.Tone(seat, 0.12f), 0.6f);
            bool show = revealed[seat];
            for (int k = 0; k < b.Cols * b.Rows; k++)
            {
                var (c, rad) = Cell(r, b.Cols, b.Rows, k);
                bool odd = k == b.OddIndex;
                p.Circle(c - new Vector2(0, rad * 0.05f), rad, disc);
                Icons.PaintCritterRound(p, c, rad * 0.94f, Icons.Critter.Mole, false, 0,
                    odd && b.Kind == Odd.Shade ? b.OddHat : b.Hat,
                    odd && b.Kind == Odd.Tilt ? b.Tilt : 0f,
                    odd && b.Kind == Odd.Ear);
                if (!show) continue;
                if (odd) p.Annulus(c, rad * 1.06f, rad * 0.14f, Palette.Cream);
                else p.Circle(c, rad * 1.04f, dim);
            }
        }

        void SetStatus(int seat, string text, Color col)
        {
            status[seat].text = text;
            status[seat].color = col;
        }

        /// <summary>The pop, ring, stars and gold "+1" of a find, in the finder's own zone.</summary>
        void PlaySolve(int player)
        {
            if (!Shows(player)) return;
            var b = Boards[player];
            var at = CellWorld(player, b.OddIndex);
            Sfx.Play(Sfx.Id.Correct, 1f, 1f + 0.03f * Mathf.Min(Scores[player], 10));
            Sfx.Play(Sfx.Id.Pop, 0.7f, 1.3f);
            if (levels[player] != SeatLevels.Bot) Haptics.Play(Haptics.Kind.Light);
            if (Fx.Layer != null)
            {
                Fx.Layer.Burst(at, 14, Fx.GoldSparks, UIParticles.Kind.Star, 620, 22, 0.55f, 1400, UpOf(player));
                Fx.Layer.Ring(at, Palette.Gold, grids[player].rectTransform.rect.width / Mathf.Max(b.Cols, 1) * 0.7f, 0.4f);
            }
            var local = (Vector2)Zones[player].InverseTransformPoint(at);
            Fx.FloatText(this, Zones[player], local, "+1", Palette.Gold, Compact ? 54 : 70, 70f);
            Spring.Pop(status[player].transform, 5f);
        }

        void RefreshHud()
        {
            // Solo: the board's own clock (it holds its last second between boards); otherwise the backstop.
            int secs = Solo ? (Live ? Mathf.CeilToInt(Mathf.Max(0, BoardLeft)) : shownSecs >= 0 ? shownSecs : (int)SoloBoardSeconds)
                            : Mathf.CeilToInt(PlayLeft);
            bool hurry = Begun && (Solo ? Live && secs <= 3 : secs <= 10);
            bool tick = secs != shownSecs;
            shownSecs = secs;
            for (int i = 0; i < PlayerCount; i++)
            {
                headers[i].SetScore(Scores[i]);
                if (tick) headers[i].SetTimer(secs.ToString(), hurry);
                if (Solo) headers[i].SetPips(BoardNumber - (Live ? 1 : 0), SoloBoards);
                else if (!Done && Shows(i)) headers[i].SetToGo(Target - Scores[i]);
                if (covers[i].Visible)
                    covers[i].SetText($"FROZEN {Mathf.CeilToInt(frozenUntil[i] - clock)}s");
            }
            if (tick && hurry && secs > 0 && !Done) Sfx.Play(Sfx.Id.Tick, 0.8f, 1.2f, 0f);
        }

        /// <summary>The home-screen card: four moles, one with its hat knocked crooked, ringed in white.</summary>
        public static void CardIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            float rad = s * 0.2f;
            for (int k = 0; k < 4; k++)
            {
                var c = r.center + new Vector2((k % 2 - 0.5f) * s * 0.46f, (0.5f - k / 2) * s * 0.44f);
                bool odd = k == 1;
                if (odd) p.Annulus(c, rad * 1.08f, rad * 0.16f, Palette.Cream);
                Icons.PaintCritterRound(p, c, rad, Icons.Critter.Mole, false, 0, Palette.Purple, odd ? 24f : 0f);
            }
        }

        // ── Results ──────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (finds == null || seat < 0 || seat >= finds.Length) return null;
            if (finds[seat] == 0) return wrongs[seat] > 0 ? $"No finds · {wrongs[seat]} wrong" : "No finds";
            return $"{finds[seat]} found · quickest {fastest[seat]:0.0}s";
        }

        /// <summary>EAGLE EYE for the quickest single find, STEADY HAND for the fewest wrong taps.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (finds == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int eagle = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (fastest[s] >= 0 && (eagle < 0 || fastest[s] < fastest[eagle])) eagle = s;
                if (eagle >= 0) list.Add((eagle, "EAGLE EYE"));
                int steady = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (s != eagle && finds[s] > 0 && (steady < 0 || wrongs[s] < wrongs[steady])) steady = s;
                if (steady >= 0) list.Add((steady, "STEADY HAND"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }
    }
}
