using System.Collections.Generic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Echo for 1–4 players.
    ///
    /// Each zone has four tiles (a gold diamond, a pink hexagon, a teal flower and a purple ring), each
    /// with its own soft bell note. Every zone watches the SAME tune play (WATCH), then everyone taps it
    /// back on their own tiles at once (YOUR TURN). Those who get it all right go on, and the tune grows
    /// by a note. A wrong tile, or too long without a tap, knocks you out of the round. The last one
    /// standing wins the round; first to <see cref="Target"/> rounds wins. At <see cref="CapLength"/>
    /// notes the tune stops growing and speeds up instead (sudden death).
    ///
    /// Seat levels: KID has 3 lives a round (a slip costs a life and you start the tune again, with the
    /// right tile shown) and a long wait before a timeout; PRO has a short timeout and its tiles only
    /// flicker as the tune plays. A BOT seat taps the tune back and slips more as it grows.
    /// Solo: a streak. Beat your longest tune; 3 lives, and a slip replays the same tune.
    /// </summary>
    public class EchoGame : MiniGame
    {
        public const int Target = 3;
        public const int StartLength = 3, CapLength = 12, Tiles = 4;
        const int TuneLength = 40;      // notes made per round (solo can climb past the cap)
        const int MaxRounds = 7;        // backstop: after this many rounds the best score wins
        const int SoloLives = 3, KidLives = 3;

        /// <summary>Where a round is: the short wait before the first tune, the tune playing, everyone
        /// tapping it back, the short wait before the next (longer) tune, and the gap between rounds.</summary>
        public enum Phase { Ready, Watch, Play, Pause, Between }

        // ── Game state (plain fields, so a Wi-Fi host could sync it later) ───────────────────
        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        /// <summary>First to 3 rounds. Solo has no target; once a solo run is over its score counts as
        /// "reached", so the end screen doesn't stamp a TIME'S UP on a streak that simply ended.</summary>
        public override int ScoreTarget => PlayerCount > 1 ? Target : Done && Scores != null ? Scores[0] : 0;
        /// <summary>The match's seed; with the round number it rebuilds the round's tune.</summary>
        public int MatchSeed;
        public int Round { get; private set; }
        /// <summary>The round's tune (the same on every board).</summary>
        public int[] Tune { get; private set; }
        /// <summary>How many notes of the tune this step plays.</summary>
        public int Length { get; private set; }
        public Phase State { get; private set; }
        /// <summary>Per seat: knocked out of this round.</summary>
        public bool[] Out { get; private set; }
        /// <summary>Per seat: notes tapped right so far this step.</summary>
        public int[] Pos { get; private set; }
        /// <summary>Per seat: lives left (KID seats and solo).</summary>
        public int[] Lives { get; private set; }
        bool[] stepDone;
        float phaseT, tempo = 1f, speedUp = 1f;
        int capSteps;
        float[] waitT;               // per seat: seconds since their last right tap (the timeout)
        float[] botAt;
        int[] levels;
        int[] bestLen, slips;
        /// <summary>Who took the last round (-1: nobody, or none yet).</summary>
        public int RoundWinner { get; private set; } = -1;

        // ── Views ─────────────────────────────────────────────────────────────────────────
        ZoneHeader[] headers;
        RectTransform[] boardRTs;
        EchoTileView[][] tiles;
        ShapeGraphic[] infos;
        ZoneBanner[] statuses, stickers;
        RoundedBox[] scrims;
        AudioSource voice;
        int litNote = -1;

        static readonly Color[] TileCols = { Palette.Gold, Palette.Pink, Palette.Teal, Palette.Purple };

        public override string BestKeySuffix =>
            PlayerCount == 1 && levels != null && levels[0] != SeatLevels.Normal ? "." + SeatLevels.Tag(levels[0]).ToLowerInvariant() : "";

        bool Solo => PlayerCount == 1;
        int MaxLives(int seat) => Solo ? SoloLives : levels[seat] == SeatLevels.Kid ? KidLives : 1;
        /// <summary>Seconds a seat may wait between taps before it counts as a slip.</summary>
        float Timeout(int seat) => levels[seat] == SeatLevels.Kid ? 6f : levels[seat] == SeatLevels.Pro ? 2f : 3f;

        // Tune timing: each note is lit for NoteOn then dark for NoteOff (seconds, before the tempo).
        float NoteOn => Mathf.Max(0.24f, 0.52f - 0.022f * Length) * tempo * speedUp;
        float NoteOff => Mathf.Max(0.1f, 0.2f - 0.006f * Length) * tempo * speedUp;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                int n = PlayerCount;
                Scores = new int[n];
                levels = new int[n];
                for (int s = 0; s < n; s++) levels[s] = SeatLevels.Get(s, n);
                Out = new bool[n]; Pos = new int[n]; Lives = new int[n];
                stepDone = new bool[n];
                waitT = new float[n]; botAt = new float[n];
                bestLen = new int[n]; slips = new int[n];
                HudPips = n == 1;   // solo: no race to show, so the track stays empty (lives are hearts)
                // A KID at the table slows the tune for everyone; a table of PROs plays it quicker.
                bool kid = false, allPro = true;
                for (int s = 0; s < n; s++) { kid |= levels[s] == SeatLevels.Kid; allPro &= levels[s] == SeatLevels.Pro; }
                tempo = kid ? 1.25f : allPro ? 0.85f : 1f;
                Huds = headers = new ZoneHeader[n];
                boardRTs = new RectTransform[n];
                tiles = new EchoTileView[n][];
                infos = new ShapeGraphic[n];
                statuses = new ZoneBanner[n];
                stickers = new ZoneBanner[n];
                scrims = new RoundedBox[n];
                MatchSeed = Random.Range(1, int.MaxValue);
            }
            headers[i] = new ZoneHeader(zone, i, Compact, false, 0, hasTarget: true, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);

            var body = UI.Rect("Body", zone).Stretch(Compact ? 12 : 24, headerH + 6, Compact ? 12 : 24, SoloLayout ? 100 : 44);
            // Status pill on top, the four tiles in the middle, the tune's dots (and lives) under them.
            var boardArea = UI.Rect("BoardArea", body).Anchor(new Vector2(0, 0.16f), new Vector2(1, 0.8f));
            var boardRT = UI.Rect("Board", boardArea);
            var fitter = boardRT.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            boardRTs[i] = boardRT;
            var col = PlayerStyle.Color(i);
            var views = new EchoTileView[Tiles];
            for (int t = 0; t < Tiles; t++)
            {
                int c = t % 2, r = t / 2;
                var rt = UI.Rect($"Tile{t}", boardRT).Anchor(new Vector2(c * 0.5f, (1 - r) * 0.5f), new Vector2((c + 1) * 0.5f, (2 - r) * 0.5f), Compact ? 6 : 9);
                var v = rt.gameObject.AddComponent<EchoTileView>();
                v.raycastTarget = false;
                v.Tile = t;
                v.Idle = Palette.Darken(col, 0.12f);
                v.IdleMark = Palette.Darken(col, 0.34f);
                v.Lit = TileCols[t];
                views[t] = v;
            }
            tiles[i] = views;

            var infoRT = UI.Rect("Info", body).Anchor(Vector2.zero, new Vector2(1, 0.14f));
            int seat = i;
            infos[i] = UI.Shape(infoRT, (p, r) => PaintInfo(p, r, seat), "DotsAndLives");

            scrims[i] = ZoneBanner.Scrim(this, zone, i);
            statuses[i] = new ZoneBanner(body, Compact, new Vector2(0.5f, 1f), new Vector2(0, -(Compact ? 26 : 34)), 0f, "Status");
            stickers[i] = new ZoneBanner(zone, Compact, new Vector2(0.5f, 0.55f), Vector2.zero, -8f, "OutSticker");
        }

        protected override void OnStart()
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0;
            for (int s = 0; s < PlayerCount; s++) statuses[s].Show("GET READY", PlayerStyle.Tone(s, 0.3f), Palette.Cream, 3f);
            Refresh();
        }

        protected override void OnBegin() => StartRound();

        /// <summary>A new round: everyone back in, a fresh tune (one seed for all boards), three notes long.</summary>
        void StartRound()
        {
            Round++;
            Tune = EchoTune.Make(EchoTune.RoundSeed(MatchSeed, Round), TuneLength, Tiles);
            Length = StartLength;
            speedUp = 1f;
            capSteps = 0;
            RoundWinner = -1;
            for (int s = 0; s < PlayerCount; s++)
            {
                Out[s] = false;
                if (!Solo || Round == 1) Lives[s] = MaxLives(s);
                scrims[s].gameObject.SetActive(false);
                stickers[s].Hide();
            }
            Enter(Phase.Ready, 0.8f);
        }

        void Enter(Phase phase, float seconds)
        {
            State = phase;
            phaseT = seconds;
            if (phase == Phase.Watch)
            {
                phaseT = Length * (NoteOn + NoteOff) + 0.15f;
                for (int s = 0; s < PlayerCount; s++)
                {
                    Pos[s] = 0;
                    stepDone[s] = false;
                    if (!Out[s]) statuses[s].Show("WATCH", PlayerStyle.Tone(s, 0.3f), Palette.Cream, 4f);
                }
            }
            else if (phase == Phase.Play)
            {
                for (int s = 0; s < PlayerCount; s++)
                {
                    waitT[s] = 0;
                    botAt[s] = Random.Range(0.55f, 0.85f);
                    if (!Out[s]) statuses[s].Show("YOUR TURN", Palette.Cream, PlayerStyle.Color(s), 6f);
                }
                Sfx.Play(Sfx.Id.Beep, 0.5f, 1.3f, 0f);
            }
            Refresh();
        }

        protected override void Tick(float dt)
        {
            switch (State)
            {
                case Phase.Ready:
                case Phase.Pause:
                    if ((phaseT -= dt) <= 0) Enter(Phase.Watch, 0);
                    break;
                case Phase.Watch:
                    PlayTune(dt);
                    break;
                case Phase.Play:
                    for (int s = 0; s < PlayerCount && State == Phase.Play && !Done; s++)
                    {
                        if (Out[s] || stepDone[s]) continue;
                        if (levels[s] == SeatLevels.Bot) { BotStep(s, dt); continue; }
                        waitT[s] += dt;
                        if (waitT[s] >= Timeout(s)) Slip(s, -1);
                    }
                    break;
                case Phase.Between:
                    if ((phaseT -= dt) <= 0)
                    {
                        if (Round >= MaxRounds) Finish(Scores);
                        else StartRound();
                    }
                    break;
            }
        }

        /// <summary>The WATCH part: light and sound each note of the tune in turn on every board.</summary>
        void PlayTune(float dt)
        {
            float elapsed = Length * (NoteOn + NoteOff) + 0.15f - phaseT;
            phaseT -= dt;
            float slot = NoteOn + NoteOff;
            int k = Mathf.FloorToInt(elapsed / slot);
            float into = elapsed - k * slot;
            int note = k < Length && into < NoteOn ? k : -1;
            if (note != litNote)
            {
                litNote = note;
                int tile = note >= 0 ? Tune[note] : -1;
                if (tile >= 0) PlayTone(tile, PlayerCount > 1 ? 0.8f : 0.9f);
                for (int s = 0; s < PlayerCount; s++)
                    for (int t = 0; t < Tiles; t++)
                        tiles[s][t].SetOn(t == tile, levels[s] == SeatLevels.Pro ? NoteOn * 0.4f : -1f);
            }
            if (phaseT <= 0)
            {
                litNote = -1;
                for (int s = 0; s < PlayerCount; s++)
                    for (int t = 0; t < Tiles; t++) tiles[s][t].SetOn(false, -1f);
                Enter(Phase.Play, 0);
            }
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (levels[player] == SeatLevels.Bot) return;
            int tile = TileAt(player, screenPos);
            if (tile >= 0) Press(player, tile);
        }

        /// <summary>The tile under a screen point on a seat's board, or -1 (in the board's own space,
        /// so the 180° zones need nothing special; the gaps between tiles count as the nearest tile).</summary>
        int TileAt(int player, Vector2 screenPos)
        {
            var rt = boardRTs[player];
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, screenPos, null, out var local)) return -1;
            var r = rt.rect;
            if (r.width <= 0 || !r.Contains(local)) return -1;
            int c = local.x < r.center.x ? 0 : 1;
            int row = local.y > r.center.y ? 0 : 1;
            return row * 2 + c;
        }

        /// <summary><paramref name="player"/> taps <paramref name="tile"/>. Public for tests.</summary>
        public void Press(int player, int tile)
        {
            if (Done) return;
            var v = tiles[player][tile];
            if (Out[player] || State != Phase.Play || stepDone[player])
            {
                // Out, or done for this step: the tile still answers, quietly (practice), but nothing
                // counts. While the tune is playing a tap does nothing, so it can't muddle the tune.
                if (State != Phase.Watch && (Out[player] || State == Phase.Between || stepDone[player]))
                {
                    v.Flash(0.16f);
                    PlayTone(tile, 0.25f);
                }
                return;
            }
            if (Tune[Pos[player]] != tile) { Slip(player, tile); return; }
            v.Flash(0.2f);
            PlayTone(tile, PlayerCount > 1 ? 0.55f : 0.9f);
            if (Solo) Haptics.Play(Haptics.Kind.Light);
            Pos[player]++;
            waitT[player] = 0;
            infos[player].Redraw();
            if (Pos[player] >= Length)
            {
                stepDone[player] = true;
                if (Length > bestLen[player]) bestLen[player] = Length;
                if (Solo) Scores[0] = Mathf.Max(Scores[0], Length);
                statuses[player].Show("NICE!", Palette.Good, Palette.Ink, 6f);
                Sfx.Play(Sfx.Id.Correct, PlayerCount > 1 ? 0.5f : 0.8f, 1f + 0.04f * Mathf.Min(Length, 12), 0f);
                Burst(player, boardRTs[player], 8, Fx.HitStars, UIParticles.Kind.Star, 520, 20, 0.5f);
                CheckStepOver();
            }
        }

        /// <summary>A wrong tile (or -1: too slow). With lives to spare it costs one; otherwise you're out.</summary>
        void Slip(int s, int tile)
        {
            slips[s]++;
            Sfx.Play(Sfx.Id.Wrong, 0.8f);
            if (levels[s] != SeatLevels.Bot) Haptics.Play(Haptics.Kind.Error);   // a bot's slip never buzzes the humans' phone
            Shake(s, 12f);
            if (tile >= 0) tiles[s][tile].Flash(0.2f);
            Lives[s]--;
            infos[s].Redraw();
            if (Lives[s] > 0)
            {
                if (Solo)
                {
                    // Solo: the same tune plays again.
                    statuses[s].Show(tile < 0 ? "TOO SLOW!" : "OOPS!", Palette.Bad, Palette.Cream, 6f);
                    Enter(Phase.Pause, 1.1f);
                    return;
                }
                // KID: show the right tile, then start the tune again from its first note.
                tiles[s][Tune[Pos[s]]].Flash(0.5f);
                Pos[s] = 0;
                waitT[s] = 0;
                statuses[s].Show("TRY AGAIN!", Palette.Orange, Palette.Cream, 6f);
                infos[s].Redraw();
                return;
            }
            if (Solo)
            {
                statuses[0].Show("GAME OVER", Palette.Bad, Palette.Cream, 6f);
                Finish(Scores);
                return;
            }
            Out[s] = true;
            statuses[s].Hide();
            stickers[s].Show("OUT", Palette.Bad, Palette.Cream, 9f);
            scrims[s].gameObject.SetActive(true);
            Sfx.Play(Sfx.Id.Whack, 0.6f, 0.7f);
            CheckStepOver();
        }

        /// <summary>When every seat still in has finished the tune or slipped out, settle the step.</summary>
        void CheckStepOver()
        {
            if (State != Phase.Play || Done) return;
            for (int s = 0; s < PlayerCount; s++)
                if (!Out[s] && !stepDone[s]) return;
            if (Solo)
            {
                Length = Mathf.Min(Length + 1, TuneLength);
                if (Scores[0] >= TuneLength) { Finish(Scores); return; }
                Enter(Phase.Pause, 0.8f);
                return;
            }
            int alive = 0, last = -1;
            for (int s = 0; s < PlayerCount; s++) if (!Out[s]) { alive++; last = s; }
            if (alive == 1) { WinRound(last); return; }
            if (alive == 0)
            {
                // Everyone slipped on the same step: whoever got furthest into it takes the round.
                int best = -1;
                bool tie = false;
                for (int s = 0; s < PlayerCount; s++)
                {
                    if (best < 0 || Pos[s] > Pos[best]) { best = s; tie = false; }
                    else if (Pos[s] == Pos[best]) tie = true;
                }
                WinRound(tie ? -1 : best);
                return;
            }
            // Two or more still in: the tune grows, or at the cap it speeds up.
            if (Length < CapLength) Length++;
            else
            {
                speedUp = Mathf.Max(0.45f, speedUp * 0.85f);
                if (++capSteps > 8) { WinRound(-1); return; }   // they're all too good: call it a draw
            }
            Enter(Phase.Pause, 0.7f);
        }

        void WinRound(int seat)
        {
            RoundWinner = seat;
            State = Phase.Between;
            phaseT = 2.2f;
            for (int s = 0; s < PlayerCount; s++)
            {
                stickers[s].Hide();
                if (s == seat) statuses[s].Show("ROUND WON!", Palette.Gold, Palette.Ink, 8f);
                else statuses[s].Show(seat < 0 ? "NOBODY WINS" : $"{PlayerStyle.Name(seat)} WINS", PlayerStyle.Tone(s, 0.3f), Palette.Cream, 4f);
            }
            if (seat < 0) { Sfx.Play(Sfx.Id.Beep, 0.8f, 0.8f, 0f); Refresh(); return; }
            Scores[seat]++;
            Sfx.Play(Sfx.Id.Golden, 0.9f);
            Haptics.Play(Haptics.Kind.Medium);
            Burst(seat, boardRTs[seat], 24, Palette.Confetti, UIParticles.Kind.Confetti, 820, 24, 1f, 900);
            var zone = Zones[seat];
            Fx.FloatText(this, zone, (Vector2)zone.InverseTransformPoint(boardRTs[seat].position), "+1", Palette.Gold, Compact ? 58 : 76, 70f);
            Refresh();
            if (Scores[seat] >= Target) Finish(Scores);
        }

        // ── Bots ────────────────────────────────────────────────────────────────────────
        // A bot taps the tune back at a human pace, and slips more often as the tune grows.
        void BotStep(int s, float dt)
        {
            botAt[s] -= dt;
            if (botAt[s] > 0) return;
            botAt[s] = Random.Range(0.32f, 0.6f);
            int right = Tune[Pos[s]];
            if (Random.value < 0.012f * Length / speedUp)   // a sped-up tune (speedUp < 1) trips it up more
            {
                int wrong = (right + Random.Range(1, Tiles)) % Tiles;
                Press(s, wrong);
            }
            else Press(s, right);
        }

        void Refresh()
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                headers[i].SetScore(Scores[i]);
                if (!Done && !Solo) headers[i].SetToGo(Target - Scores[i] == 1 ? 1 : 0);
                infos[i].Redraw();
            }
        }

        // ── Sound ───────────────────────────────────────────────────────────────────────
        // Four soft bell notes on a pentatonic scale (C, D, E, G), made at startup like every other
        // sound in the game: a sine with a quickly fading overtone, so they chime rather than buzz.

        static AudioClip[] tones;
        static readonly float[] ToneHz = { 523.25f, 587.33f, 659.25f, 783.99f };

        void PlayTone(int tile, float volume)
        {
            if (!Sfx.SoundOn || voice == null) return;
            // In the Editor, statics outlive a Play-mode restart while the clips are destroyed: rebuild then.
            if (tones == null || tones[0] == null)
            {
                tones = new AudioClip[Tiles];
                for (int t = 0; t < Tiles; t++) tones[t] = MakeTone(ToneHz[t], $"echo{t}");
            }
            voice.PlayOneShot(tones[tile], volume * 0.8f);
        }

        static AudioClip MakeTone(float hz, string name)
        {
            const int rate = 44100;
            const float seconds = 0.7f;
            int n = (int)(seconds * rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float body = Mathf.Sin(2 * Mathf.PI * hz * t) * Mathf.Exp(-t * 5.5f);
                float shine = Mathf.Sin(2 * Mathf.PI * hz * 2.01f * t) * Mathf.Exp(-t * 14f) * 0.35f;
                float strike = Mathf.Sin(2 * Mathf.PI * hz * 4.2f * t) * Mathf.Exp(-t * 60f) * 0.15f;
                float attack = Mathf.Clamp01(t / 0.004f);
                d[i] = (body + shine + strike) * attack * 0.42f;
            }
            int fade = rate / 200;   // 5 ms fade out, so the end never clicks
            for (int i = 0; i < fade; i++) d[n - 1 - i] *= i / (float)fade;
            var clip = AudioClip.Create(name, n, 1, rate, false);
            clip.SetData(d, 0);
            return clip;
        }

        // ── Drawing ─────────────────────────────────────────────────────────────────────

        /// <summary>Under the tiles: one dot per note of this step (filled as you tap them right) and,
        /// for seats with lives, a little heart per life left.</summary>
        void PaintInfo(Painter p, Rect r, int seat)
        {
            if (Tune == null) return;
            var ink = PlayerStyle.Tone(seat, 0.35f);
            int lives = MaxLives(seat);
            float livesW = lives > 1 ? r.height * 0.5f * lives : 0f;
            float maxD = r.height * 0.28f;
            float avail = r.width - livesW - (lives > 1 ? r.height * 0.4f : 0f);
            float d = Mathf.Min(maxD, avail / (Length * 1.6f));
            float rowW = Length * d * 1.6f;
            float x0 = r.center.x - (rowW + (lives > 1 ? livesW + r.height * 0.4f : 0f)) / 2 + d * 0.8f;
            float y = r.center.y;
            bool showDone = State == Phase.Play || State == Phase.Pause || State == Phase.Between;
            for (int k = 0; k < Length; k++)
            {
                bool done = showDone && (k < Pos[seat] || stepDone[seat]);
                p.Circle(new Vector2(x0 + k * d * 1.6f, y), d * 0.5f, done ? Palette.Cream : ink);
            }
            if (lives <= 1) return;
            float hx = x0 + rowW + r.height * 0.4f;
            for (int k = 0; k < lives; k++)
                Heart(p, new Vector2(hx + k * r.height * 0.5f, y), r.height * 0.2f, k < Lives[seat] ? Palette.Bad : ink);
        }

        static void Heart(Painter p, Vector2 c, float s, Color col)
        {
            p.Circle(c + new Vector2(-s * 0.48f, s * 0.2f), s * 0.52f, col);
            p.Circle(c + new Vector2(s * 0.48f, s * 0.2f), s * 0.52f, col);
            p.Polygon(new[] { c + new Vector2(-s * 0.98f, s * 0.08f), c + new Vector2(s * 0.98f, s * 0.08f), c + new Vector2(0, -s * 0.95f) }, col);
        }

        // ── Results ─────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (bestLen == null || seat < 0 || seat >= bestLen.Length) return null;
            string who = levels[seat] == SeatLevels.Bot ? "Bot · " : "";
            string slipText = slips[seat] == 1 ? "1 slip" : $"{slips[seat]} slips";
            return bestLen[seat] == 0 ? $"{who}{slipText}" : $"{who}longest tune {bestLen[seat]} · {slipText}";
        }

        /// <summary>PERFECT PITCH (longest tune) and COOL HEAD (fewest slips), to different seats.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (bestLen == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int pitch = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (bestLen[s] > 0 && (pitch < 0 || bestLen[s] > bestLen[pitch])) pitch = s;
                if (pitch >= 0) list.Add((pitch, "PERFECT PITCH"));
                int cool = -1;
                for (int s = 0; s < PlayerCount; s++)
                    if (s != pitch && bestLen[s] > 0 && (cool < 0 || slips[s] < slips[cool])) cool = s;
                if (cool >= 0) list.Add((cool, "COOL HEAD"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        // ── Card and help pictures ──────────────────────────────────────────────────────

        /// <summary>The game card: the four tiles, the hexagon lit up and chiming.</summary>
        public static void Card(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height) * 0.78f;
            var c = r.center - new Vector2(s * 0.06f, 0);
            float t = s * 0.46f;
            for (int k = 0; k < Tiles; k++)
            {
                var at = c + new Vector2(k % 2 == 0 ? -t * 0.54f : t * 0.54f, k < 2 ? t * 0.54f : -t * 0.54f);
                var tile = new Rect(at.x - t / 2, at.y - t / 2, t, t);
                bool lit = k == 1;
                if (lit) p.RoundedRect(new Rect(tile.x - t * 0.08f, tile.y - t * 0.08f, t * 1.16f, t * 1.16f), t * 0.3f, Palette.A(Palette.Cream, 0.6f));
                p.RoundedRect(tile, t * 0.24f, lit ? TileCols[k] : Palette.A(Palette.Ink, 0.22f));
                EchoTileView.Mark(p, tile.center, t * 0.28f, k, lit ? Palette.Cream : Palette.A(Palette.Ink, 0.3f));
            }
            // Sound arcs off the lit tile.
            var from = c + new Vector2(t * 1.15f, t * 0.54f);
            for (int k = 0; k < 2; k++)
                p.Polyline(Painter.EllipsePoints(from, t * (0.18f + 0.16f * k), t * (0.24f + 0.2f * k), -0.9f, 0.9f, 10), s * 0.035f, Palette.Cream);
        }

        /// <summary>Help row: one tile of each kind, small, in a row.</summary>
        public static void TilesIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            float t = s * 0.36f;
            for (int k = 0; k < Tiles; k++)
            {
                var at = r.center + new Vector2((k % 2 == 0 ? -1 : 1) * t * 0.56f, (k < 2 ? 1 : -1) * t * 0.56f);
                p.RoundedRect(new Rect(at.x - t / 2, at.y - t / 2, t, t), t * 0.24f, TileCols[k]);
                EchoTileView.Mark(p, at, t * 0.28f, k, Palette.Cream);
            }
        }

        /// <summary>Help row: a red OUT sticker.</summary>
        public static void OutIcon(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            p.RotRect(c, new Vector2(s * 0.86f, s * 0.42f), -0.14f, Palette.Bad);
            p.Line(c + new Vector2(-s * 0.12f, -s * 0.12f), c + new Vector2(s * 0.12f, s * 0.12f), s * 0.08f, Palette.Cream);
            p.Line(c + new Vector2(-s * 0.12f, s * 0.12f), c + new Vector2(s * 0.12f, -s * 0.12f), s * 0.08f, Palette.Cream);
        }
    }

    /// <summary>
    /// One Echo tile: a soft square in a darker tone of the zone with its mark (diamond, hexagon,
    /// flower or ring) in a darker tone still. Lit, it turns its own bright colour with a white mark,
    /// a white glow around it, and swells a little.
    /// </summary>
    public class EchoTileView : ShapeGraphic
    {
        public int Tile;
        public Color Idle, IdleMark, Lit;
        bool on;
        float onFor = -1f;   // PRO: the tile only flickers for this long (game time); -1: while on
        float flash;         // a tap's short light (seconds left)
        float lit;           // 0..1 shown

        protected override void Awake() { base.Awake(); Paint = Draw; }

        /// <summary>Light it (the tune playing). <paramref name="flicker"/> &gt; 0 turns it off again after that long.</summary>
        public void SetOn(bool value, float flicker)
        {
            on = value;
            onFor = value ? flicker : -1f;
        }

        /// <summary>A short light for a tap.</summary>
        public void Flash(float seconds) => flash = Mathf.Max(flash, seconds);

        void Update()
        {
            if (onFor > 0 && (onFor -= Time.deltaTime) <= 0) on = false;
            if (flash > 0) flash -= Time.unscaledDeltaTime;
            float target = on || flash > 0 ? 1f : 0f;
            if (Mathf.Approximately(lit, target)) return;
            lit = Mathf.MoveTowards(lit, target, Time.unscaledDeltaTime * (target > lit ? 16f : 6f));
            transform.localScale = Vector3.one * (1f + 0.07f * lit);
            Redraw();
        }

        void Draw(Painter p, Rect r)
        {
            float rad = r.width * 0.22f;
            if (lit > 0.01f)
            {
                float g = r.width * 0.07f * lit;
                p.RoundedRect(new Rect(r.x - g, r.y - g, r.width + g * 2, r.height + g * 2), rad + g, Palette.A(Palette.Cream, 0.55f * lit));
            }
            p.RoundedRect(r, rad, Color.Lerp(Idle, Lit, lit));
            Mark(p, r.center, r.width * 0.24f, Tile, Color.Lerp(IdleMark, Palette.Cream, lit));
        }

        static readonly List<Vector2> markBuf = new List<Vector2>(8);

        /// <summary>A tile's mark, <paramref name="s"/> its half-size: 0 diamond, 1 hexagon, 2 flower, 3 ring.</summary>
        public static void Mark(Painter p, Vector2 c, float s, int tile, Color col)
        {
            switch (tile)
            {
                case 0:
                    markBuf.Clear();
                    markBuf.Add(c + new Vector2(0, s * 1.15f)); markBuf.Add(c + new Vector2(s * 0.8f, 0));
                    markBuf.Add(c + new Vector2(0, -s * 1.15f)); markBuf.Add(c + new Vector2(-s * 0.8f, 0));
                    p.Polygon(markBuf, col, c);
                    break;
                case 1:
                    markBuf.Clear();
                    for (int k = 0; k < 6; k++)
                    {
                        float a = Mathf.PI / 6 + k * Mathf.PI / 3;
                        markBuf.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s);
                    }
                    p.Polygon(markBuf, col, c);
                    break;
                case 2:
                    for (int k = 0; k < 4; k++)
                    {
                        float a = k * Mathf.PI / 2;
                        p.Circle(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * 0.5f, s * 0.5f, col);
                    }
                    p.Circle(c, s * 0.5f, col);
                    break;
                default:
                    p.Annulus(c, s * 0.72f, s * 0.48f, col);
                    break;
            }
        }
    }
}
