using System;
using System.Collections.Generic;

namespace PlayMates.Net
{
    /// <summary>
    /// The host phone's side of a Wi-Fi game, in plain C# so tests can drive it: listens, admits
    /// joiners into seats (<see cref="HostLobby.Admit"/>), keeps every link's clock and keep-alive going,
    /// and tells everyone when the lobby changes. Call <see cref="Pump"/> every frame from one thread.
    /// Messages it doesn't handle itself (taps, pause requests) come out of <see cref="SeatMessage"/>.
    /// </summary>
    public sealed class HostSession
    {
        /// <summary>How often each joiner is pinged (and each link checked for silence).</summary>
        public const double PingInterval = 0.5;
        /// <summary>A new connection that hasn't said Hello by then is dropped.</summary>
        public const double HelloTimeout = 2.0;

        readonly NetHost _listener = new NetHost();
        readonly List<NetLink> _waiting = new List<NetLink>();
        readonly List<double> _waitingSince = new List<double>();
        readonly NetLink[] _links = new NetLink[HostLobby.MaxSeats];
        double _nextPing;
        bool _running;

        public HostSession(string hostName) { Lobby = new HostLobby(hostName); }

        public HostLobby Lobby { get; }
        /// <summary>Each seat's link (index = seat); null for the host's seat, bots and empty seats.</summary>
        public NetLink[] Links => _links;
        public int Port { get; private set; }
        public bool Running => _running;

        /// <summary>The lobby changed (someone joined or left, or a setting changed); it has been sent.</summary>
        public event Action LobbyChanged;
        /// <summary>A joiner took a seat.</summary>
        public event Action<int> SeatJoined;
        /// <summary>A joiner's link is gone (Leave, closed or silent). The lobby is already updated:
        /// in the lobby the seat is free; mid-round it shows as dropped (the round decides what next).</summary>
        public event Action<int> SeatLeft;
        /// <summary>A message from a seated joiner that the session doesn't handle itself.</summary>
        public event Action<int, NetReader> SeatMessage;

        public bool IsRemote(int seat) => seat > 0 && seat < HostLobby.MaxSeats && _links[seat] != null && _links[seat].Alive;

        /// <summary>Binds the first free port (47470…) and returns it. Throws if none is free.</summary>
        public int Start()
        {
            Port = _listener.Start();
            _running = true;
            _nextPing = 0;
            return Port;
        }

        /// <summary>Makes a fresh listener (iOS may take a sleeping app's back), on the same port if it is
        /// free. Seated joiners and waiting connections are kept. Returns the port; throws
        /// <see cref="System.Net.Sockets.SocketException"/> if no port is free (the old one is gone then too).</summary>
        public int Relisten()
        {
            if (!_running) return Port;
            Port = _listener.Start(Port);
            return Port;
        }

        /// <summary>Stops listening and closes every link. Safe to call twice.</summary>
        public void Stop()
        {
            _running = false;
            _listener.Stop();
            foreach (var l in _waiting) l.Close();
            _waiting.Clear(); _waitingSince.Clear();
            for (int i = 0; i < _links.Length; i++) { _links[i]?.Close(); _links[i] = null; }
        }

        /// <summary>Sends a frame to one seat's phone (no-op for seats without a link).</summary>
        public void SendTo(int seat, byte[] frame)
        {
            if (seat >= 0 && seat < _links.Length) _links[seat]?.Send(frame);
        }

        public void Broadcast(byte[] frame)
        {
            foreach (var l in _links) l?.Send(frame);
        }

        /// <summary>Sends the lobby to everyone and raises <see cref="LobbyChanged"/>.</summary>
        public void BroadcastLobby()
        {
            Broadcast(Frames.Lobby(Lobby.ToMessage()));
            LobbyChanged?.Invoke();
        }

        // ── Host's lobby edits (each one is broadcast) ────────────────────────────────

        public void AddBot() { Lobby.AddBot(); BroadcastLobby(); }
        public void SetDifficulty(byte difficulty) { Lobby.Difficulty = difficulty; BroadcastLobby(); }
        public void SetTeams(bool teams) { Lobby.Teams = teams; BroadcastLobby(); }
        public void SetLevel(int seat, byte level) { Lobby.SetLevel(seat, level); BroadcastLobby(); }
        public void Rename(int seat, string name) { Lobby.Rename(seat, name); BroadcastLobby(); }

        /// <summary>Clears a seat. A person there is told "removed" and their link closed.
        /// Not during a round: a seat leaves a round only by dropping (and a bot takes over).</summary>
        public void RemoveSeat(int seat)
        {
            if (seat < 1 || seat >= HostLobby.MaxSeats || Lobby.InRound) return;
            var l = _links[seat];
            _links[seat] = null;
            if (l != null)
            {
                l.Send(Frames.Refuse(new Refuse { Reason = "removed" }));
                l.Close();
            }
            Lobby.RemoveSeat(seat);
            BroadcastLobby();
        }

        // ── Rounds ───────────────────────────────────────────────────────────────────

        /// <summary>
        /// Starts a round: no more joining, the seats close up to 0..n-1 (each joiner hears its seat in
        /// Start), the lobby goes out, then each joiner gets Start. Everyone begins the countdown
        /// <paramref name="delay"/> s after this call (<paramref name="lead"/> plus the slowest one-way
        /// trip, so the furthest phone hears in time). Returns the player count.
        /// </summary>
        public int BeginRound(double lead, out float delay)
        {
            Lobby.InRound = true;
            var moved = Lobby.Compact();
            var links = (NetLink[])_links.Clone();
            for (int i = 0; i < _links.Length; i++) _links[i] = null;
            for (int i = 0; i < links.Length; i++) if (links[i] != null && moved[i] >= 0) _links[moved[i]] = links[i];
            int players = Lobby.Taken;
            double slowest = 0;
            for (int s = 1; s < players; s++) if (_links[s] != null) slowest = Math.Max(slowest, _links[s].Clock.OneWay);
            delay = (float)(lead + slowest);
            Paused = false;
            BroadcastLobby();
            for (int s = 1; s < players; s++)
                SendTo(s, Frames.Start(new Start { Players = (byte)players, YourSeat = (byte)s, DelaySeconds = delay }));
            return players;
        }

        /// <summary>Whether the host has paused everyone (joiners then wait however long the host is away).</summary>
        public bool Paused { get; private set; }

        /// <summary>Pauses or resumes every phone (sent only when it changes).</summary>
        public void SetPaused(bool on)
        {
            if (Paused == on) return;
            Paused = on;
            Broadcast(Frames.Paused(on));
        }

        /// <summary>After this phone slept (app in the background): don't count the quiet spell against
        /// the joiners, whose pings are still on their way in.</summary>
        public void Forgive()
        {
            foreach (var l in _links) l?.Refresh();
            foreach (var l in _waiting) l.Refresh();
            for (int i = 0; i < _waitingSince.Count; i++) _waitingSince[i] = NetClock.Now;
        }

        // ── The loop ─────────────────────────────────────────────────────────────────

        /// <summary>Accepts, admits, reads every link, pings, and notices drops. Call every frame.</summary>
        public void Pump(double now)
        {
            if (!_running) return;
            while (_listener.AcceptPending(out var link))
            {
                _waiting.Add(link);
                _waitingSince.Add(now);
            }
            PumpWaiting(now);

            bool ping = now >= _nextPing;
            if (ping) _nextPing = now + PingInterval;
            for (int seat = 1; seat < _links.Length; seat++)
            {
                var l = _links[seat];
                if (l == null) continue;
                while (l.Alive && _links[seat] == l && l.TryReceive(out var m)) Handle(seat, l, m, now);
                if (_links[seat] != l) continue;   // left or removed while handling
                l.Tick(now);
                if (!l.Alive) { Drop(seat); continue; }
                if (ping) l.Send(Frames.Ping(now));
            }
        }

        void PumpWaiting(double now)
        {
            for (int i = _waiting.Count - 1; i >= 0; i--)
            {
                var l = _waiting[i];
                bool done = false;
                if (l.TryReceive(out var m))
                {
                    done = true;
                    if (m.Type == Msg.Hello) Greet(l, m);
                    else l.Close();   // not one of ours
                }
                else if (!l.Alive || now - _waitingSince[i] > HelloTimeout)
                {
                    done = true;
                    l.Close();
                }
                if (done) { _waiting.RemoveAt(i); _waitingSince.RemoveAt(i); }
            }
        }

        void Greet(NetLink l, NetReader m)
        {
            // Proto comes first and is checked before anything else is parsed, so a joiner on another
            // version hears "update" even if the rest of its Hello looks different.
            Hello hello;
            try
            {
                hello = new Hello { Proto = m.Int() };
                if (hello.Proto == NetProtocol.Version) { hello.Name = m.Str(); hello.AppVersion = m.Str(); }
            }
            catch (System.IO.InvalidDataException) { l.Close(); return; }

            if (!Lobby.Admit(hello, out var welcome, out var refuse))
            {
                l.Send(Frames.Refuse(refuse));
                l.Close();   // graceful: the Refuse is flushed first
                return;
            }
            int seat = welcome.Seat;
            _links[seat] = l;
            l.Send(Frames.Welcome(welcome));
            BroadcastLobby();
            l.Send(Frames.Ping(NetClock.Now));
            SeatJoined?.Invoke(seat);
        }

        void Handle(int seat, NetLink l, NetReader m, double now)
        {
            try
            {
                switch (m.Type)
                {
                    case Msg.Ping:
                        l.Send(Frames.Pong(Ping.Read(m).T, now));
                        break;
                    case Msg.Pong:
                        var p = Pong.Read(m);
                        l.Clock.AddSample(p.T, p.HostNow, now);
                        break;
                    case Msg.SetLevel:
                        SetLevel(seat, PlayMates.Net.SetLevel.Read(m).Level);
                        break;
                    case Msg.Rename:
                        Rename(seat, PlayMates.Net.Rename.Read(m).Name);
                        break;
                    case Msg.Leave:
                        Drop(seat);
                        break;
                    case Msg.Hello:
                        break;   // already seated
                    default:
                        SeatMessage?.Invoke(seat, m);
                        break;
                }
            }
            catch (System.IO.InvalidDataException) { Drop(seat); }   // garbled: treat as gone
        }

        void Drop(int seat)
        {
            var l = _links[seat];
            if (l == null) return;
            _links[seat] = null;
            l.Close();
            Lobby.Leave(seat);
            BroadcastLobby();
            SeatLeft?.Invoke(seat);
        }
    }
}
