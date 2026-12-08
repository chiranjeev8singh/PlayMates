using System;
using System.Net;
using System.Threading.Tasks;

namespace PlayMates.Net
{
    /// <summary>
    /// A joiner phone's side of a Wi-Fi game, in plain C# so tests can drive it: connects, says Hello,
    /// learns its seat and the lobby, and keeps the clock and keep-alive going. Call <see cref="Pump"/>
    /// every frame from one thread; every event fires from inside it. Messages it doesn't handle itself
    /// (the round's) come out of <see cref="Message"/>.
    /// </summary>
    public sealed class JoinerSession
    {
        public enum Phase { Idle, Connecting, Waiting, In, Over }

        /// <summary><see cref="Ended"/> reasons besides the host's Refuse reasons ("update", "full", "inround", "removed").</summary>
        public const string NoConnect = "noconnect", Lost = "lost";

        public const double PingInterval = 0.5;
        /// <summary>How long to wait for Welcome or Refuse after the Hello.</summary>
        public const double AnswerTimeout = 3.0;
        public const double ConnectTimeout = 3.0;

        readonly string _name, _appVersion;
        Task<NetLink> _connecting;
        IPAddress _ip;
        int _port, _lastPort;
        int _wantLevel = -1;   // asked for before the Welcome: sent once seated
        string _wantName;      // likewise for a new name
        double _connectStarted, _helloAt, _nextPing;

        public JoinerSession(string name, string appVersion)
        {
            _name = NetNames.Clean(name);
            _appVersion = appVersion ?? "";
        }

        public Phase Current { get; private set; } = Phase.Idle;
        /// <summary>This phone's seat, once welcomed (-1 before).</summary>
        public int Seat { get; private set; } = -1;
        public bool HasLobby { get; private set; }
        /// <summary>The latest lobby from the host.</summary>
        public Lobby Lobby { get; private set; }
        /// <summary>The link to the host (null until connected). Its Clock holds the round trip.</summary>
        public NetLink Link { get; private set; }

        public event Action<int> Welcomed;
        public event Action LobbyChanged;
        /// <summary>The session is over, with a reason (see <see cref="NoConnect"/>, <see cref="Lost"/>,
        /// or the host's Refuse reason). Not raised for this phone's own <see cref="Leave"/>.</summary>
        public event Action<string> Ended;
        /// <summary>A message from the host the session doesn't handle itself.</summary>
        public event Action<NetReader> Message;
        /// <summary>A round is starting: the Start (whose YourSeat is now <see cref="Seat"/>) and the
        /// NetClock time it was heard, for timing the countdown.</summary>
        public event Action<Start, double> RoundStart;
        /// <summary>The host paused (true) or resumed (false) everyone.</summary>
        public event Action<bool> PausedChanged;
        /// <summary>True while the host has everyone paused. Its phone may be asleep, so silence then
        /// doesn't end the session (a closed connection still does).</summary>
        public bool HostPaused { get; private set; }
        /// <summary>How long a paused host may stay silent before it counts as gone (60 s).</summary>
        public double PausedPatience { get; set; } = 60.0;

        /// <summary>Connects to one known port.</summary>
        public void Connect(IPAddress ip, int port) => Connect(ip, port, port);

        /// <summary>Tries ports <paramref name="firstPort"/>…<paramref name="lastPort"/> in turn (a typed code
        /// doesn't say which one the host got), moving on only when a port refuses quickly.</summary>
        public void Connect(IPAddress ip, int firstPort, int lastPort)
        {
            if (Current != Phase.Idle) return;
            _ip = ip; _port = firstPort; _lastPort = lastPort;
            Current = Phase.Connecting;
            Dial(NetClock.Now);
        }

        void Dial(double now)
        {
            _connectStarted = now;
            _connecting = NetClient.Connect(_ip, _port, ConnectTimeout);
        }

        /// <summary>Asks the host for a handicap (NORMAL/KID/PRO) for this phone's seat.</summary>
        public void SetLevel(byte level)
        {
            if (Current == Phase.In) Link?.Send(Frames.SetLevel(level));
            else if (Current == Phase.Idle || Current == Phase.Connecting || Current == Phase.Waiting) _wantLevel = level;
        }

        /// <summary>Asks the host to show a new name for this phone's seat (kept until the Welcome if asked earlier).</summary>
        public void Rename(string name)
        {
            if (Current == Phase.In) Link?.Send(Frames.Rename(name ?? ""));
            else if (Current == Phase.Idle || Current == Phase.Connecting || Current == Phase.Waiting) _wantName = name ?? "";
        }

        /// <summary>Says goodbye (if connected) and closes. No <see cref="Ended"/> event. Safe to call twice.</summary>
        public void Leave()
        {
            if (Link != null && Link.Alive && (Current == Phase.In || Current == Phase.Waiting)) Link.Send(Frames.Leave());
            Finish(null);
        }

        public void Pump(double now)
        {
            if (Current == Phase.Connecting) PumpConnect(now);
            if (Current != Phase.Waiting && Current != Phase.In) return;

            var l = Link;
            // Stop as soon as the session ends (a Refuse, or a handler that leaves): later frames are stale.
            while ((Current == Phase.Waiting || Current == Phase.In) && l.TryReceive(out var m))
            {
                try { Handle(m, now); }
                catch (System.IO.InvalidDataException) { Finish(Lost); return; }
            }
            if (Current == Phase.Over || Current == Phase.Idle) return;

            if (!HostPaused) l.Tick(now);   // a paused host's phone may be asleep: wait for it…
            else if (now - l.LastHeard > PausedPatience) { Finish(Lost); return; }   // …but not for ever
            if (!l.Alive) { Finish(Current == Phase.In ? Lost : NoConnect); return; }
            if (Current == Phase.Waiting && now - _helloAt > AnswerTimeout) { Finish(NoConnect); return; }
            if (now >= _nextPing)
            {
                _nextPing = now + PingInterval;
                l.Send(Frames.Ping(now));
            }
        }

        void PumpConnect(double now)
        {
            if (!_connecting.IsCompleted) return;
            var link = _connecting.Status == TaskStatus.RanToCompletion ? _connecting.Result : null;
            _connecting = null;
            if (link == null)
            {
                bool quickNo = now - _connectStarted < ConnectTimeout * 0.8;   // refused, not unreachable
                if (quickNo && _port < _lastPort) { _port++; Dial(now); return; }
                Finish(NoConnect);
                return;
            }
            Link = link;
            Current = Phase.Waiting;
            _helloAt = now;
            _nextPing = now;
            link.Send(Frames.Hello(new Hello { Proto = NetProtocol.Version, Name = _name, AppVersion = _appVersion }));
        }

        void Handle(NetReader m, double now)
        {
            switch (m.Type)
            {
                case Msg.Welcome:
                    if (Current != Phase.Waiting) break;
                    Seat = Welcome.Read(m).Seat;
                    Current = Phase.In;
                    if (_wantLevel >= 0) { Link.Send(Frames.SetLevel((byte)_wantLevel)); _wantLevel = -1; }
                    if (_wantName != null) { Link.Send(Frames.Rename(_wantName)); _wantName = null; }
                    Welcomed?.Invoke(Seat);
                    break;
                case Msg.Start:
                    if (Current != Phase.In) break;
                    var start = Start.Read(m);
                    Seat = start.YourSeat;   // the host closes up gaps at the start of a round
                    HostPaused = false;
                    RoundStart?.Invoke(start, now);
                    break;
                case Msg.Paused:
                    if (Current != Phase.In) break;
                    bool on = Paused.Read(m).On;
                    if (on == HostPaused) break;
                    HostPaused = on;
                    PausedChanged?.Invoke(on);
                    break;
                case Msg.Refuse:
                    Finish(Refuse.Read(m).Reason ?? Lost);
                    break;
                case Msg.Lobby:
                    Lobby = Lobby.Read(m);
                    HasLobby = true;
                    LobbyChanged?.Invoke();
                    break;
                case Msg.Ping:
                    Link.Send(Frames.Pong(Ping.Read(m).T, now));
                    break;
                case Msg.Pong:
                    var p = Pong.Read(m);
                    Link.Clock.AddSample(p.T, p.HostNow, now);
                    break;
                default:
                    if (Current == Phase.In) Message?.Invoke(m);
                    break;
            }
        }

        void Finish(string why)
        {
            if (Current == Phase.Over) return;
            bool was = Current != Phase.Idle;
            Current = Phase.Over;
            Link?.Close();
            if (_connecting != null)
            {
                // Close whatever the pending connect brings back.
                _connecting.ContinueWith(t => { if (t.Status == TaskStatus.RanToCompletion) t.Result?.Close(); });
                _connecting = null;
            }
            if (why != null && was) Ended?.Invoke(why);
        }
    }
}
