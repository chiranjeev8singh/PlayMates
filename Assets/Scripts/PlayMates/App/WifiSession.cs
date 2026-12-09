using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using PlayMates.Net;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// The Wi-Fi game this phone is in, as host or joiner. Owns the network (a <see cref="HostSession"/>
    /// or a <see cref="JoinerSession"/>, plus Bonjour), pumps it every frame, and tells the screens about
    /// the lobby and any trouble in friendly words. Lives on the AppRoot object.
    /// Rounds (start, pause, results, after-round choices) are in WifiSession.Rounds.cs.
    /// </summary>
    public partial class WifiSession : MonoBehaviour
    {
        /// <summary>The app's session (the first one made; a loopback test joiner never takes it).</summary>
        public static WifiSession I { get; private set; }

        public enum Role { None, Host, Joiner }
        public Role Current { get; private set; }

        /// <summary>Editor-only test aid: a second session in the same Play mode acting as another phone.
        /// It builds its own puppet game rather than going through AppRoot's screens. Off in builds.</summary>
        [SerializeField] bool loopbackJoiner;
        public bool Headless
        {
            get => loopbackJoiner;
            set { loopbackJoiner = value; if (value && I == this) I = null; }
        }

        /// <summary>A name to use instead of the saved one (the loopback joiner's).</summary>
        [NonSerialized] public string NameOverride;

        const string NamePref = "hu.name";

        /// <summary>This player's name, cleaned (PlayerPrefs <c>hu.name</c>).</summary>
        public string MyName
        {
            get => NetNames.Clean(NameOverride ?? PlayerPrefs.GetString(NamePref, ""));
            set { PlayerPrefs.SetString(NamePref, NetNames.Clean(value)); PlayerPrefs.Save(); }
        }

        /// <summary>True once the player has given a name (the Wi-Fi screens ask for it the first time).</summary>
        public bool HasName => NameOverride != null || PlayerPrefs.HasKey(NamePref);

        /// <summary>Host side (null unless hosting): the lobby, the per-seat links, the relay's send.</summary>
        public HostSession Host { get; private set; }
        /// <summary>Joiner side (null unless joining): the host's link, this phone's seat.</summary>
        public JoinerSession Joiner { get; private set; }

        /// <summary>The host's live lobby (null unless hosting).</summary>
        public HostLobby HostLobby => Host?.Lobby;
        /// <summary>Host: each seat's link (index = seat; null for local, bots and empty seats).</summary>
        public NetLink[] Links => Host?.Links;
        /// <summary>Joiner: the link to the host.</summary>
        public NetLink HostLink => Joiner?.Link;

        /// <summary>The lobby as everyone sees it; false before a joiner has heard it.</summary>
        public bool TryGetLobby(out Lobby lobby)
        {
            lobby = default;
            if (Host != null) { lobby = Host.Lobby.ToMessage(); return true; }
            if (Joiner != null && Joiner.HasLobby) { lobby = Joiner.Lobby; return true; }
            return false;
        }

        /// <summary>This phone's seat: 0 when hosting, the welcomed seat when joining, else -1.</summary>
        public int MySeat => Host != null ? 0 : Joiner != null ? Joiner.Seat : -1;
        /// <summary>The code to show while hosting, e.g. "47-12" (null with no Wi-Fi: see <see cref="NoWifi"/>).</summary>
        public string Code { get; private set; }
        /// <summary>Hosting, but this phone isn't on a Wi-Fi (or hotspot), so there's no code anyone could use.</summary>
        public bool NoWifi { get; private set; }
        public int Port => Host?.Port ?? 0;

        /// <summary>The lobby changed (also fires on hosting, joining and leaving).</summary>
        public event Action LobbyChanged;
        /// <summary>Something went wrong, in words for the player. The session is already over.</summary>
        public event Action<string> Problem;

        string advertisedName;
        int advertisedPlayers = -1;
        bool browsing;
        double nextBrowsePoll;

        /// <summary>Games seen on the Wi-Fi while browsing (refreshed twice a second; empty off iOS).</summary>
        public List<FoundGame> Found { get; private set; } = new List<FoundGame>();

        // With "Enter Play Mode Options" on, statics survive between Play sessions: start clean.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => I = null;

        void Awake()
        {
            if (I == null && !loopbackJoiner) I = this;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }

        // ── Hosting ──────────────────────────────────────────────────────────────────

        /// <summary>Opens a game: binds a port, advertises "‹name›'s game" and sets <see cref="Code"/>.</summary>
        public void HostStart()
        {
            Shutdown();
            var host = new HostSession(MyName);
            try { host.Start(); }
            catch (SocketException)
            {
                host.Stop();
                Report("Couldn't start a game on this Wi-Fi. Try again in a moment.");
                return;
            }
            Host = host;
            Host.LobbyChanged += OnHostLobbyChanged;
            Host.SeatMessage += HostMessage;
            Host.SeatLeft += OnSeatLeft;
            Current = Role.Host;
            LastProblem = null;
            KeepAwake();

            SetCode();
            Advertise();
            LobbyChanged?.Invoke();
        }

        /// <summary>The join code from this phone's Wi-Fi address (none without Wi-Fi). True if it changed.</summary>
        bool SetCode()
        {
            var me = LocalAddress.Find();
            bool noWifi = IPAddress.IsLoopback(me);
            string code = noWifi ? null : Net.JoinCode.FromAddress(me);
            nextCodeCheck = NetClock.Now + CodeCheckEvery;
            if (code == Code && noWifi == NoWifi) return false;
            Code = code;
            NoWifi = noWifi;
            return true;
        }

        const double CodeCheckEvery = 2.0;
        double nextCodeCheck;

        /// <summary>Host, between rounds: the Wi-Fi may come or go (or change), so the code is checked now and then.</summary>
        void CheckCode(double now)
        {
            if (Host == null || RoundLive || now < nextCodeCheck) return;
            if (SetCode()) LobbyChanged?.Invoke();
        }

        /// <summary>
        /// Host, after the app slept: iOS may have taken the listening socket back, so the lobby would
        /// silently stop admitting anyone. Listen afresh (same port if free), refresh the code and publish
        /// the Bonjour advert again. Mid-round it waits for the round to end (nobody can join then anyway).
        /// </summary>
        void Relisten()
        {
            if (Host == null) { relistenDue = false; return; }
            if (RoundLive) { relistenDue = true; return; }
            relistenDue = false;
            try { Host.Relisten(); }
            catch (SocketException)
            {
                Shutdown();
                LobbyChanged?.Invoke();
                Report("Couldn't keep the game open on this Wi-Fi. Try hosting again.");
                return;
            }
            SetCode();
            advertisedName = null;   // publish afresh (with the new port, if it moved)
            Advertise();
            LobbyChanged?.Invoke();
        }

        bool relistenDue;

        // ── Keeping the screen on ────────────────────────────────────────────────────

        bool keptAwake;

        /// <summary>While in a Wi-Fi game the phone never auto-locks: a locked joiner drops out, and a locked
        /// host pauses everyone. Back to the phone's own setting once the game is left.</summary>
        void KeepAwake()
        {
            if (I != this) return;   // the Editor's loopback joiner leaves the screen alone
            bool want = Current != Role.None;
            if (want == keptAwake) return;
            keptAwake = want;
            Screen.sleepTimeout = want ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
        }

        public void AddBot() => Host?.AddBot();
        public void RemoveSeat(int seat) => Host?.RemoveSeat(seat);
        public void SetDifficulty(int difficulty) => Host?.SetDifficulty((byte)Mathf.Clamp(difficulty, 0, 2));
        public void SetTeams(bool teams) => Host?.SetTeams(teams);
        /// <summary>Host: sets any seat's handicap (NORMAL/KID/PRO).</summary>
        public void SetSeatLevel(int seat, byte level) => Host?.SetLevel(seat, level);

        void OnHostLobbyChanged()
        {
            Advertise();
            LobbyChanged?.Invoke();
        }

        void Advertise()
        {
            if (Host == null) return;
            string service = NetNames.ServiceName(MyName);
            int players = Host.Lobby.Taken;
            if (service == advertisedName && players == advertisedPlayers) return;
            advertisedName = service;
            advertisedPlayers = players;
            Discovery.Advertise(service, Host.Port, NetNames.Txt(players, MyName));
        }

        // ── Joining ──────────────────────────────────────────────────────────────────

        /// <summary>Joins by a typed code ("47-12", or a full address like "192.168.47.12").</summary>
        public void JoinCode(string typed)
        {
            if (!Net.JoinCode.TryResolve(typed, LocalAddress.Find(), out var ip))
            {
                Report(Friendly(JoinerSession.NoConnect));
                return;
            }
            StartJoin(ip, NetHost.FirstPort, NetHost.LastPort);
        }

        /// <summary>Joins a game found on the Wi-Fi.</summary>
        public void Join(FoundGame g)
        {
            if (g == null || g.Ip == null) return;
            StartJoin(g.Ip, g.Port, g.Port);
        }

        void StartJoin(IPAddress ip, int firstPort, int lastPort)
        {
            Shutdown();
            Joiner = new JoinerSession(MyName, Application.version);
            Joiner.LobbyChanged += OnJoinerLobbyChanged;
            Joiner.Ended += OnJoinerEnded;
            Joiner.Message += JoinerMessage;
            Joiner.RoundStart += OnJoinerRoundStart;
            Joiner.PausedChanged += OnJoinerPaused;
            Current = Role.Joiner;
            LastProblem = null;
            KeepAwake();
            Joiner.Connect(ip, firstPort, lastPort);
        }

        void OnJoinerLobbyChanged()
        {
            JoinerSawDrops();
            LobbyChanged?.Invoke();
        }

        /// <summary>A new name for this player, saved and shown to everyone (the host renames its own seat;
        /// a joiner asks the host, keeping its seat, colour and level).</summary>
        public void Rename(string name)
        {
            MyName = name;
            string clean = NetNames.Clean(name);   // the name given (MyName may be a test override)
            if (Host != null) Host.Rename(0, clean);
            else Joiner?.Rename(clean);
        }

        /// <summary>Forgets <see cref="LastProblem"/> once a screen has shown it.</summary>
        public void ClearProblem() => LastProblem = null;

        /// <summary>Joiner: asks for a handicap for this phone's seat. Host: sets its own.</summary>
        public void SetMyLevel(byte level)
        {
            if (Joiner != null) Joiner.SetLevel(level);
            else Host?.SetLevel(0, level);
        }

        void OnJoinerEnded(string why)
        {
            Shutdown();
            LobbyChanged?.Invoke();
            Report(Friendly(why));
        }

        /// <summary>Words for a joiner's session ending (unknown reasons read as "Couldn't find that game").</summary>
        public static string Friendly(string why)
        {
            switch (why)
            {
                case "update": return "Please update Huddle Up";
                case "full": return "That game is full.";
                case "inround": return "Round in progress, try after this round";
                case "removed": return "The host took you out of the game.";
                case JoinerSession.Lost: return "The game ended";
                default: return "Couldn't find that game";
            }
        }

        // ── Browsing ─────────────────────────────────────────────────────────────────

        public void StartBrowse()
        {
            if (browsing) return;
            browsing = true;
            nextBrowsePoll = 0;
            Discovery.StartBrowse();
        }

        public void StopBrowse()
        {
            if (!browsing) return;
            browsing = false;
            Discovery.StopBrowse();
        }

        // ── Leaving and cleaning up ──────────────────────────────────────────────────

        /// <summary>Leaves (joiner says goodbye) or closes the game (host), quietly.</summary>
        public void LeaveSession()
        {
            bool was = Current != Role.None;
            Shutdown();
            if (was) LobbyChanged?.Invoke();
        }

        /// <summary>Stops the listener, closes every link and stops Bonjour. Safe to call any time, twice.</summary>
        void Shutdown()
        {
            if (Joiner != null)
            {
                var j = Joiner;
                Joiner = null;
                j.Ended -= OnJoinerEnded;
                j.LobbyChanged -= OnJoinerLobbyChanged;
                j.Message -= JoinerMessage;
                j.RoundStart -= OnJoinerRoundStart;
                j.PausedChanged -= OnJoinerPaused;
                j.Leave();
            }
            if (Host != null)
            {
                var h = Host;
                Host = null;
                h.LobbyChanged -= OnHostLobbyChanged;
                h.SeatMessage -= HostMessage;
                h.SeatLeft -= OnSeatLeft;
                h.Stop();
            }
            if (advertisedName != null) Discovery.StopAdvertise();
            advertisedName = null;
            advertisedPlayers = -1;
            Code = null;
            NoWifi = false;
            relistenDue = false;
            joinerAway = false;
            hostAway = false;
            Current = Role.None;
            EndRound();
            PausedForAll = false;
            KeepAwake();
        }

        void OnDestroy()
        {
            Shutdown();
            StopBrowse();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
#endif
            if (I == this) I = null;
        }

        void OnApplicationQuit()
        {
            Shutdown();
            StopBrowse();
        }

#if UNITY_EDITOR
        // Belt and braces: without this the Editor can keep port 47470 bound after Play mode.
        void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
            Shutdown();
            StopBrowse();
        }
#endif

        // ── The loop ─────────────────────────────────────────────────────────────────

        void Update()
        {
            double now = NetClock.Now;
            Host?.Pump(now);
            Joiner?.Pump(now);
            RoundUpdate();
            if (relistenDue && !RoundLive) Relisten();
            CheckCode(now);
            if (browsing && now >= nextBrowsePoll)
            {
                nextBrowsePoll = now + 0.5;
                Found = Discovery.Found();
            }
        }

        // ── Message dispatch (the rounds themselves are in WifiSession.Rounds.cs) ────

        /// <summary>Host: a seated joiner's message the session didn't handle (Tap, PauseReq).</summary>
        void HostMessage(int seat, NetReader m)
        {
            switch (m.Type)
            {
                case Msg.Tap:
                    var tap = Tap.Read(m);
                    if (!RoundLive || Round == null || !Round.IsHost) break;
                    // Judged as of when it was made: the host's measured one-way trip (never its Clock.Offset).
                    var link = Host.Links[seat];
                    RoundGame.RemoteTap(seat, tap.Hole, link != null ? link.Clock.OneWay : 0);
                    break;
                case Msg.PauseReq:
                    RequestPause();
                    break;
            }
        }

        /// <summary>Joiner: a host message the session didn't handle (the round's; Start and Paused come as events).</summary>
        void JoinerMessage(NetReader m)
        {
            switch (m.Type)
            {
                case Msg.Board:
                    JoinerBoard(Board.Read(m));
                    break;
                case Msg.Hud:
                    var hud = Hud.Read(m);
                    if (RoundLive) RoundGame.ApplyHud(hud.Scores, hud.Secs, hud.Hurry, hud.Streak, hud.Leader);
                    break;
                case Msg.Bomb:
                    var bomb = Bomb.Read(m);
                    if (RoundLive) RoundGame.ApplyBomb(bomb.From, bomb.To);
                    break;
                case Msg.RoundEnd:
                    JoinerRoundEnd(RoundEnd.Read(m));
                    break;
                case Msg.After:
                    JoinerAfter(Net.After.Read(m).Choice);
                    break;
            }
        }
    }
}
