using System;

namespace PlayMates.Net
{
    /// <summary><see cref="Board.Op"/> values.</summary>
    public static class BoardOp
    {
        public const byte Pop = 0, Duck = 1, Dent = 2, Whack = 3, Miss = 4;
    }

    /// <summary>
    /// The pure half of the host's relay: turns board events into Board/Hud/Bomb frames for the seat
    /// they belong to, and only for seats on another phone. Board events go at once; a seat's Hud goes
    /// only when its content changed and at most every <see cref="HudInterval"/> s. A change held back
    /// goes out on a later <see cref="Flush"/>, so the joiner's clock never freezes.
    /// </summary>
    public sealed class SeatRelay
    {
        public const double HudInterval = 0.1;

        readonly Func<int, bool> _isRemote;
        readonly Action<int, byte[]> _send;
        readonly Hud?[] _lastSent = new Hud?[HostLobby.MaxSeats];
        readonly Hud?[] _held = new Hud?[HostLobby.MaxSeats];
        readonly double[] _sentAt = new double[HostLobby.MaxSeats];

        /// <param name="isRemote">True for a seat played on another phone (it has a live link).</param>
        /// <param name="send">Sends a frame to a seat's phone.</param>
        public SeatRelay(Func<int, bool> isRemote, Action<int, byte[]> send)
        {
            _isRemote = isRemote;
            _send = send;
            Reset();
        }

        /// <summary>Forget what was sent (call at the start of each round).</summary>
        public void Reset()
        {
            for (int i = 0; i < HostLobby.MaxSeats; i++) { _lastSent[i] = null; _held[i] = null; _sentAt[i] = double.NegativeInfinity; }
        }

        bool Remote(int seat) => seat >= 0 && seat < HostLobby.MaxSeats && _isRemote(seat);

        void SendBoard(int seat, byte op, int hole, int kind = 0, int team = 0, int ticks = 0, int points = 0, bool grace = false)
        {
            if (!Remote(seat)) return;
            _send(seat, Frames.Board(new Board
            {
                Op = op, Hole = (byte)hole, Kind = (byte)kind, Team = (sbyte)team,
                Ticks = (short)ticks, Points = (sbyte)points, Grace = grace
            }));
        }

        public void Pop(int seat, int hole, int kind, int team, int ticks) => SendBoard(seat, BoardOp.Pop, hole, kind, team, ticks);
        public void Duck(int seat, int hole, bool grace) => SendBoard(seat, BoardOp.Duck, hole, grace: grace);
        public void Dent(int seat, int hole) => SendBoard(seat, BoardOp.Dent, hole);
        public void Whack(int seat, int hole, int kind, int team, int points) => SendBoard(seat, BoardOp.Whack, hole, kind, team, points: points);
        public void Miss(int seat, int hole) => SendBoard(seat, BoardOp.Miss, hole);

        /// <summary>Both ends of a bomb hear about it (each only if it is on another phone).</summary>
        public void Bomb(int from, int to)
        {
            var frame = Frames.Bomb(new Bomb { From = (byte)from, To = (byte)to });
            if (Remote(from)) _send(from, frame);
            if (to != from && Remote(to)) _send(to, frame);
        }

        /// <summary>A seat's scoreboard as it stands now; sent if changed and not too soon, else held.</summary>
        public void Hud(int seat, Hud hud, double now)
        {
            if (!Remote(seat)) return;
            if (_lastSent[seat].HasValue && Same(_lastSent[seat].Value, hud)) { _held[seat] = null; return; }
            if (now - _sentAt[seat] < HudInterval) { _held[seat] = hud; return; }
            SendHud(seat, hud, now);
        }

        /// <summary>Call every frame: sends any held Hud whose wait is over.</summary>
        public void Flush(double now)
        {
            for (int s = 0; s < HostLobby.MaxSeats; s++)
            {
                if (!_held[s].HasValue || now - _sentAt[s] < HudInterval) continue;
                if (!Remote(s)) { _held[s] = null; continue; }
                SendHud(s, _held[s].Value, now);
            }
        }

        void SendHud(int seat, Hud hud, double now)
        {
            hud.Scores = hud.Scores == null ? new short[0] : (short[])hud.Scores.Clone();
            _send(seat, Frames.Hud(hud));
            _lastSent[seat] = hud;
            _held[seat] = null;
            _sentAt[seat] = now;
        }

        static bool Same(Hud a, Hud b)
        {
            if (a.Secs != b.Secs || a.Hurry != b.Hurry || a.Streak != b.Streak || a.Leader != b.Leader) return false;
            var x = a.Scores ?? new short[0];
            var y = b.Scores ?? new short[0];
            if (x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++) if (x[i] != y[i]) return false;
            return true;
        }
    }
}
