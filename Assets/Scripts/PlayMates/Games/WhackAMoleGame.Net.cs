using System;
using PlayMates.Net;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Whack-a-Mole's Wi-Fi side. The host phone runs the real game for every seat but shows only its
    /// own board (<see cref="MiniGame.ViewSeat"/>); an <see cref="Observer"/> hears every board event so
    /// they can be sent on. Each joiner runs the same game as a <see cref="Puppet"/>: it never spawns or
    /// scores, it replays the host's events for its own board (the Apply… calls) and sends its taps
    /// back through <see cref="TapOut"/>, which the host judges with <see cref="RemoteTap"/>.
    /// With none of this set (one phone), the game plays exactly as before.
    /// </summary>
    public partial class WhackAMoleGame
    {
        /// <summary>Hears every board event on the host (null on one phone).</summary>
        public IWhackObserver Observer;
        /// <summary>A joiner's replay of the host's game: no ticking, spawning, bots or scoring.</summary>
        public bool Puppet;
        /// <summary>Seats played on another phone (null: none). Set before Init. Touches here never reach them.</summary>
        public bool[] Remote;
        /// <summary>Puppet only: a touch on hole h of this phone's board, for the host to judge.</summary>
        public Action<int> TapOut;
        /// <summary>Wi-Fi: every seat's level (<see cref="SeatLevels"/>, Bot for a bot) from the host's lobby,
        /// instead of this phone's saved ones. Null on one phone. Set before Init.</summary>
        [NonSerialized] public int[] NetLevels;
        /// <summary>Wi-Fi: 2v2 on or off as the host chose, instead of this phone's setting. Null on one phone.</summary>
        [NonSerialized] public bool? NetTeams;

        /// <summary>A person on this phone plays the seat (not a joiner elsewhere, nor, on a joiner, anyone else).</summary>
        bool PlaysHere(int seat) => !(Remote != null && seat < Remote.Length && Remote[seat]) && (!Puppet || seat == ViewSeat);

        ScoreStrip strip;
        bool puppetHurry;
        string[] puppetStats;
        (int seat, string title)[] puppetAwards;

        // Host: per seat, when each hole was whackable, so a tap that arrives late is judged fairly.
        LagJudge[] judges;
        bool[,] wasOpen;

        // Host: who grabs a masked mole first, settled once everyone's taps have had time to arrive.
        readonly MischiefRace race = new MischiefRace();
        int raceHole = -1;
        bool[] raceClaimed;

        bool RaceOn => Remote != null && Array.IndexOf(Remote, true) >= 0;

        double Now => Time.unscaledTimeAsDouble;

        // ── Host ─────────────────────────────────────────────────────────────────────────

        protected override void Update()
        {
            base.Update();
            if (Remote == null || Puppet || Boards == null) return;
            if (Time.timeScale > 0) SampleJudges();   // paused: nothing opens or closes
            ResolveRace();
        }

        void EnsureJudges()
        {
            if (judges != null) return;
            judges = new LagJudge[PlayerCount];
            for (int p = 0; p < PlayerCount; p++) judges[p] = new LagJudge(9);
            wasOpen = new bool[PlayerCount, 9];
        }

        void SampleJudges()
        {
            EnsureJudges();
            double now = Now;
            for (int p = 0; p < PlayerCount; p++)
                for (int h = 0; h < 9; h++)
                {
                    bool open = Boards[p][h].Whackable;
                    if (open == wasOpen[p, h]) continue;
                    wasOpen[p, h] = open;
                    if (open) judges[p].Opened(h, now);
                    else judges[p].Closed(h, now);
                }
        }

        /// <summary>A tap from a joiner's phone on hole <paramref name="hole"/> of <paramref name="seat"/>'s
        /// board, <paramref name="oneWay"/> seconds after it really happened. It is judged by what the hole was
        /// at that moment, not now: it counts only if the critter there was whackable then (so one that has
        /// since sunk still counts, and one that rose after the tap doesn't). Repeat taps on a bopped critter
        /// are ignored, and a critter another seat took (it ducked with no grace) can't be bopped late.</summary>
        public void RemoteTap(int seat, int hole, double oneWay)
        {
            if (Puppet || Done || !Begun || Paused || Boards == null) return;   // paused: the board is frozen, so the tap is dropped
            if (seat < 0 || seat >= PlayerCount || hole < 0 || hole >= 9) return;
            var hv = Boards[seat][hole];
            if (hv.Hit) return;   // mashing: the first tap already took it
            EnsureJudges();
            double rewound = LagJudge.Rewind(Now, oneWay);
            // Up but not yet whackable = a new critter only just rose here; the tap was meant for the old one.
            bool inTime = judges[seat].InLatestOpening(hole, rewound) && (hv.Whackable || !hv.Taken)
                          && !(hv.Up && !hv.Whackable);
            // Steel dents and the masked mole's race go through WhackHole as usual.
            if (inTime) WhackHole(seat, hv, late: true, claimT: rewound);
            else MissHole(seat, hv);
        }

        void ClaimMischief(int seat, HoleView hv, double claimT)
        {
            int hole = Array.IndexOf(Boards[seat], hv);
            if (raceHole >= 0 && raceHole != hole)
            {
                // A second masked mole while the first is still being settled (rare): no race for this one.
                WhackHole(seat, hv, late: true, settled: true);
                return;
            }
            if (raceClaimed == null) raceClaimed = new bool[PlayerCount];
            if (raceClaimed[seat]) return;   // mashing while it's settled
            raceClaimed[seat] = true;
            double now = Now;
            race.Claim(seat, claimT < 0 ? now : claimT, now);
            raceHole = hole;
        }

        void ResolveRace()
        {
            if (raceHole < 0) return;
            int hole = raceHole;
            if (Done) { ResetRace(); return; }
            if (Paused) return;   // stays pending until play resumes
            if (!race.TryResolve(Now, out int winner)) return;
            ResetRace();
            // The winner takes it (and sends the bomb, which ducks everyone else's with no late bop).
            var hv = Boards[winner][hole];
            if (!hv.Hit && hv.Kind == Icons.Critter.Mischief && hv.Visible)
                WhackHole(winner, hv, late: true, settled: true);
        }

        void ResetRace()
        {
            race.Reset();
            raceHole = -1;
            if (raceClaimed != null) Array.Clear(raceClaimed, 0, raceClaimed.Length);
        }

        /// <summary>The phone plays this seat from now on (a joiner left). Call after Init.</summary>
        public void MakeBot(int seat)
        {
            if (levels == null || seat < 0 || seat >= PlayerCount || levels[seat] == SeatLevels.Bot) return;
            if (PlaysHere(seat)) humans--;   // a remote seat was never counted as a hand here
            levels[seat] = SeatLevels.Bot;
            anyBot = true;
        }

        bool[] dropped;

        /// <summary>Wi-Fi, on every phone: the seat's player left mid-round and a bot plays on. Its pill in
        /// the score strip gets a bot face and, with <paramref name="chip"/>, "P3 left" floats over this
        /// phone's board. Only shows it (the host's <see cref="MakeBot"/> hands the seat over). Safe before
        /// Init: the face waits for the strip.</summary>
        public void ShowDropped(int seat, bool chip)
        {
            if (seat < 0 || seat >= HostLobby.MaxSeats) return;
            if (dropped == null) dropped = new bool[HostLobby.MaxSeats];
            dropped[seat] = true;
            strip?.SetBot(seat);
            if (!chip || Zones == null || seat >= PlayerCount) return;
            var zone = ZoneOf(Mathf.Max(0, ViewSeat));
            if (zone == null) return;
            Fx.FloatText(this, zone, new Vector2(0, zone.rect.height * 0.12f), $"{PlayerStyle.Name(seat)} left",
                PlayerStyle.Color(seat), 64f, 120f, 1.8f);
        }

        void ShowDroppedFaces()
        {
            if (dropped == null || strip == null) return;
            for (int s = 0; s < dropped.Length && s < PlayerCount; s++) if (dropped[s]) strip.SetBot(s);
        }

        /// <summary>Every seat's results line, for sending to the joiners.</summary>
        public string[] StatLines()
        {
            var lines = new string[PlayerCount];
            for (int s = 0; s < PlayerCount; s++) lines[s] = RoundStatLine(s);
            return lines;
        }

        /// <summary>A seat's current streak, for the Wi-Fi Hud.</summary>
        public int StreakOf(int seat) => streaks != null && seat >= 0 && seat < streaks.Length ? streaks[seat] : 0;

        /// <summary>The round's awards, for sending to the joiners.</summary>
        public (int seat, string title)[] Awards() => RoundAwards;

        /// <summary>The seat alone in front (by race score), or -1 for nobody or a tie.</summary>
        public int Leader
        {
            get
            {
                if (Scores == null) return -1;
                int best = 0, at = -1;
                for (int s = 0; s < PlayerCount; s++)
                {
                    int v = RaceScore(s);
                    if (v > best) { best = v; at = s; }
                    else if (v == best && at >= 0 && TeamOf(s) < 0) at = -1;
                }
                return at;
            }
        }

        /// <summary>Scores, the timer or a streak changed: update the strip and tell the observer.</summary>
        void HudChanged()
        {
            if (strip != null && !Puppet) strip.Set(Scores, Leader, Target);
            Observer?.Hud();
        }

        // ── Puppet (a joiner's phone) ────────────────────────────────────────────────────

        HoleView ViewHole(int hole) =>
            ViewSeat >= 0 && Boards != null && hole >= 0 && hole < 9 ? Boards[ViewSeat][hole] : null;

        void PuppetTap(HoleView hv)
        {
            if (hv.Hit) return;   // already bopped: a double tap is no tap
            TapOut?.Invoke(Array.IndexOf(Boards[ViewSeat], hv));
            if (!hv.Whackable)
            {
                // Plainly empty: puff now, don't wait for the host (whose Miss for this tap is then skipped).
                PlayMiss(ViewSeat, hv);
                if (puffedAt == null) puffedAt = new float[9];
                puffedAt[Array.IndexOf(Boards[ViewSeat], hv)] = Time.unscaledTime;
            }
        }

        /// <summary>How long after a local puff the host's Miss for the same hole is taken as that tap's echo.</summary>
        const float PuffEcho = 0.4f;
        float[] puffedAt;

        public void ApplyPop(int hole, Icons.Critter kind, int team, int ticks)
        {
            var hv = ViewHole(hole);
            if (hv == null) return;
            hv.PopUp(kind, ticks, team);
            Sfx.Play(Sfx.Id.Pop, 0.45f, kind == Icons.Critter.Golden ? 1.3f : 1f);
            if (kind == Icons.Critter.Bomb) Sfx.Play(Sfx.Id.Fuse, 0.6f);
        }

        public void ApplyDuck(int hole, bool grace)
        {
            var hv = ViewHole(hole);
            if (hv == null) return;
            bool escaped = grace && hv.Up && Escaped(ViewSeat, hv);
            hv.Duck(grace ? 0.18f : 0.12f, grace);
            if (escaped) PlayEscape(ViewSeat, hv);
        }

        public void ApplyDent(int hole)
        {
            var hv = ViewHole(hole);
            if (hv == null) return;
            hv.Dent();
            PlayDent(ViewSeat, hv);
        }

        public void ApplyWhack(int hole, Icons.Critter kind, int team, int points)
        {
            var hv = ViewHole(hole);
            if (hv == null) return;
            bool popped = hv.Kind != kind || !hv.Visible;
            if (popped) hv.PopUp(kind, 4, team);   // out of step: show what the host bopped
            hv.Whack();
            PlayHit(ViewSeat, hv, points);
            // A late bop on a critter that had already gone: the host's own one is down, so no Duck will
            // come for it. Let the dazed face show briefly (as the host's 4 ticks would), then sink it.
            if (popped) StartCoroutine(Ease.Delay(0.4f, () => { if (hv != null && hv.Hit && hv.Up && hv.Kind == kind) hv.Duck(0.15f); }));
        }

        public void ApplyMiss(int hole)
        {
            var hv = ViewHole(hole);
            if (hv == null) return;
            if (puffedAt != null && puffedAt[hole] > 0 && Time.unscaledTime - puffedAt[hole] < PuffEcho)
            {
                puffedAt[hole] = 0;   // the echo of a tap this phone already puffed for
                return;
            }
            PlayMiss(ViewSeat, hv);
        }

        /// <summary>The host's scores (every seat), seconds left, hurry flag, this seat's streak and the leader.</summary>
        public void ApplyHud(short[] scores, int secs, bool hurry, int streak, int leader)
        {
            if (Scores == null || ViewSeat < 0 || scores == null) return;
            for (int s = 0; s < PlayerCount && s < scores.Length; s++) Scores[s] = scores[s];
            TicksLeft = secs * 10;
            puppetHurry = hurry;
            if (streaks[ViewSeat] != streak) SetStreak(ViewSeat, streak);
            RefreshLabels();
            strip?.Set(Scores, leader, Target);
        }

        public void ApplyBomb(int from, int to)
        {
            if (Boards == null || from < 0 || to < 0 || from >= PlayerCount || to >= PlayerCount) return;
            PlayBomb(from, to);
        }

        /// <summary>The host's round is over: freeze this board like <c>End</c> does, keep the host's
        /// results lines and awards, and finish, so the normal results screen follows.</summary>
        public void ApplyEnd(int[] scores, string[] statLines, (int seat, string title)[] awards)
        {
            if (Done || Boards == null) return;
            if (ViewSeat >= 0)
                foreach (var hv in Boards[ViewSeat])
                    if (hv.Up && !hv.Hit) hv.Duck(0.15f);
            puppetStats = statLines;
            puppetAwards = awards;
            for (int s = 0; s < PlayerCount && s < scores.Length; s++) Scores[s] = scores[s];
            RefreshLabels();
            Finish(scores);
        }
    }
}
