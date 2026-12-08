namespace PlayMates.Net
{
    /// <summary>
    /// The host's lobby: four seats, the host always in seat 0. Joiners take the lowest free seat,
    /// and the join rules (version, mid-round, full) live here so they can be tested without a phone.
    /// </summary>
    public sealed class HostLobby
    {
        /// <summary>Seat states, as sent in <see cref="SeatInfo.State"/>.</summary>
        public const byte Empty = 0, Human = 1, Bot = 2, Dropped = 3;
        public const int MaxSeats = 4;

        readonly SeatInfo[] _seats = new SeatInfo[MaxSeats];
        bool _inRound;

        public HostLobby(string hostName)
        {
            for (int i = 0; i < MaxSeats; i++) _seats[i] = new SeatInfo { Name = "" };
            _seats[0] = new SeatInfo { State = Human, Name = NetNames.Clean(hostName) };
        }

        /// <summary>The live seats (index = seat). Read it; change it through the methods.</summary>
        public SeatInfo[] Seats => _seats;

        /// <summary>Easy/Normal/Hard, as the host picked it.</summary>
        public byte Difficulty { get; set; } = 1;
        public bool Teams { get; set; }

        /// <summary>True while a round runs: nobody new can join. Clearing it empties dropped seats.</summary>
        public bool InRound
        {
            get => _inRound;
            set
            {
                _inRound = value;
                if (value) return;
                for (int i = 1; i < MaxSeats; i++)
                    if (_seats[i].State == Dropped) _seats[i] = new SeatInfo { Name = "" };
            }
        }

        /// <summary>Why the last <see cref="Join"/> failed ("full" or "inround"), or null after a success.</summary>
        public string Reason { get; private set; }

        public int Humans => CountOf(Human);
        public int Bots => CountOf(Bot);
        /// <summary>Taken seats of any kind (what the Bonjour advert shows).</summary>
        public int Taken => MaxSeats - CountOf(Empty);
        public bool CanStart => Humans + Bots >= 2;

        int CountOf(byte state)
        {
            int n = 0;
            foreach (var s in _seats) if (s.State == state) n++;
            return n;
        }

        /// <summary>Seats a person in the lowest free seat; returns it, or -1 with <see cref="Reason"/> set.</summary>
        public int Join(string name)
        {
            if (_inRound) { Reason = "inround"; return -1; }
            int seat = FreeSeat();
            if (seat < 0) { Reason = "full"; return -1; }
            _seats[seat] = new SeatInfo { State = Human, Name = NetNames.Clean(name) };
            Reason = null;
            return seat;
        }

        /// <summary>
        /// A joiner's Hello: true with a Welcome (and a seat taken), or false with a Refuse and no change.
        /// Checked in order: protocol ("update"), mid-round ("inround"), room ("full").
        /// </summary>
        public bool Admit(Hello h, out Welcome w, out Refuse r)
        {
            w = default; r = default;
            if (h.Proto != NetProtocol.Version) { r = new Refuse { Reason = "update" }; return false; }
            int seat = Join(h.Name);
            if (seat < 0) { r = new Refuse { Reason = Reason }; return false; }
            w = new Welcome { Seat = (byte)seat };
            return true;
        }

        /// <summary>A person left. In a round their seat shows as dropped until the round ends.</summary>
        public void Leave(int seat)
        {
            if (seat < 1 || seat >= MaxSeats || _seats[seat].State == Empty) return;
            if (_inRound && _seats[seat].State == Human) _seats[seat].State = Dropped;
            else _seats[seat] = new SeatInfo { Name = "" };
        }

        /// <summary>A bot takes the lowest free seat (nothing happens when full or mid-round).</summary>
        public void AddBot()
        {
            if (_inRound) return;
            int seat = FreeSeat();
            if (seat < 0) return;
            _seats[seat] = new SeatInfo { State = Bot, Name = "Bot" };
        }

        /// <summary>The host clears a seat (a bot, or a person it is sending away). Seat 0 stays.</summary>
        public void RemoveSeat(int seat)
        {
            if (seat < 1 || seat >= MaxSeats) return;
            _seats[seat] = new SeatInfo { Name = "" };
        }

        /// <summary>A person's new name (cleaned). Only a person's seat has a name to change.</summary>
        public void Rename(int seat, string name)
        {
            if (seat < 0 || seat >= MaxSeats || _seats[seat].State != Human) return;
            _seats[seat].Name = NetNames.Clean(name);
        }

        /// <summary>Highest handicap a seat may ask for (PRO); a bot is a seat state, not a level.</summary>
        public const byte MaxLevel = 2;

        /// <summary>A seat's handicap (NORMAL/KID/PRO), for a taken seat only; clamped, since joiners send it.</summary>
        public void SetLevel(int seat, byte level)
        {
            if (seat < 0 || seat >= MaxSeats || _seats[seat].State == Empty) return;
            _seats[seat].Level = level > MaxLevel ? MaxLevel : level;
        }

        /// <summary>
        /// Closes the gaps a leaver left, so the round's seats are 0..n-1 (a game has no empty seats):
        /// [host, empty, Bob, Bot] becomes [host, Bob, Bot, empty]. Returns where each old seat went
        /// (-1 for an empty one). Seat 0 never moves.
        /// </summary>
        public int[] Compact()
        {
            var moved = new int[MaxSeats];
            var packed = new SeatInfo[MaxSeats];
            int n = 0;
            for (int i = 0; i < MaxSeats; i++)
            {
                if (_seats[i].State == Empty) { moved[i] = -1; continue; }
                moved[i] = n;
                packed[n++] = _seats[i];
            }
            for (int i = 0; i < MaxSeats; i++) _seats[i] = i < n ? packed[i] : new SeatInfo { Name = "" };
            return moved;
        }

        /// <summary>The lobby as it goes on the wire (a copy).</summary>
        public Lobby ToMessage() =>
            new Lobby { Difficulty = Difficulty, Teams = Teams, Seats = (SeatInfo[])_seats.Clone() };

        int FreeSeat()
        {
            for (int i = 1; i < MaxSeats; i++) if (_seats[i].State == Empty) return i;
            return -1;
        }
    }
}
