using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// Shadow Match for 1–4 players.
    ///
    /// A dark shadow appears in every zone; tap which of the four coloured shapes makes it. Every zone
    /// gets the same four shapes, shuffled into its own order (so copying a neighbour's tap doesn't
    /// work). First correct tap +1 ends the round for everybody; a wrong tap freezes that zone's shapes
    /// for 1 s. Now and then the shadow is a mole in a hard hat: that one is worth +2. A round nobody
    /// solves in 8 s just moves on. First to 10, or the best score after 90 s.
    /// KID seats see the shadow upright; NORMAL seats see it turned a little; PRO seats see it turned
    /// any way and sometimes mirrored, and as the game goes on the decoys become near-twins
    /// (a house next to a house with a chimney).
    /// Solo: 10 shadows, 6 s each; a wrong tap costs 1 s.
    /// </summary>
    public class ShadowMatchGame : MiniGame
    {
        public const int Target = 10;
        public const int SoloRounds = 10;
        public const int MoleBonus = 2;
        const int Choices = 4;
        const float ShadowSeconds = 8f, SoloRoundSeconds = 6f, NextGap = 0.9f, FreezeSeconds = 1f;
        const float PlaySeconds = 90f;   // backstop: the highest score wins if nobody gets to 10

        /// <summary>Every shape a shadow can be. Each is built from convex pieces (the painter fills fans).</summary>
        public enum Shape { House, ChimneyHouse, Pine, RoundTree, Rocket, Star, Key, Fish, Mushroom, Boat, Mole }

        // Look-alikes: decoys from the same family make a round harder.
        static readonly Shape[][] Families =
        {
            new[] { Shape.House, Shape.ChimneyHouse },
            new[] { Shape.Pine, Shape.RoundTree, Shape.Mushroom },
            new[] { Shape.Rocket, Shape.Boat },
            new[] { Shape.Star }, new[] { Shape.Key }, new[] { Shape.Fish },
        };
        // The first rounds use the friendliest shapes; the rest join later.
        static readonly Shape[] Starters = { Shape.House, Shape.ChimneyHouse, Shape.Pine, Shape.RoundTree, Shape.Rocket };
        static readonly Shape[] AllShapes =
        {
            Shape.House, Shape.ChimneyHouse, Shape.Pine, Shape.RoundTree, Shape.Rocket,
            Shape.Star, Shape.Key, Shape.Fish, Shape.Mushroom, Shape.Boat,
        };
        static readonly Color[] OptionColours = { Palette.Pink, Palette.Teal, Palette.Purple, Palette.Orange };

        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        public override int ScoreTarget => PlayerCount > 1 ? Target : 0;
        public int Round { get; private set; }
        /// <summary>A shadow is up and can be answered.</summary>
        public bool Live { get; private set; }
        public float PlayLeft { get; private set; } = PlaySeconds;
        public float RoundLeft { get; private set; }

        // This round, in plain fields (a host could send them to other phones later):
        /// <summary>The four shapes on offer; <see cref="Answer"/> is the one that makes the shadow.</summary>
        public Shape[] Options { get; private set; } = new Shape[Choices];
        public Color[] Colours { get; private set; } = new Color[Choices];
        public int Answer { get; private set; }
        /// <summary>Per seat: which option sits in each of its tiles (its own shuffle).</summary>
        public int[][] Order { get; private set; }
        /// <summary>Per seat: how far the shadow is turned (degrees), and whether it is mirrored.</summary>
        public float[] Turn { get; private set; }
        public bool[] Mirror { get; private set; }

        bool Solo => PlayerCount == 1;
        bool BonusRound => Options[Answer] == Shape.Mole;
        int[] levels;
        float clock, roundStart;
        float gapLeft = -1;
        int shownSecs = -1;
        float[] frozenUntil, botAt;
        bool solved;           // the shadow shows in colour (it was found, or time ran out)
        // Round stats: shadows found, wrong taps, quickest find, moles found.
        int[] finds, wrongs, moles;
        float[] fastest;

        ZoneHeader[] headers;
        TextMeshProUGUI[] status;
        RectTransform[] shadowHolders;
        ShapeGraphic[] shadows;
        ChunkyBox[][] tiles;
        ShapeGraphic[][] tileArt;
        RectTransform[] optionBlocks;
        FreezeCover[] covers;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                Scores = new int[n];
                levels = PuzzleKit.Levels(n);
                Order = new int[n][];
                Turn = new float[n];
                Mirror = new bool[n];
                frozenUntil = new float[n];
                botAt = new float[n];
                finds = new int[n]; wrongs = new int[n]; moles = new int[n];
                fastest = new float[n];
                for (int s = 0; s < n; s++) { botAt[s] = -1; fastest[s] = -1; Order[s] = new[] { 0, 1, 2, 3 }; }
                Huds = headers = new ZoneHeader[n];
                status = new TextMeshProUGUI[n];
                shadowHolders = new RectTransform[n];
                shadows = new ShapeGraphic[n];
                tiles = new ChunkyBox[n][];
                tileArt = new ShapeGraphic[n][];
                optionBlocks = new RectTransform[n];
                covers = new FreezeCover[n];
                HudPips = Solo;
                // Until GO the tiles show the first friendly shapes, so the board isn't empty.
                for (int k = 0; k < Choices; k++) { Options[k] = Starters[k]; Colours[k] = OptionColours[k]; }
                Answer = -1;
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: !Solo, emblem: !Solo);
            float headerH = ZoneHeader.Height(Compact);
            var body = UI.Rect("Body", zone).Stretch(16, headerH + 8, 16, Solo ? 100 : 44);
            int seat = i;

            float lineH = Compact ? 40 : 56;
            status[i] = UI.Text(body, "GET READY", Compact ? 26 : 36, Palette.Cream, TextLook.Outline, "Status");
            status[i].rectTransform.TopStrip(lineH);
            status[i].enableAutoSizing = true;
            status[i].fontSizeMin = 18;
            status[i].fontSizeMax = Compact ? 26 : 36;
            var play = UI.Rect("Play", body).Stretch(0, 0, 0, lineH + 6);

            // A wide zone puts the shadow on the left and the shapes on the right; a tall one stacks them.
            var pr = play.rect;
            bool wide = pr.width > pr.height;
            var panelRT = UI.Rect("ShadowPanel", play);
            var blockRT = UI.Rect("Options", play);
            if (wide)
            {
                panelRT.Anchor(new Vector2(0, 0), new Vector2(0.5f, 1), 6);
                blockRT.Anchor(new Vector2(0.5f, 0), new Vector2(1, 1), 6);
            }
            else
            {
                panelRT.Anchor(new Vector2(0, 0.5f), new Vector2(1, 1), 6);
                blockRT.Anchor(new Vector2(0, 0), new Vector2(1, 0.5f), 6);
            }
            UI.Box(panelRT, PlayerStyle.Tone(i, 0.12f), Compact ? 24 : 32, "Panel");
            var holder = UI.Rect("Holder", panelRT).Stretch(10, 10, 10, 10);
            var hFit = holder.gameObject.AddComponent<AspectRatioFitter>();
            hFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            hFit.aspectRatio = 1f;
            shadowHolders[i] = holder;
            shadows[i] = UI.Shape(holder, (p, r) => PaintShadow(seat, p, r), "Shadow");

            // Four tiles in a 2x2 block (kept square-ish).
            var grid = UI.Rect("Grid", blockRT);
            var gFit = grid.gameObject.AddComponent<AspectRatioFitter>();
            gFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            gFit.aspectRatio = 1.15f;
            optionBlocks[i] = blockRT;   // shaken on a wrong tap (the grid inside it keeps its fitted size)
            tiles[i] = new ChunkyBox[Choices];
            tileArt[i] = new ShapeGraphic[Choices];
            for (int k = 0; k < Choices; k++)
            {
                int slot = k;
                var cell = UI.Rect($"Tile{k}", grid).Anchor(new Vector2(k % 2 / 2f, 1 - (k / 2 + 1) / 2f), new Vector2((k % 2 + 1) / 2f, 1 - k / 2 / 2f), Compact ? 5 : 8);
                tiles[i][k] = UI.Chunky(cell, Palette.Cream, Compact ? 22 : 28, 10, "Box");
                var art = UI.Rect("Art", cell).Stretch(6, 12, 6, 4);
                tileArt[i][k] = UI.Shape(art, (p, r) => PaintTile(seat, slot, p, r), "Shape");
            }
            covers[i] = new FreezeCover(grid, Compact, Compact ? 22 : 28);
        }

        protected override void OnStart() => RefreshHud();

        protected override void OnBegin() => Deal();

        // ── Rounds ───────────────────────────────────────────────────────────────────

        /// <summary>Picks the next shadow, its three decoys, each seat's shuffle and each seat's turn/mirror.</summary>
        void Deal()
        {
            if (Done) return;
            if (Solo && Round >= SoloRounds) { End(); return; }
            Round++;
            var pool = new List<Shape>(Round <= 3 ? Starters : AllShapes);
            var picks = new List<Shape>(Choices);
            Shape answer;
            // Every fifth shadow is the bonus mole in a hard hat.
            if (Round % 5 == 0) answer = Shape.Mole;
            else answer = pool[Random.Range(0, pool.Count)];
            picks.Add(answer);
            pool.Remove(answer);
            // Look-alike decoys get likelier as the game goes on (never on Easy).
            float twinChance = Difficulty == 0 ? 0f : Mathf.Clamp01((Round - 2) * (Difficulty == 2 ? 0.25f : 0.12f));
            if (answer != Shape.Mole && Random.value < twinChance)
            {
                foreach (var twin in FamilyOf(answer))
                    if (twin != answer && picks.Count < 2 && pool.Remove(twin)) picks.Add(twin);
            }
            else if (answer != Shape.Mole)
            {
                foreach (var twin in FamilyOf(answer)) pool.Remove(twin);   // an easy round: no look-alikes at all
            }
            PuzzleKit.Shuffle(pool);
            for (int k = 0; picks.Count < Choices && k < pool.Count; k++) picks.Add(pool[k]);
            if (picks.Count < Choices)
                foreach (var s in AllShapes)   // the early pool ran short: top up from everything
                    if (picks.Count < Choices && !picks.Contains(s)) picks.Add(s);
            PuzzleKit.Shuffle(picks);
            var cols = new List<Color>(OptionColours);
            PuzzleKit.Shuffle(cols);
            for (int k = 0; k < Choices; k++) { Options[k] = picks[k]; Colours[k] = cols[k]; }
            Answer = picks.IndexOf(answer);

            // One roll for the turn, shared, so seats on the same level face the same puzzle.
            float roll = Random.value;
            bool mirrorRoll = Random.value < 0.5f;
            float sign = Random.value < 0.5f ? -1 : 1;
            for (int i = 0; i < PlayerCount; i++)
            {
                int lvl = levels[i];
                if (lvl == SeatLevels.Kid) { Turn[i] = 0; Mirror[i] = false; }
                else if (lvl == SeatLevels.Pro) { Turn[i] = Mathf.Lerp(30f, 330f, roll); Mirror[i] = mirrorRoll; }
                else
                {
                    float most = Difficulty == 0 ? 20f : Difficulty == 2 ? 60f : 45f;
                    Turn[i] = sign * Mathf.Lerp(most * 0.3f, most, roll);
                    Mirror[i] = false;
                }
                PuzzleKit.Shuffle(Order[i]);
                var sh = shadows[i].rectTransform;
                sh.localEulerAngles = new Vector3(0, 0, Turn[i]);
                sh.localScale = new Vector3(Mirror[i] ? -1 : 1, 1, 1);
                shadows[i].Redraw();
                Spring.Pop(shadowHolders[i], 4f);
                for (int k = 0; k < Choices; k++) { tileArt[i][k].Redraw(); tiles[i][k].SetFill(Palette.Cream); }
                SetStatus(i, BonusRound ? "BONUS MOLE! +2" : Compact ? "WHICH SHAPE?" : "WHOSE SHADOW?", BonusRound ? Palette.Gold : Palette.Cream);
                if (levels[i] == SeatLevels.Bot)
                    botAt[i] = clock + PuzzleKit.BotDelay(Difficulty, Turn[i] == 0 ? 0.8f : 1f + Mathf.Abs(Mathf.DeltaAngle(0, Turn[i])) / 180f);
            }
            solved = false;
            Live = true;
            roundStart = clock;
            RoundLeft = Solo ? SoloRoundSeconds : ShadowSeconds;
            Sfx.Play(BonusRound ? Sfx.Id.Golden : Sfx.Id.Whoosh, 0.6f, 1.2f);
            RefreshHud();
        }

        static Shape[] FamilyOf(Shape s)
        {
            foreach (var f in Families)
                if (System.Array.IndexOf(f, s) >= 0) return f;
            return new[] { s };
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
                RoundLeft -= dt;
                if (Live && RoundLeft <= 0) TimeOut();
            }
            RefreshHud();
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (levels[player] == SeatLevels.Bot) return;   // the phone plays this seat
            for (int k = 0; k < Choices; k++)
                if (Contains(tiles[player][k].rectTransform, screenPos))
                {
                    Pick(player, k);
                    return;
                }
        }

        /// <summary><paramref name="player"/> taps tile <paramref name="slot"/> (0–3, in their own order). Public for tests.</summary>
        public void Pick(int player, int slot)
        {
            if (!Live || Done || clock < frozenUntil[player]) return;
            if (Order[player][slot] == Answer) Solve(player, slot);
            else Wrong(player, slot);
        }

        void BotMove(int seat)
        {
            botAt[seat] = -1;
            int right = System.Array.IndexOf(Order[seat], Answer);
            if (Random.value < PuzzleKit.BotMistakes(Difficulty))
            {
                Pick(seat, (right + Random.Range(1, Choices)) % Choices);
                botAt[seat] = Mathf.Max(clock, frozenUntil[seat]) + PuzzleKit.BotDelay(Difficulty, 0.4f);
            }
            else Pick(seat, right);
        }

        void Solve(int player, int slot)
        {
            Live = false;
            solved = true;
            int pts = BonusRound ? MoleBonus : 1;
            Scores[player] += pts;
            finds[player]++;
            if (BonusRound) moles[player]++;
            float took = clock - roundStart;
            if (fastest[player] < 0 || took < fastest[player]) fastest[player] = took;
            for (int i = 0; i < PlayerCount; i++)
            {
                botAt[i] = -1;
                covers[i].Hide();
                shadows[i].Redraw();   // the shadow fills with its shape's colour
                Spring.Pop(shadowHolders[i], 6f);
                if (i == player) SetStatus(i, Solo ? "MATCH!" : "YOU GOT IT!", Palette.Gold);
                else SetStatus(i, $"{PlayerStyle.Name(player)} GOT IT!", Palette.Cream);
            }
            tiles[player][slot].SetFill(Palette.Lighten(Palette.Good, 0.55f));
            PlaySolve(player, slot, pts);
            headers[player].SetScore(Scores[player]);
            if (!Solo && Scores[player] >= Target) { End(); return; }
            gapLeft = NextGap;
        }

        void Wrong(int player, int slot)
        {
            wrongs[player]++;
            if (Solo) RoundLeft = Mathf.Max(0.05f, RoundLeft - 1f);   // solo: a wrong tap costs a second
            else
            {
                frozenUntil[player] = clock + FreezeSeconds;
                covers[player].Show($"FROZEN {Mathf.CeilToInt(FreezeSeconds)}s", Palette.A(PlayerStyle.Tone(player, 0.5f), 0.5f), Palette.Ink);
            }
            if (!Shows(player)) return;
            Sfx.Play(Sfx.Id.Wrong, 0.7f);
            if (levels[player] != SeatLevels.Bot) Haptics.Play(Haptics.Kind.Error);
            Shaker.Shake(optionBlocks[player], 10f);
            if (Solo) Fx.FloatText(this, Zones[player], (Vector2)Zones[player].InverseTransformPoint(tiles[player][slot].rectTransform.position), "-1s", Palette.Bad, 48, -50f);
        }

        void TimeOut()
        {
            Live = false;
            solved = true;   // show everyone what it was
            for (int i = 0; i < PlayerCount; i++)
            {
                botAt[i] = -1;
                covers[i].Hide();
                shadows[i].Redraw();
                SetStatus(i, "TOO SLOW!", Palette.Cream);
                // Light up the right tile so the answer is learnt.
                int right = System.Array.IndexOf(Order[i], Answer);
                if (right < 0) continue;
                tiles[i][right].SetFill(Palette.Lighten(Palette.Good, 0.55f));
                Spring.Pop(tiles[i][right].transform, 5f);
            }
            Sfx.Play(Sfx.Id.Miss, 0.8f);
            gapLeft = NextGap + 0.4f;
        }

        void End()
        {
            if (Done) return;
            Live = false;
            RefreshHud();
            Finish(Scores);
        }

        // ── Feedback ─────────────────────────────────────────────────────────────────

        void PlaySolve(int player, int slot, int pts)
        {
            if (!Shows(player)) return;
            var tile = tiles[player][slot].rectTransform;
            Sfx.Play(Sfx.Id.Correct, 1f, 1.1f);
            if (pts > 1) Sfx.Play(Sfx.Id.Golden, 0.8f);
            if (levels[player] != SeatLevels.Bot) Haptics.Play(Haptics.Kind.Light);
            Burst(player, tile, 12, Fx.HitStars, UIParticles.Kind.Star, 600, 22, 0.5f);
            Burst(player, shadowHolders[player], pts > 1 ? 20 : 10, pts > 1 ? Fx.GoldSparks : new[] { Colours[Answer], Palette.Cream }, UIParticles.Kind.Star, 700, 24, 0.6f);
            Fx.Layer?.Ring(shadowHolders[player].position, Palette.Cream, shadowHolders[player].rect.width * 0.5f, 0.4f);
            var local = (Vector2)Zones[player].InverseTransformPoint(shadowHolders[player].position);
            Fx.FloatText(this, Zones[player], local, $"+{pts}", Palette.Gold, Compact ? 58 : 76, 70f);
            Spring.Pop(status[player].transform, 5f);
        }

        void SetStatus(int seat, string text, Color col)
        {
            status[seat].text = text;
            status[seat].color = col;
        }

        void RefreshHud()
        {
            int secs = Solo ? (Live ? Mathf.CeilToInt(Mathf.Max(0, RoundLeft)) : shownSecs >= 0 ? shownSecs : (int)SoloRoundSeconds)
                            : Mathf.CeilToInt(PlayLeft);
            bool hurry = Begun && (Solo ? Live && secs <= 2 : secs <= 10);
            bool tick = secs != shownSecs;
            shownSecs = secs;
            for (int i = 0; i < PlayerCount; i++)
            {
                headers[i].SetScore(Scores[i]);
                if (tick) headers[i].SetTimer(secs.ToString(), hurry);
                if (Solo) headers[i].SetPips(Round - (Live ? 1 : 0), SoloRounds);
                else if (!Done && Shows(i)) headers[i].SetToGo(Target - Scores[i]);
                if (covers[i].Visible) covers[i].SetText($"FROZEN {Mathf.Max(1, Mathf.CeilToInt(frozenUntil[i] - clock))}s");
            }
            if (tick && hurry && secs > 0 && !Done) Sfx.Play(Sfx.Id.Tick, 0.8f, 1.2f, 0f);
        }

        // ── Look ─────────────────────────────────────────────────────────────────────

        /// <summary>The shadow: the answer's outline in a deep tone of the zone colour; once solved it
        /// fills with the shape's own colour. (The turn and mirror live on the graphic's transform.)</summary>
        void PaintShadow(int seat, Painter p, Rect r)
        {
            if (Answer < 0) return;
            float u = Mathf.Min(r.width, r.height) * 0.42f;
            var col = solved ? Colours[Answer] : PlayerStyle.Tone(seat, 0.62f);
            PaintShape(p, Options[Answer], r.center, u, col, true);
        }

        /// <summary>A tile's shape, in its colour (the hard-hat mole wears it as its hat).</summary>
        void PaintTile(int seat, int slot, Painter p, Rect r)
        {
            int k = Order[seat][slot];
            float u = Mathf.Min(r.width, r.height) * 0.4f;
            PaintShape(p, Options[k], r.center, u, Colours[k], false);
        }

        /// <summary>
        /// Draws a shape centred on <paramref name="c"/>, about 2 × <paramref name="u"/> across.
        /// <paramref name="solid"/> paints every piece in <paramref name="col"/> (a shadow); otherwise the
        /// pieces get darker / lighter tones of it and little details (doors, windows, an eye).
        /// Every piece is convex, because the painter fills polygons as fans.
        /// </summary>
        public static void PaintShape(Painter p, Shape shape, Vector2 c, float u, Color col, bool solid)
        {
            Vector2 P(float x, float y) => c + new Vector2(x, y) * u;
            Rect R(float x0, float y0, float x1, float y1) => new Rect(c.x + x0 * u, c.y + y0 * u, (x1 - x0) * u, (y1 - y0) * u);
            var dark = solid ? col : Palette.Darken(col, 0.3f);
            var light = Palette.Lighten(col, 0.55f);
            switch (shape)
            {
                case Shape.House:
                case Shape.ChimneyHouse:
                    if (shape == Shape.ChimneyHouse) p.Rect(R(0.3f, 0.3f, 0.56f, 0.92f), dark);
                    p.Polygon(new[] { P(-0.86f, 0.1f), P(0.86f, 0.1f), P(0f, 0.84f) }, dark);
                    p.Rect(R(-0.62f, -0.8f, 0.62f, 0.12f), col);
                    if (!solid)
                    {
                        p.RoundedRect(R(-0.17f, -0.8f, 0.17f, -0.28f), u * 0.08f, dark);
                        p.Rect(R(0.26f, -0.32f, 0.5f, -0.08f), light);
                        p.Rect(R(-0.5f, -0.32f, -0.26f, -0.08f), light);
                    }
                    break;
                case Shape.Pine:
                    p.Rect(R(-0.13f, -0.92f, 0.13f, -0.5f), dark);
                    p.Polygon(new[] { P(-0.76f, -0.56f), P(0.76f, -0.56f), P(0f, 0.12f) }, col);
                    p.Polygon(new[] { P(-0.6f, -0.16f), P(0.6f, -0.16f), P(0f, 0.52f) }, col);
                    p.Polygon(new[] { P(-0.44f, 0.24f), P(0.44f, 0.24f), P(0f, 0.92f) }, col);
                    break;
                case Shape.RoundTree:
                    p.Rect(R(-0.14f, -0.92f, 0.14f, -0.1f), dark);
                    p.Circle(P(0f, 0.32f), u * 0.56f, col);
                    p.Circle(P(-0.4f, 0.06f), u * 0.38f, col);
                    p.Circle(P(0.4f, 0.06f), u * 0.38f, col);
                    if (!solid) p.Circle(P(-0.18f, 0.5f), u * 0.14f, light);
                    break;
                case Shape.Rocket:
                    p.Polygon(new[] { P(-0.3f, -0.05f), P(-0.3f, -0.6f), P(-0.64f, -0.78f) }, dark);
                    p.Polygon(new[] { P(0.3f, -0.05f), P(0.64f, -0.78f), P(0.3f, -0.6f) }, dark);
                    p.RoundedRect(R(-0.3f, -0.66f, 0.3f, 0.36f), u * 0.18f, col);
                    p.Polygon(new[] { P(-0.3f, 0.3f), P(0.3f, 0.3f), P(0f, 0.94f) }, col);
                    if (!solid)
                    {
                        p.Circle(P(0f, 0.04f), u * 0.15f, light);
                        p.Polygon(new[] { P(-0.3f, 0.3f), P(0.3f, 0.3f), P(0.21f, 0.5f), P(-0.21f, 0.5f) }, dark);
                    }
                    break;
                case Shape.Star:
                    p.Star(c, u * 0.94f, u * 0.42f, col, 5);
                    if (!solid) p.Star(c + new Vector2(0, u * 0.02f), u * 0.42f, u * 0.19f, light, 5);
                    break;
                case Shape.Key:
                    p.Annulus(P(-0.52f, 0f), u * 0.27f, u * 0.2f, col);
                    p.Rect(R(-0.27f, -0.08f, 0.88f, 0.08f), col);
                    p.Rect(R(0.52f, -0.36f, 0.64f, -0.06f), dark);
                    p.Rect(R(0.72f, -0.26f, 0.84f, -0.06f), dark);
                    break;
                case Shape.Fish:
                    p.Polygon(new[] { P(0.36f, 0f), P(0.92f, 0.42f), P(0.92f, -0.42f) }, dark);
                    p.Polygon(new[] { P(-0.34f, 0.28f), P(0.1f, 0.28f), P(-0.16f, 0.58f) }, dark);
                    p.Ellipse(P(-0.12f, 0f), u * 0.62f, u * 0.4f, col);
                    if (!solid)
                    {
                        p.Circle(P(-0.46f, 0.08f), u * 0.09f, Palette.Ink);
                        p.Circle(P(-0.43f, 0.11f), u * 0.03f, Palette.Cream);
                    }
                    break;
                case Shape.Mushroom:
                    p.RoundedRect(R(-0.24f, -0.86f, 0.24f, 0.02f), u * 0.1f, solid ? col : light);
                    p.Polygon(Painter.EllipsePoints(P(0f, -0.08f), u * 0.88f, u * 0.8f, 0, Mathf.PI, 24), col, P(0f, 0.24f));
                    if (!solid)
                    {
                        p.Circle(P(-0.42f, 0.22f), u * 0.12f, light);
                        p.Circle(P(0.12f, 0.5f), u * 0.14f, light);
                        p.Circle(P(0.46f, 0.12f), u * 0.1f, light);
                    }
                    break;
                case Shape.Boat:
                    p.Rect(R(-0.05f, -0.36f, 0.05f, 0.9f), dark);
                    p.Polygon(new[] { P(0.1f, -0.18f), P(0.1f, 0.86f), P(0.72f, -0.18f) }, solid ? col : light);
                    p.Polygon(new[] { P(-0.1f, -0.18f), P(-0.52f, -0.18f), P(-0.1f, 0.6f) }, solid ? col : light);
                    p.Polygon(new[] { P(-0.9f, -0.3f), P(0.9f, -0.3f), P(0.58f, -0.76f), P(-0.58f, -0.76f) }, col);
                    break;
                case Shape.Mole:
                    if (solid) MoleShadow(p, c, u * 0.95f, col);
                    else Icons.PaintCritterRound(p, c, u * 0.95f, Icons.Critter.Mole, false, 0, col);
                    break;
            }
        }

        /// <summary>The outline of <see cref="Icons.PaintCritterRound"/>'s hard-hat mole in one colour:
        /// the same head, ears, hat dome and brim, so its shadow matches the tile exactly.</summary>
        static void MoleShadow(Painter p, Vector2 c, float radius, Color col)
        {
            float r = radius * 0.86f;
            var head = c - new Vector2(0, r * 0.1f);
            foreach (float sx in new[] { -1f, 1f })
                p.Circle(head + new Vector2(sx * r * 0.72f, r * 0.68f), r * 0.24f, col);
            p.Circle(head, r, col);
            var hatBase = head + new Vector2(0, r * 0.4f);
            p.Polygon(Painter.EllipsePoints(hatBase, r * 0.95f, r * 0.72f, 0, Mathf.PI, 22), col, hatBase + new Vector2(0, r * 0.3f));
            p.RoundedRect(new Rect(head.x - r * 1.12f, hatBase.y - r * 0.12f, r * 2.24f, r * 0.22f), r * 0.11f, col);
        }

        /// <summary>The home-screen card: a house with a chimney standing in front of its own dark shadow.</summary>
        public static void CardIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            PaintShape(p, Shape.ChimneyHouse, c + new Vector2(s * 0.1f, s * 0.04f), s * 0.3f, Palette.Darken(Palette.SkyTop, 0.55f), true);
            PaintShape(p, Shape.ChimneyHouse, c + new Vector2(-s * 0.1f, -s * 0.06f), s * 0.3f, Palette.Pink, false);
        }

        // ── Results ──────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (finds == null || seat < 0 || seat >= finds.Length) return null;
            if (finds[seat] == 0) return wrongs[seat] > 0 ? $"No matches · {wrongs[seat]} wrong" : "No matches";
            string line = $"{finds[seat]} matched · quickest {fastest[seat]:0.0}s";
            if (moles[seat] > 0) line += $" · {moles[seat]} mole";
            return line;
        }

        /// <summary>SHADOW HUNTER for the quickest match, MOLE SPOTTER for bonus moles, else STEADY HAND.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (finds == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int quick = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (fastest[s] >= 0 && (quick < 0 || fastest[s] < fastest[quick])) quick = s;
                if (quick >= 0) list.Add((quick, "SHADOW HUNTER"));
                int mole = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (s != quick && moles[s] > 0 && (mole < 0 || moles[s] > moles[mole])) mole = s;
                if (mole >= 0) list.Add((mole, "MOLE SPOTTER"));
                else
                {
                    int steady = -1;
                    for (int s = 0; s < PlayerCount; s++)
                        if (s != quick && finds[s] > 0 && (steady < 0 || wrongs[s] < wrongs[steady])) steady = s;
                    if (steady >= 0) list.Add((steady, "STEADY HAND"));
                }
                return list.Count > 0 ? list.ToArray() : null;
            }
        }
    }
}
