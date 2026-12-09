using System.Collections.Generic;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Whack-a-Mole for 1–4 players.
    ///
    /// Every board gets the *same* pop-up sequence, so in multiplayer the fastest hands win,
    /// not the luckiest board. Moles wear a hard hat in one player's colour:
    /// your colour +1 · anyone else's −1 · grey decoy hat (solo) −2 · golden mole +3 · bomb −2 ·
    /// steel helmet (two bops) +2 · white visitor's hat (multiplayer) −2 ·
    /// masked mischief mole (multiplayer) +1, and the first to bop it sends a bomb to the leader's board.
    /// Any seat can be a BOT: the phone plays it, as well as the difficulty slider says.
    /// Hat colours come out of a shuffled bag, so every seat gets the same number of its own moles.
    /// First to <see cref="Target"/> wins; if the 60 s run out, the highest score wins.
    /// Solo is a race: the best is the fastest time to <see cref="Target"/>.
    /// </summary>
    public partial class WhackAMoleGame : MiniGame
    {
        const float TickLength = 0.1f;
        const int PlayTicks = 600;       // 60s backstop
        public const int SoloTarget = 20;
        public const int TeamTarget = 40;   // a team scores about twice as fast (both colours count, two players)
        /// <summary>The points to win: each player's own score, or in 2v2 the team's.</summary>
        public int Target => teams ? TeamTarget : SoloTarget;
        bool teams;

        public int[] Scores { get; private set; }
        /// <summary>What each seat's HUD shows: their own score, or in 2v2 their team's total.</summary>
        int[] shown;
        protected override int[] HudScores => teams ? shown : Scores;

        public override int TeamOf(int seat) => teams ? (seat < 2 ? 0 : 1) : -1;   // bottom pair vs top pair
        int TeamScore(int seat)
        {
            int t = TeamOf(seat), sum = 0;
            for (int q = 0; q < PlayerCount; q++) if (TeamOf(q) == t) sum += Scores[q];
            return sum;
        }
        /// <summary>The score that counts for winning: your own, or your team's in 2v2.</summary>
        int RaceScore(int seat) => teams ? TeamScore(seat) : Scores[seat];
        int ShownScore(int seat) => teams ? (shown[seat] = TeamScore(seat)) : Scores[seat];
        public override int ScoreTarget => Target;
        public HoleView[][] Boards { get; private set; }   // [player][hole]
        public int TicksLeft = PlayTicks;
        /// <summary>Whole seconds left, as the timer pill shows them.</summary>
        public int SecsLeft => Mathf.CeilToInt(TicksLeft / 10f);
        /// <summary>The last 10 seconds: they tick and the timer pill lights up (a puppet takes the host's word).</summary>
        public bool Hurry => Puppet ? puppetHurry : Begun && SecsLeft <= 10;

        ZoneHeader[] headers;
        float acc;
        int lastSecond = -1;
        int shownSecs = -1;
        bool shownHurry;
        Color[][] missCols, wrongCols;              // per player, built once (Burst keeps no reference)
        readonly List<int> freeSlots = new List<int>(9);
        readonly List<int> ownerBag = new List<int>(20);
        float finishSeconds = -1;
        int[] streaks;
        int[] levels;   // per seat: SeatLevels.Normal / Kid / Pro
        // Round stats per seat, for the results: every tap, good bops, bad bops, bombs, golds, best streak.
        int[] taps, good, bad, bombsHit, golds, bestStreak;
        // Bots: game time, and per bot seat and hole, when the bot will bop what's there (-1: leave it).
        float clock;
        float[][] botAt;
        bool anyBot;
        float lastProgress;

        public override string BestKeySuffix =>
            PlayerCount == 1 && levels != null && levels[0] != SeatLevels.Normal ? "." + SeatLevels.Tag(levels[0]).ToLowerInvariant() : "";

        /// <summary>How long a critter stays up on a seat's board, relative to normal.</summary>
        float TtlScale(int seat) => levels[seat] == SeatLevels.Kid ? 1.5f : levels[seat] == SeatLevels.Pro ? 0.75f : 1f;

        /// <summary>Points for this seat: a KID never loses points.</summary>
        int PointsFor(int player, Icons.Critter k, int team)
        {
            int pts = PointsFor2(k, team, player);
            return levels[player] == SeatLevels.Kid && pts < 0 ? 0 : pts;
        }

        // One phone, many hands: with two or more people playing, ordinary hits stay quiet and only the
        // big moments buzz (gold, bombs, wrong hats), at most one buzz every 0.15 s.
        float lastBuzz = -1f;
        bool Quiet => humans > 1;
        int humans;
        bool CanBuzz(int player, bool big)
        {
            if (levels[player] == SeatLevels.Bot || (Quiet && !big)) return false;
            if (Quiet && Time.unscaledTime - lastBuzz < 0.15f) return false;
            lastBuzz = Time.unscaledTime;
            return true;
        }
        void Buzz(int player, Haptics.Kind k, bool big = false) { if (CanBuzz(player, big)) Haptics.Play(k); }
        void Buzz2(int player, Haptics.Kind k, bool big = false) { if (CanBuzz(player, big)) Haptics.Double(this, k); }

        /// <summary>The first to bop a mischief mole sends a bomb to the leader (the highest score among
        /// everyone else), popping into an empty hole on their board only. The mischief mole is gone from
        /// every other board, so it's one bomb per mischief mole.</summary>
        void SendBomb(int from, int hole)
        {
            for (int q = 0; q < Boards.Length; q++)
            {
                if (q == from || hole < 0) continue;
                var o = Boards[q][hole];
                if (o.Up && !o.Hit && o.Kind == Icons.Critter.Mischief)
                {
                    o.Duck(0.12f, grace: false);   // taken: no late bop
                    Observer?.Duck(q, hole, false);
                }
            }
            if (Done) return;
            int target = -1, ties = 0;
            for (int q = 0; q < PlayerCount; q++)
            {
                if (q == from || (teams && TeamOf(q) == TeamOf(from))) continue;
                if (target < 0 || Scores[q] > Scores[target]) { target = q; ties = 1; }
                else if (Scores[q] == Scores[target] && Random.Range(0, ++ties) == 0) target = q;
            }
            if (target < 0) return;
            var board = Boards[target];
            var free = freeSlots;
            free.Clear();
            for (int h = 0; h < 9; h++)
                if (!board[h].Up && !board[h].Visible) free.Add(h);
            if (free.Count == 0) return;
            int slot = free[Random.Range(0, free.Count)];
            int ttl = Mathf.Max(5, Mathf.RoundToInt((18 - 8 * lastProgress) * Speed * TtlScale(target)));
            board[slot].PopUp(Icons.Critter.Bomb, ttl, -1);
            Observer?.Pop(target, slot, Icons.Critter.Bomb, -1, ttl);
            Observer?.Bomb(from, target);
            PlanBot(target, slot);
            PlayBomb(from, target);
        }

        /// <summary>The bomb's whoosh and the two banners, on the boards this phone shows.</summary>
        void PlayBomb(int from, int target)
        {
            if (Shows(from) || Shows(target))
            {
                Sfx.Play(Sfx.Id.Whoosh, 0.6f, 1.3f);
                Sfx.Play(Sfx.Id.Fuse, 0.7f);
            }
            if (Shows(target))
            {
                var tz = Zones[target];
                Fx.FloatText(this, tz, tz.rect.center - new Vector2(0, tz.rect.height * 0.37f), $"BOMB FROM {PlayerStyle.Name(from)}!", Palette.Cream, Compact ? 38 : 46, 30f, 1.3f);
            }
            if (Shows(from))
            {
                var fz = Zones[from];
                Fx.FloatText(this, fz, fz.rect.center - new Vector2(0, fz.rect.height * 0.37f), $"BOMB SENT TO {PlayerStyle.Name(target)}!", Palette.Cream, Compact ? 34 : 40, 30f, 1.1f);
            }
        }

        // ── Bots ────────────────────────────────────────────────────────────────────────
        // A bot sees each critter as it pops, decides (by the difficulty slider) whether to go for it,
        // and bops after a human-ish reaction time. It makes real mistakes, so an Easy bot is beatable.
        float BotReact => Difficulty switch { 0 => 0.72f, 2 => 0.42f, _ => 0.55f };
        float BotJitter => Difficulty switch { 0 => 0.2f, 2 => 0.1f, _ => 0.15f };
        float BotHitGood => Difficulty switch { 0 => 0.7f, 2 => 0.93f, _ => 0.85f };
        float BotHitWrong => Difficulty switch { 0 => 0.15f, 2 => 0.03f, _ => 0.08f };
        float BotHitBomb => Difficulty switch { 0 => 0.08f, 2 => 0.01f, _ => 0.04f };

        void PlanBot(int p, int hole)
        {
            if (levels == null || levels[p] != SeatLevels.Bot) return;
            var hv = Boards[p][hole];
            float chance = hv.Kind switch
            {
                Icons.Critter.Bomb => BotHitBomb,
                Icons.Critter.Visitor => BotHitWrong,
                Icons.Critter.Mole => PointsFor2(Icons.Critter.Mole, hv.Team, p) > 0 ? BotHitGood : BotHitWrong,   // own (or, in 2v2, a teammate's) colour
                _ => BotHitGood,   // golden, steel, mischief
            };
            botAt[p][hole] = Random.value < chance ? clock + BotReact + Random.Range(-BotJitter, BotJitter) : -1;
        }

        void BotStep(float dt)
        {
            clock += dt;
            for (int p = 0; p < PlayerCount && !Done; p++)
            {
                if (levels[p] != SeatLevels.Bot) continue;
                var plan = botAt[p];
                for (int h = 0; h < 9 && !Done; h++)
                {
                    if (plan[h] < 0 || clock < plan[h]) continue;
                    plan[h] = -1;
                    var hv = Boards[p][h];
                    if (!hv.Whackable) continue;   // it got away (or was taken): no tap, so no miss
                    WhackHole(p, hv);
                    // A cracked steel helmet: the bot goes straight back for the second bop.
                    if (!Done && hv.Kind == Icons.Critter.Steel && hv.Dents == 1 && hv.Whackable)
                        plan[h] = clock + 0.18f + Random.Range(0f, 0.12f);
                }
            }
        }

        static readonly Color[] steelSparks = { Palette.Hex(0xC9D1DE), Palette.Cream, Palette.Hex(0xFFE7A0) };

        public override string RoundStatLine(int seat)
        {
            if (Puppet) return puppetStats != null && seat >= 0 && seat < puppetStats.Length ? puppetStats[seat] : null;
            if (taps == null || seat < 0 || seat >= taps.Length) return null;
            if (taps[seat] == 0) return levels[seat] == SeatLevels.Bot ? "Bot · no bops" : "No bops";
            int pct = Mathf.RoundToInt(100f * good[seat] / taps[seat]);
            string line = $"{pct}% hits · best ×{bestStreak[seat]}";
            if (golds[seat] > 0) line += $" · {golds[seat]} gold";
            return line;
        }

        /// <summary>Up to three fun awards, each to a different player where possible, so the losers
        /// get one too: SHARPEST (accuracy), ON FIRE (longest streak), GOLD DIGGER, BOMB MAGNET.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (Puppet) return puppetAwards;
                if (taps == null || PlayerCount < 2) return null;
                int n = PlayerCount;
                var given = new bool[n];
                var list = new List<(int, string)>(3);
                float Acc(int s) => taps[s] >= 4 ? (float)good[s] / taps[s] : -1f;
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
                Give("SHARPEST", Acc, 0.5f);
                Give("ON FIRE", s => bestStreak[s], 3);
                Give("GOLD DIGGER", s => golds[s], 1);
                Give("BOMB MAGNET", s => bombsHit[s], 1);
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        public override bool BestIsTime => true;
        public override float RoundSeconds => finishSeconds;

        /// <summary>A tap just outside every hole still whacks the nearest whackable mole within this
        /// distance (in hole sizes). The gaps between holes are ~0.22 hole widths across and ~0.3 hole
        /// heights down, so this covers most of a gap and nearest-wins settles the rest.</summary>
        const float NearMissPad = 0.2f;
        const float KidNearMissPad = 0.4f;   // KID seats: taps further from a mole still count

        // Hole centres as fractions of the board (x right, y up), row by row from the top.
        static readonly Vector2[] Spots =
        {
            new Vector2(0.17f, 0.84f), new Vector2(0.50f, 0.79f), new Vector2(0.83f, 0.86f),
            new Vector2(0.18f, 0.49f), new Vector2(0.52f, 0.47f), new Vector2(0.84f, 0.53f),
            new Vector2(0.20f, 0.15f), new Vector2(0.53f, 0.18f), new Vector2(0.83f, 0.14f),
        };
        static readonly Vector2 HoleHalf = new Vector2(0.135f, 0.13f);

        int PointsFor2(Icons.Critter k, int team, int player) =>
            teams && k == Icons.Critter.Mole && team >= 0 && TeamOf(team) == TeamOf(player) ? 1 : Points(k, team, player);   // team >= 0: TeamOf(-2) would read as team 0

        public static int Points(Icons.Critter k, int team, int player) => k switch
        {
            Icons.Critter.Golden => 3,
            Icons.Critter.Bomb => -2,
            Icons.Critter.Steel => 2,
            Icons.Critter.Visitor => -2,
            Icons.Critter.Mischief => 1,
            _ => team == player ? 1 : team == -2 ? -2 : -1,   // grey decoys (solo) cost 2, so tapping everything doesn't pay
        };

        float Speed => Difficulty switch { 0 => 1.35f, 2 => 0.75f, _ => 1f };   // time-on-screen multiplier

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                Scores = new int[PlayerCount];
                shown = new int[PlayerCount];
                teams = NetTeams ?? (PlayerCount == 4 && AppRoot.Instance != null && AppRoot.Instance.Teams);
                streaks = new int[PlayerCount];
                taps = new int[PlayerCount]; good = new int[PlayerCount]; bad = new int[PlayerCount];
                bombsHit = new int[PlayerCount]; golds = new int[PlayerCount]; bestStreak = new int[PlayerCount];
                levels = new int[PlayerCount];
                for (int s = 0; s < PlayerCount; s++) levels[s] = NetLevels != null ? NetLevels[s] : SeatLevels.Get(s, PlayerCount);
                botAt = new float[PlayerCount][];
                for (int s = 0; s < PlayerCount; s++)
                {
                    botAt[s] = new float[9];
                    for (int h = 0; h < 9; h++) botAt[s][h] = -1;
                    if (levels[s] == SeatLevels.Bot) anyBot = true;
                    else if (PlaysHere(s)) humans++;   // Wi-Fi: only the hands on this phone
                }
                Boards = new HoleView[PlayerCount][];
                Huds = headers = new ZoneHeader[PlayerCount];
                missCols = new Color[PlayerCount][];
                wrongCols = new Color[PlayerCount][];
            }

            // Single player: the header shares the top-left corner with the close button.
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, hasTarget: true, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);
            if (ViewSeat >= 0 && i == ViewSeat)
            {
                // Wi-Fi: everyone else's scores sit just above this phone's own header.
                strip = ScoreStrip.Create(zone, PlayerCount, i);
                strip.Root.anchoredPosition = new Vector2(0, headerH + 4);
                ShowDroppedFaces();
            }
            if (ViewSeat >= 0) headerH += ScoreStrip.Height + 8;

            // Holes dug straight into the player's colour, in a loose staggered pattern.
            var area = UI.Rect("BoardArea", zone).Stretch(10, headerH + 4, 10, SoloLayout ? 100 : 44);
            var boardRT = UI.Rect("Board", area);
            var fitter = boardRT.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = SoloLayout ? 0.75f : Compact ? 0.62f : 1.05f;
            var ground = PlayerStyle.Color(i);
            missCols[i] = new[] { Palette.Darken(ground, 0.2f), Palette.Darken(ground, 0.35f) };
            wrongCols[i] = new[] { Palette.Cream, Palette.Darken(ground, 0.3f) };

            // Loosely scattered round holes (same spots on every board, so it stays fair).
            var holes = new HoleView[9];
            for (int h = 0; h < 9; h++)
            {
                var at = Spots[h];
                holes[h] = HoleView.Create(boardRT, ground);
                ((RectTransform)holes[h].transform).Anchor(at - HoleHalf, at + HoleHalf);
            }
            Boards[i] = holes;
        }

        /// <summary>A few faint tone-on-tone pebbles so the ground isn't a blank field.</summary>
        static void PaintSpeckles(Painter p, Rect r, Color ground)
        {
            var rnd = new System.Random(5);
            var c = Palette.Darken(ground, 0.1f);
            for (int k = 0; k < 14; k++)
            {
                var at = new Vector2(r.xMin + (float)rnd.NextDouble() * r.width, r.yMin + (float)rnd.NextDouble() * r.height);
                float s = r.width * (0.012f + 0.02f * (float)rnd.NextDouble());
                p.Ellipse(at, s * 1.4f, s, c);
            }
        }

        protected override void OnStart() => RefreshLabels();

        void RefreshLabels()
        {
            int secs = SecsLeft;
            bool hurry = Hurry;
            // The timer only changes once a second; re-setting it every tick rebuilt its pill mesh 10x/s.
            bool timerChanged = secs != shownSecs || hurry != shownHurry;
            shownSecs = secs;
            shownHurry = hurry;
            for (int i = 0; i < PlayerCount; i++)
            {
                if (timerChanged) headers[i].SetTimer(secs.ToString(), hurry);
                headers[i].SetScore(ShownScore(i));
                if (!Done && Shows(i)) headers[i].SetToGo(Target - RaceScore(i));   // its chip beeps: only the boards shown
            }
            if (hurry && secs != lastSecond && secs > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0f);
            lastSecond = secs;
            HudChanged();
        }

        protected override void Tick(float dt)
        {
            if (Puppet) return;   // a joiner's board only replays what the host sends
            if (anyBot) BotStep(dt);
            if (Done) return;
            acc += dt;
            while (acc >= TickLength && !Done)
            {
                acc -= TickLength;
                Step();
            }
        }

        /// <summary>One 0.1s game tick. Public so tests can drive the game deterministically.</summary>
        public void Step()
        {
            TicksLeft--;
            // Ramp (0 → 1): whichever is further along, the clock or the leader's race to the target.
            // Most rounds end at 20 long before the 60 s clock, so on the clock alone the late-game
            // speed-up hardly ever showed; tied to the leader too, every round builds to its finish.
            float clockRamp = 1f - (float)TicksLeft / PlayTicks;
            int lead = 0;
            for (int s = 0; s < PlayerCount; s++) lead = Mathf.Max(lead, RaceScore(s));
            float progress = Mathf.Max(clockRamp, Mathf.Clamp01((float)lead / Target));
            lastProgress = progress;

            for (int p = 0; p < Boards.Length; p++)
                for (int h = 0; h < 9; h++)
                {
                    var hv = Boards[p][h];
                    if (hv.Up && --hv.Ttl <= 0)
                    {
                        bool escaped = Escaped(p, hv);
                        hv.Duck();
                        Observer?.Duck(p, h, true);
                        if (escaped) PlayEscape(p, hv);
                    }
                }
            Spawn(progress);
            RefreshLabels();

            if (TicksLeft <= 0 || AnyAtTarget()) End();
        }

        /// <summary>One of your own moles got away (checked before it ducks).</summary>
        bool Escaped(int p, HoleView hv) =>
            !hv.Hit && hv.Kind == Icons.Critter.Mole && hv.Team >= 0 && PointsFor2(Icons.Critter.Mole, hv.Team, p) > 0;

        /// <summary>A little puff of dust as an escaped mole sinks, so you notice.</summary>
        void PlayEscape(int p, HoleView hv)
        {
            if (Shows(p)) Burst(p, hv.Rect, 7, missCols[p], UIParticles.Kind.Smoke, 160, 22, 0.5f, -120, 160);
        }

        /// <summary>Ends the round, noting how long it took (scaled time, so a pause doesn't count).</summary>
        void End()
        {
            if (Done) return;
            finishSeconds = (PlayTicks - TicksLeft) * TickLength + acc;
            // Win freeze: everything still up ducks at once and nothing new pops. The bop that won stays
            // up, squashed and dizzy, for the whole win moment.
            for (int p = 0; p < Boards.Length; p++)
                for (int h = 0; h < 9; h++)
                {
                    var hv = Boards[p][h];
                    if (hv.Up && !hv.Hit)
                    {
                        hv.Duck(0.15f);
                        Observer?.Duck(p, h, true);
                    }
                }
            Finish(Scores);
        }

        void SetStreak(int player, int n)
        {
            streaks[player] = n;
            if (n > bestStreak[player]) bestStreak[player] = n;
            headers[player].SetStreak(n);
        }

        /// <summary>Whose hat the next mole wears. A shuffled bag, so over a round every seat is dealt the
        /// same number of its own moles (the old independent roll made the winner mostly a matter of luck).
        /// Each seat goes in three times per bag so the order stays hard to predict in 2P.
        /// Solo: 13 of your colour and 7 grey decoys in every 20.</summary>
        int NextOwner()
        {
            if (ownerBag.Count == 0)
            {
                if (PlayerCount > 1)
                    for (int c = 0; c < 3; c++)
                        for (int s = 0; s < PlayerCount; s++) ownerBag.Add(s);
                else
                    for (int k = 0; k < 20; k++) ownerBag.Add(k < 13 ? 0 : -2);
                for (int k = ownerBag.Count - 1; k > 0; k--)
                {
                    int j = Random.Range(0, k + 1);
                    (ownerBag[k], ownerBag[j]) = (ownerBag[j], ownerBag[k]);
                }
            }
            int last = ownerBag.Count - 1;
            int owner = ownerBag[last];
            ownerBag.RemoveAt(last);
            return owner;
        }

        bool AnyAtTarget()
        {
            for (int s = 0; s < PlayerCount; s++)
                if (RaceScore(s) >= Target) return true;
            return false;
        }

        /// <summary>Pops one critter into the same hole on every board, getting faster over time.</summary>
        void Spawn(float progress)
        {
            float chance = (0.2f + 0.2f * progress) / Speed;   // ~2/s → ~4/s
            int maxUp = 3 + (int)(progress * 2.5f);           // 3 → 5 at once
            if (Random.value >= chance) return;
            foreach (var b in Boards)
            {
                int up = 0;
                foreach (var hv in b)
                    if (hv.Up) up++;
                if (up >= maxUp) return;
            }

            // A hole is free once it is empty on every board. "Empty" means fully sunk, not just ducking:
            // popping into a hole that is still sinking on one board would show the new critter there
            // sooner (it rises from part-way up) and swap the old one's picture mid-animation.
            var free = freeSlots;
            free.Clear();
            for (int h = 0; h < 9; h++)
            {
                bool empty = true;
                foreach (var b in Boards)
                    if (b[h].Up || b[h].Visible) { empty = false; break; }
                if (empty) free.Add(h);
            }
            if (free.Count == 0) return;
            int slot = free[Random.Range(0, free.Count)];

            float roll = Random.value;
            float bombs = Difficulty switch { 0 => 0.08f, 2 => 0.2f, _ => 0.14f };
            // Steel helmets (two bops, +2) and, with company, white-hatted visitors (−2 for anyone).
            float steel = 0.05f, visitors = PlayerCount > 1 ? 0.05f : 0f, mischief = PlayerCount > 1 ? 0.04f : 0f;
            var kind = roll < 0.06f ? Icons.Critter.Golden
                     : roll < 0.06f + bombs ? Icons.Critter.Bomb
                     : roll < 0.06f + bombs + steel ? Icons.Critter.Steel
                     : roll < 0.06f + bombs + steel + visitors ? Icons.Critter.Visitor
                     : roll < 0.06f + bombs + steel + visitors + mischief ? Icons.Critter.Mischief
                     : Icons.Critter.Mole;
            int baseTtl = (int)((18 - 8 * progress) * Speed);   // 1.8s → 1.0s on screen (normal)
            int ttl = kind == Icons.Critter.Golden ? baseTtl * 2 / 3
                    : kind == Icons.Critter.Steel ? baseTtl * 5 / 4   // two bops take a moment longer
                    : baseTtl + Random.Range(-2, 3);
            // Whose mole: any player's colour; alone, your colour or a grey decoy. Only moles draw from the bag.
            int team = kind == Icons.Critter.Mole ? NextOwner() : -1;

            // Golden needs a floor of its own: late on Hard it would get 4 ticks, of which the 0.26 s rise
            // eats most, leaving ~0.15 s fully up. 6 ticks only lifts Hard's late game (Normal ends at 6).
            int minTtl = kind == Icons.Critter.Golden ? 6 : 4;
            for (int p = 0; p < Boards.Length; p++)
            {
                int ticks = Mathf.Max(minTtl, Mathf.RoundToInt(ttl * TtlScale(p)));
                Boards[p][slot].PopUp(kind, ticks, team);
                Observer?.Pop(p, slot, kind, team, ticks);
                PlanBot(p, slot);
            }
            Sfx.Play(Sfx.Id.Pop, 0.45f, kind == Icons.Critter.Golden ? 1.3f : 1f);
            if (kind == Icons.Critter.Bomb) Sfx.Play(Sfx.Id.Fuse, 0.6f);
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (Puppet)
            {
                // A joiner's phone: the host judges the tap; only an obvious miss puffs here at once.
                var tapped = PickHole(player, screenPos);
                if (tapped != null) PuppetTap(tapped);
                return;
            }
            if (levels[player] == SeatLevels.Bot) return;   // the phone is playing this seat
            if (Remote != null && player < Remote.Length && Remote[player]) return;   // played on another phone
            var hv = PickHole(player, screenPos);
            if (hv != null) WhackHole(player, hv);
        }

        /// <summary>The hole a touch is for: the one it lands in, or a whackable one it only just missed.</summary>
        HoleView PickHole(int player, Vector2 screenPos)
        {
            HoleView nearest = null;
            float nearestD = float.MaxValue;
            foreach (var hv in Boards[player])
            {
                // Local point in the hole's own space (handles the 180-degree zones).
                if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(hv.Rect, screenPos, null, out var local)) continue;
                var r = hv.Rect.rect;
                if (r.Contains(local)) return hv;
                if (r.width <= 0 || r.height <= 0) continue;
                // How far outside the hole the tap landed, in hole sizes.
                float dx = Mathf.Max(Mathf.Max(r.xMin - local.x, local.x - r.xMax), 0f) / r.width;
                float dy = Mathf.Max(Mathf.Max(r.yMin - local.y, local.y - r.yMax), 0f) / r.height;
                float d = Mathf.Max(dx, dy);
                if (d < nearestD) { nearestD = d; nearest = hv; }
            }
            // Between holes: a near miss counts only if the nearest hole has a mole up; a tap closer to
            // an empty hole (or out on empty ground) stays inert, as before.
            float pad = levels[player] == SeatLevels.Kid ? KidNearMissPad : NearMissPad;
            return nearest != null && nearestD <= pad && nearest.Whackable ? nearest : null;
        }

        /// <summary>Whack hole <paramref name="hole"/> on <paramref name="player"/>'s board. Public for tests.</summary>
        public void WhackHole(int player, int hole) => WhackHole(player, Boards[player][hole]);

        /// <param name="late">A remote tap the lag judge says landed while it was still up: skip the
        /// <see cref="HoleView.Whackable"/> check (the critter has since started to sink).</param>
        /// <param name="settled">A mischief mole whose race is already decided (or no race is needed).</param>
        /// <param name="claimT">When the tap really happened, lag-corrected (unscaled time); -1 for now.</param>
        void WhackHole(int player, HoleView hv, bool late = false, bool settled = false, double claimT = -1)
        {
            // A second tap on a critter that was just bopped (kids double-tap) isn't a miss: ignore it.
            if (hv.Hit) return;
            bool whackable = late || hv.Whackable;
            // Wi-Fi: a masked mole goes to whoever really bopped it first, once everyone's taps are in.
            if (whackable && !settled && hv.Kind == Icons.Critter.Mischief && RaceOn)
            {
                ClaimMischief(player, hv, claimT);
                return;
            }
            if (!whackable) { MissHole(player, hv); return; }
            taps[player]++;
            if (hv.Kind == Icons.Critter.Steel && hv.Dents == 0)
            {
                // First bop on a steel helmet: clank! It cracks but stays up. No points yet.
                good[player]++;
                hv.Dent();
                PlayDent(player, hv);
                if (Observer != null) Observer.Dent(player, System.Array.IndexOf(Boards[player], hv));
                return;
            }
            int pts = PointsFor(player, hv.Kind, hv.Team);
            Scores[player] += pts;
            if (pts > 0) good[player]++;
            else if (hv.Kind != Icons.Critter.Golden) bad[player]++;
            if (hv.Kind == Icons.Critter.Bomb) bombsHit[player]++;
            if (hv.Kind == Icons.Critter.Golden) golds[player]++;
            SetStreak(player, pts > 0 ? streaks[player] + 1 : 0);
            hv.Whack();
            for (int q = 0; q < PlayerCount; q++)
                if (q == player || (teams && TeamOf(q) == TeamOf(player))) headers[q].SetScore(ShownScore(q));
            PlayHit(player, hv, pts);
            int hole = System.Array.IndexOf(Boards[player], hv);
            Observer?.Whack(player, hole, hv.Kind, hv.Team, pts);
            HudChanged();
            if (pts == 0) return;
            if (hv.Kind == Icons.Critter.Mischief) SendBomb(player, hole);

            // First to the target wins on the tap that gets there, not at the next 0.1 s tick
            // (where a second player could still catch up or overtake inside the same tick).
            if (RaceScore(player) >= Target) End();
        }

        /// <summary>A tap that hit nothing: it counts as a tap, breaks the streak and puffs dirt.</summary>
        void MissHole(int player, HoleView hv)
        {
            taps[player]++;
            SetStreak(player, 0);
            PlayMiss(player, hv);
            if (Observer != null) Observer.Miss(player, System.Array.IndexOf(Boards[player], hv));
            HudChanged();
        }

        /// <summary>A tap on an empty hole: a little puff of dirt.</summary>
        void PlayMiss(int player, HoleView hv)
        {
            if (!Shows(player)) return;
            Sfx.Play(Sfx.Id.Miss, 0.7f);
            Burst(player, hv.Rect, 5, missCols[player], UIParticles.Kind.Circle, 260, 14, 0.35f, 900, 160);
        }

        /// <summary>The clank of a first bop on a steel helmet.</summary>
        void PlayDent(int player, HoleView hv)
        {
            if (!Shows(player)) return;
            Sfx.Play(Sfx.Id.Clank, 0.8f);
            Buzz(player, Haptics.Kind.Light);
            Burst(player, hv.CritterRect, 6, steelSparks, UIParticles.Kind.Star, 420, 16, 0.35f);
            Shake(player, 4f);
        }

        /// <summary>The sounds, buzz, particles and floating points of a bop worth <paramref name="pts"/>.
        /// Shared by the real game and a joiner's replay of it.</summary>
        void PlayHit(int player, HoleView hv, int pts)
        {
            if (!Shows(player)) return;
            var at = hv.CritterRect;
            var zone = Zones[player];
            var local = (Vector2)zone.InverseTransformPoint(hv.Rect.position) + new Vector2(0, hv.Rect.rect.height * 0.15f);

            if (pts == 0)
            {
                // A KID tapped a bomb or someone else's mole: no points lost, just a soft "oops".
                Sfx.Play(hv.Kind == Icons.Critter.Bomb ? Sfx.Id.Miss : Sfx.Id.Wrong, 0.5f);
                Burst(player, hv.Kind == Icons.Critter.Bomb ? hv.Rect : at, 10, hv.Kind == Icons.Critter.Bomb ? Fx.SmokeCols : wrongCols[player],
                    hv.Kind == Icons.Critter.Bomb ? UIParticles.Kind.Smoke : UIParticles.Kind.Circle, 260, 20, 0.5f, -150);
                return;
            }

            switch (hv.Kind)
            {
                case Icons.Critter.Bomb:
                    Sfx.Play(Sfx.Id.Boom);
                    Buzz(player, Haptics.Kind.Heavy, true);
                    Burst(player, hv.Rect, 24, Fx.Fire, UIParticles.Kind.Circle, 700, 26, 0.55f, 300);
                    Burst(player, hv.Rect, 10, Fx.SmokeCols, UIParticles.Kind.Smoke, 220, 30, 0.9f, -200);
                    Fx.Layer?.Ring(hv.Rect.position, Palette.Bad, hv.Rect.rect.width * 0.9f, 0.4f);
                    Fx.Flash(this, ZoneEdgeOf(player), Palette.A(Palette.Bad, 0.55f), 0.35f);
                    Shake(player, 26f);
                    Fx.FloatText(this, zone, local, "-2", Palette.Bad, Compact ? 50 : 64, -60f);   // losses fall
                    break;
                case Icons.Critter.Golden:
                    Sfx.Play(Sfx.Id.Golden);
                    Sfx.Play(Sfx.Id.Whack, 0.6f);
                    Buzz2(player, Haptics.Kind.Light, true);
                    Burst(player, at, 20, Fx.GoldSparks, UIParticles.Kind.Star, 750, 26, 0.7f);
                    Fx.Layer?.Ring(hv.Rect.position, Palette.Gold, hv.Rect.rect.width * 0.8f);
                    Shake(player, 8f);
                    Fx.FloatText(this, zone, local, "+3", Palette.Gold, Compact ? 58 : 74, 55f);
                    break;
                case Icons.Critter.Steel:
                    Sfx.Play(Sfx.Id.Clank, 0.7f, 0.8f);
                    Sfx.Play(Sfx.Id.Whack, 1f, 0.9f);
                    Buzz2(player, Haptics.Kind.Light);
                    Burst(player, at, 14, steelSparks, UIParticles.Kind.Star, 650, 22, 0.55f);
                    Fx.Layer?.Ring(hv.Rect.position, Palette.Cream, hv.Rect.rect.width * 0.75f, 0.3f);
                    Shake(player, 8f);
                    Fx.FloatText(this, zone, local, "+2", Palette.Cream, Compact ? 56 : 70, 55f);
                    break;
                case Icons.Critter.Mischief:
                    Sfx.Play(Sfx.Id.Whack, 1f, 1.1f);
                    Buzz(player, Haptics.Kind.Light);
                    Burst(player, at, 10, Fx.HitStars, UIParticles.Kind.Star, 560, 22, 0.5f);
                    Shake(player, 5f);
                    Fx.FloatText(this, zone, local, "+1", Palette.Cream, Compact ? 50 : 62, 55f);
                    break;   // the bomb itself is sent by WhackHole: a joiner's replay never sends one
                case Icons.Critter.Visitor:
                    // A visitor: everyone should have left it alone.
                    Sfx.Play(Sfx.Id.Wrong, 0.9f, 0.85f);
                    Buzz(player, Haptics.Kind.Error, true);
                    Burst(player, at, 10, wrongCols[player], UIParticles.Kind.Circle, 420, 18, 0.45f);
                    Shake(player, 14f);
                    Fx.FloatText(this, zone, local, pts.ToString(), Palette.Bad, Compact ? 50 : 62, -60f);   // losses fall
                    break;
                case Icons.Critter.Mole when pts < 0:
                    // Somebody else's mole.
                    Sfx.Play(Sfx.Id.Wrong, 0.8f);
                    Buzz(player, Haptics.Kind.Error, true);
                    Burst(player, at, 8, wrongCols[player], UIParticles.Kind.Circle, 380, 16, 0.4f);
                    Shake(player, 10f);
                    Fx.FloatText(this, zone, local, pts.ToString(), Palette.Bad, Compact ? 50 : 62, -60f);   // losses fall
                    break;
                default:
                    Sfx.Play(Sfx.Id.Whack, 1f, 1f + 0.04f * Mathf.Min(Scores[player], 10));
                    Buzz(player, Haptics.Kind.Light);
                    Burst(player, at, 10, Fx.HitStars, UIParticles.Kind.Star, 560, 22, 0.5f);
                    Fx.Layer?.Ring(hv.Rect.position, Palette.Cream, hv.Rect.rect.width * 0.65f, 0.3f);
                    Shake(player, 5f);
                    Fx.FloatText(this, zone, local, "+1", Palette.Cream, Compact ? 50 : 62, 55f);
                    break;
            }
        }
    }
}
