using System;
using PlayMates.Net;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// The rounds of a Wi-Fi game. The host starts each round (<see cref="StartRound"/>), runs the real
    /// game and relays its board to the joiners; each joiner's puppet replays it and sends taps back.
    /// Pausing is for everyone, a joiner that drops becomes a bot, and after the results the host picks
    /// rematch, lobby or end (<see cref="After"/>) and the joiners follow.
    /// The phone's screens build the game (GameHost) and hand it to <see cref="Attach"/> before Init.
    /// </summary>
    public partial class WifiSession
    {
        /// <summary>The host's choices after a round (<see cref="Net.After.Choice"/>).</summary>
        public const byte Rematch = 0, ToLobby = 1, EndGame = 2;
        /// <summary>Seconds between the host's Start and the countdown, before adding the slowest phone's trip.</summary>
        public const double StartLead = 1.0;

        /// <summary>A round is about to start on this phone: build its game and hand it to <see cref="Attach"/>.</summary>
        public event Action<StartInfo> RoundStarting;
        /// <summary>Everyone was paused (true) or resumed (false) by the host.</summary>
        public event Action<bool> PausedChanged;
        /// <summary>Host: a joiner pressed pause (the round's screen should pause, which pauses everyone).</summary>
        public event Action PauseAsked;
        /// <summary>The host chose what happens next (<see cref="Rematch"/>, <see cref="ToLobby"/>, <see cref="EndGame"/>).</summary>
        public event Action<byte> AfterChosen;
        /// <summary>Host: a joiner dropped mid-round and a bot took over its seat.</summary>
        public event Action<int> SeatDropped;
        /// <summary>The round's results (on the host as sent, on a joiner as heard).</summary>
        public event Action<RoundEnd> RoundEnded;

        /// <summary>The round being played or just played (null before the first).</summary>
        public StartInfo Round { get; private set; }
        /// <summary>This phone's game for the round: the real one on the host, the puppet on a joiner.</summary>
        public WhackAMoleGame RoundGame { get; private set; }
        /// <summary>The round is under way (its game built and not yet over).</summary>
        public bool RoundLive => RoundGame != null && !roundOver && !RoundGame.Done;
        /// <summary>The host has everyone paused.</summary>
        public bool PausedForAll { get; private set; }
        /// <summary>NetClock time <see cref="PausedForAll"/> last changed.</summary>
        public double PausedChangedAt { get; private set; }
        /// <summary>The last round's results (null until one ends).</summary>
        public RoundEnd? LastRoundEnd { get; private set; }
        /// <summary>Round wins per seat in this Wi-Fi game. The host keeps count; joiners copy it from RoundEnd.</summary>
        public int[] Wins { get; private set; } = new int[HostLobby.MaxSeats];
        /// <summary>The host's series length (best of 1, 3 or 5).</summary>
        public int BestOf { get; private set; } = 1;
        /// <summary>The last friendly problem text (a screen built after the event can still show it).</summary>
        public string LastProblem { get; private set; }
        /// <summary>The host's name, from the lobby.</summary>
        public string HostName => TryGetLobby(out var l) && l.Seats != null ? l.Seats[0].Name : "";

        GameInfo roundInfo;
        HostRelay relay;
        bool roundOver;
        string lineup;
        bool seriesOver;
        GameObject headlessRoot;

        static GameInfo Whack
        {
            get
            {
                foreach (var g in GameCatalog.All) if (g.Id == "whack") return g;
                return null;
            }
        }

        void Report(string text)
        {
            LastProblem = text;
            Problem?.Invoke(text);
        }

        // ── Host ─────────────────────────────────────────────────────────────────────

        /// <summary>
        /// Host: starts a round for everyone in the lobby. Seats close up (no gaps), each joiner gets its
        /// Start, and every phone begins the countdown together, 1 s plus the slowest one-way trip from now.
        /// </summary>
        public void StartRound(GameInfo game, int difficulty)
        {
            if (Host == null) return;
            Host.Lobby.InRound = false;   // a restart mid-round: drop last round's leavers first
            if (!Host.Lobby.CanStart) return;
            roundInfo = game ?? Whack;
            Host.Lobby.Difficulty = (byte)Mathf.Clamp(difficulty, 0, 2);
            int players = Host.BeginRound(StartLead, out float delay);
            double at = NetClock.Now + delay;
            var lobby = Host.Lobby.ToMessage();

            // The series carries on while the same people sit in the same seats.
            string lu = Lineup(lobby, players);
            if (lu != lineup || seriesOver) { Wins = new int[HostLobby.MaxSeats]; seriesOver = false; lineup = lu; }
            BestOf = AppRoot.Instance != null ? AppRoot.Instance.BestOf : 1;

            var info = Info(lobby, players, 0, true, at);
            info.Game = roundInfo;
            info.Remote = new bool[players];
            for (int s = 1; s < players; s++) info.Remote[s] = Host.IsRemote(s);
            Begin(info);
        }

        /// <summary>Host: what happens after the round (or instead of it, from the pause sheet). Joiners follow.</summary>
        public void After(byte choice)
        {
            if (Host == null) return;
            SetPausedForAll(false);
            if (choice == Rematch && !Host.Lobby.CanStart) choice = ToLobby;   // everyone else left
            Host.Broadcast(Frames.After(choice));
            switch (choice)
            {
                case Rematch:
                    AfterChosen?.Invoke(choice);
                    StartRound(roundInfo, Host.Lobby.Difficulty);
                    break;
                case ToLobby:
                    EndRound();
                    Host.Lobby.InRound = false;
                    Host.BroadcastLobby();
                    AfterChosen?.Invoke(choice);
                    break;
                default:
                    EndRound();
                    AfterChosen?.Invoke(EndGame);
                    LeaveSession();   // graceful: the After goes out before the links close
                    break;
            }
        }

        /// <summary>Host: pause or resume every phone. (The round's screen calls this from its pause sheet.)</summary>
        public void SetPausedForAll(bool on)
        {
            if (Host == null || PausedForAll == on) return;
            Host.SetPaused(on);
            PausedForAll = on;
            PausedChangedAt = NetClock.Now;
            PausedChanged?.Invoke(on);
        }

        /// <summary>Asks the host to pause everyone (on the host itself: the round's screen pauses).</summary>
        public void RequestPause()
        {
            if (Joiner != null) { if (RoundLive) Joiner.Link?.Send(Frames.PauseReq()); }
            else if (Host != null && RoundLive) PauseAsked?.Invoke();
        }

        void HostRoundOver(WhackAMoleGame game, int[] scores)
        {
            if (RoundGame != game || Host == null || roundOver) return;
            roundOver = true;
            relay = null;   // nothing more for the boards: the results follow
            game.Observer = null;
            SetPausedForAll(false);   // the round is over: nobody stays paused (sent before the RoundEnd)
            GameHost.CountWin(game, GameHost.WinnerOf(game, scores), Wins);
            int need = GameHost.WinsNeeded(BestOf);
            if (BestOf > 1) foreach (var w in Wins) if (w >= need) seriesOver = true;

            var awards = game.Awards() ?? new (int seat, string title)[0];
            var msg = new RoundEnd
            {
                Scores = new short[scores.Length], StatLines = game.StatLines(),
                AwardSeats = new byte[awards.Length], AwardTitles = new string[awards.Length],
                Seconds = game.RoundSeconds, BestOf = (byte)BestOf, Wins = new byte[Wins.Length]
            };
            for (int i = 0; i < scores.Length; i++) msg.Scores[i] = (short)Mathf.Clamp(scores[i], short.MinValue, short.MaxValue);
            for (int k = 0; k < awards.Length; k++) { msg.AwardSeats[k] = (byte)awards[k].seat; msg.AwardTitles[k] = awards[k].title; }
            for (int i = 0; i < Wins.Length; i++) msg.Wins[i] = (byte)Mathf.Clamp(Wins[i], 0, 255);
            Host.Broadcast(Frames.RoundEnd(msg));
            LastRoundEnd = msg;
            Host.Lobby.InRound = false;   // leavers' seats free up; people can join for the next round
            Host.BroadcastLobby();
            RoundEnded?.Invoke(msg);
        }

        void OnSeatLeft(int seat)
        {
            if (!RoundLive || Round == null || !Round.IsHost || seat >= RoundGame.PlayerCount) return;
            RoundGame.MakeBot(seat);
            RoundGame.ShowDropped(seat, chip: true);
            SeatDropped?.Invoke(seat);
        }

        // ── Joiner ───────────────────────────────────────────────────────────────────

        // Seats this joiner has already shown as left in the current round.
        readonly bool[] dropShown = new bool[HostLobby.MaxSeats];

        /// <summary>Joiner: the host's mid-round lobby marks a seat Dropped when its phone leaves. Show it
        /// as the host does: "P3 left" and a bot face. (The puppet only shows it; the host's bot plays.)</summary>
        void JoinerSawDrops()
        {
            if (Joiner == null || !Joiner.HasLobby || Round == null || Round.IsHost || !RoundLive) return;
            var seats = Joiner.Lobby.Seats;
            if (seats == null) return;
            for (int s = 1; s < Round.Players && s < seats.Length; s++)
                if (s != Round.MySeat && !dropShown[s] && seats[s].State == HostLobby.Dropped)
                {
                    dropShown[s] = true;
                    RoundGame.ShowDropped(s, chip: true);
                }
        }

        void OnJoinerRoundStart(Start s, double heardAt)
        {
            if (Joiner == null || !Joiner.HasLobby) return;
            // The host counts down DelaySeconds after sending; this phone heard it one trip later.
            double at = heardAt + s.DelaySeconds - (HostLink != null ? HostLink.Clock.OneWay : 0);
            var info = Info(Joiner.Lobby, s.Players, s.YourSeat, false, at);
            info.Game = Whack;
            Begin(info);
        }

        void OnJoinerPaused(bool on)
        {
            PausedForAll = on;
            PausedChangedAt = NetClock.Now;
            PausedChanged?.Invoke(on);
        }

        void JoinerRoundEnd(RoundEnd re)
        {
            LastRoundEnd = re;
            BestOf = Mathf.Max(1, (int)re.BestOf);
            var wins = new int[HostLobby.MaxSeats];
            for (int i = 0; i < wins.Length && re.Wins != null && i < re.Wins.Length; i++) wins[i] = re.Wins[i];
            Wins = wins;
            bool live = RoundLive;
            roundOver = true;
            if (live)
            {
                var scores = new int[re.Scores?.Length ?? 0];
                for (int i = 0; i < scores.Length; i++) scores[i] = re.Scores[i];
                int n = Mathf.Min(re.AwardSeats?.Length ?? 0, re.AwardTitles?.Length ?? 0);
                var awards = new (int seat, string title)[n];
                for (int k = 0; k < n; k++) awards[k] = (re.AwardSeats[k], re.AwardTitles[k]);
                RoundGame.ApplyEnd(scores, re.StatLines, awards);
            }
            RoundEnded?.Invoke(re);
        }

        void JoinerAfter(byte choice)
        {
            PausedForAll = false;
            if (choice != Rematch) EndRound();
            AfterChosen?.Invoke(choice);
            if (choice == EndGame) LeaveSession();   // the host is closing: leave quietly, not "The game ended"
        }

        void JoinerBoard(Board b)
        {
            if (!RoundLive) return;
            var g = RoundGame;
            switch (b.Op)
            {
                case BoardOp.Pop: g.ApplyPop(b.Hole, (Icons.Critter)b.Kind, b.Team, b.Ticks); break;
                case BoardOp.Duck: g.ApplyDuck(b.Hole, b.Grace); break;
                case BoardOp.Dent: g.ApplyDent(b.Hole); break;
                case BoardOp.Whack: g.ApplyWhack(b.Hole, (Icons.Critter)b.Kind, b.Team, b.Points); break;
                case BoardOp.Miss: g.ApplyMiss(b.Hole); break;
            }
        }

        // ── Both ─────────────────────────────────────────────────────────────────────

        static StartInfo Info(Lobby lobby, int players, int mySeat, bool isHost, double countdownAt)
        {
            var info = new StartInfo
            {
                IsHost = isHost, Players = players, MySeat = mySeat, Difficulty = lobby.Difficulty,
                Teams = lobby.Teams && players == 4, CountdownAt = countdownAt,
                HostName = lobby.Seats != null ? lobby.Seats[0].Name : "",
                Levels = new int[players], Names = new string[players]
            };
            for (int s = 0; s < players; s++)
            {
                var seat = lobby.Seats != null && s < lobby.Seats.Length ? lobby.Seats[s] : default;
                info.Levels[s] = seat.State == HostLobby.Human ? Mathf.Clamp(seat.Level, SeatLevels.Normal, SeatLevels.Pro) : SeatLevels.Bot;
                info.Names[s] = seat.Name;
            }
            return info;
        }

        static string Lineup(Lobby lobby, int players)
        {
            var sb = new System.Text.StringBuilder();
            for (int s = 0; s < players; s++) sb.Append(lobby.Seats[s].State).Append(':').Append(lobby.Seats[s].Name).Append('|');
            return sb.ToString();
        }

        void Begin(StartInfo info)
        {
            ClearHeadless();
            Detach();
            Round = info;
            relay = null;
            roundOver = false;
            LastRoundEnd = null;
            PausedForAll = false;
            Array.Clear(dropShown, 0, dropShown.Length);
            RoundStarting?.Invoke(info);
            if (Headless) BuildHeadless(info);
        }

        /// <summary>
        /// Sets up this phone's game for the round that is starting (call before its Init): which seat it
        /// shows, puppet or real, the host's levels and 2v2, the countdown time; and wires it to the network
        /// (the host's relay and results, or a joiner's taps).
        /// </summary>
        public void Attach(WhackAMoleGame game)
        {
            var info = Round;
            if (game == null || info == null) return;
            if (info.IsHost && info.Remote != null)
                for (int s = 1; s < info.Remote.Length; s++)
                    if (info.Remote[s] && (Host == null || !Host.IsRemote(s)))
                    {
                        // Left between Start and now (while the screen wiped in): a bot plays the seat from the off.
                        info.Remote[s] = false;
                        info.Levels[s] = SeatLevels.Bot;
                        game.ShowDropped(s, chip: false);
                        SeatDropped?.Invoke(s);
                    }
            if (!info.IsHost && Joiner != null && Joiner.HasLobby && Joiner.Lobby.Seats != null)
            {
                // Left before this phone's board was built: the bot face, without the chip.
                var seats = Joiner.Lobby.Seats;
                for (int s = 1; s < info.Players && s < seats.Length; s++)
                    if (s != info.MySeat && seats[s].State == HostLobby.Dropped) { dropShown[s] = true; game.ShowDropped(s, chip: false); }
            }
            game.ViewSeat = info.MySeat;
            game.Puppet = !info.IsHost;
            game.Remote = info.IsHost ? info.Remote : null;
            game.NetLevels = info.Levels;
            game.NetTeams = info.Teams;
            game.Difficulty = info.Difficulty;
            game.CountdownDelay = Mathf.Max(0f, (float)(info.CountdownAt - NetClock.Now));
            RoundGame = game;
            roundOver = false;
            if (info.IsHost)
            {
                relay = new HostRelay(game, s => Host != null && Host.IsRemote(s), (s, f) => Host?.SendTo(s, f));
                game.Observer = relay;
                game.Finished += scores => HostRoundOver(game, scores);
            }
            else game.TapOut = hole => { if (RoundGame == game && RoundLive) Joiner?.Link?.Send(Frames.Tap(hole)); };
        }

        /// <summary>Unhooks the old game (a restart mid-round leaves it alive until the wipe), so it sends nothing more.</summary>
        void Detach()
        {
            if (RoundGame != null) { RoundGame.Observer = null; RoundGame.TapOut = null; }
            RoundGame = null;
        }

        void EndRound()
        {
            Detach();
            relay = null;
            roundOver = true;
            ClearHeadless();
        }

        /// <summary>A joiner away longer than this (seconds) has left: the host will have given its seat to a bot.</summary>
        public const double AwayLimit = 1.5;

        bool hostAway, joinerAway, joinerAwayWasIn;
        DateTime awaySince;

        /// <summary>
        /// Call with the app's OnApplicationPause. A sleeping host pauses everyone, and on waking forgives
        /// the quiet spell and listens afresh. A joiner doesn't leave on the pause itself (pulling down
        /// Control Center, a call alert or the Local Network prompt pause the app too): on waking it leaves
        /// only if it was in the game and the link died or it was away longer than <see cref="AwayLimit"/>.
        /// A joiner still joining just carries on; its own timeouts decide.
        /// </summary>
        public void AppPaused(bool paused)
        {
            if (Host != null)
            {
                if (paused) { hostAway = true; SetPausedForAll(true); }   // joiners wait however long it takes
                else
                {
                    Host.Forgive();
                    if (!RoundLive) SetPausedForAll(false);   // mid-round, the host's pause sheet resumes
                    if (hostAway) { hostAway = false; Relisten(); }
                }
            }
            else if (Joiner != null)
            {
                if (paused)
                {
                    if (joinerAway) return;
                    joinerAway = true;
                    joinerAwayWasIn = Joiner.Current == JoinerSession.Phase.In;
                    awaySince = DateTime.UtcNow;   // wall time: it keeps counting while the phone sleeps
                    return;
                }
                if (!joinerAway) return;
                joinerAway = false;
                if (!joinerAwayWasIn || Joiner.Current != JoinerSession.Phase.In) return;
                double away = (DateTime.UtcNow - awaySince).TotalSeconds;
                var link = Joiner.Link;
                if (link != null && link.Alive && away <= AwayLimit) { link.Refresh(); return; }   // the quiet spell was ours
                LeaveSession();
                Report("You left the game.");
            }
        }

        void RoundUpdate() => relay?.Flush();

        // ── The Editor's loopback joiner ─────────────────────────────────────────────

        void BuildHeadless(StartInfo info)
        {
            var go = new GameObject("LoopbackJoiner", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(720, 1280);
            scaler.matchWidthOrHeight = 0;
            var cg = go.GetComponent<CanvasGroup>();
            cg.alpha = 0;
            cg.blocksRaycasts = false;
            cg.interactable = false;
            headlessRoot = go;
            var rt = UI.Rect("Whack", (RectTransform)go.transform).Stretch();
            var game = rt.gameObject.AddComponent<WhackAMoleGame>();
            Attach(game);
            game.Init(info.Players);
        }

        void ClearHeadless()
        {
            if (headlessRoot != null) Destroy(headlessRoot);
            headlessRoot = null;
        }
    }
}
