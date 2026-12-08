namespace PlayMates.Net
{
    // One struct per message: Write(NetWriter) and static Read(NetReader).
    // Arrays are prefixed with a byte count so 1-4 players all work.

    static class Arr
    {
        static void Count(int n)
        {
            if (n > 255) throw new System.ArgumentException("Array too long (max 255)");
        }

        public static void Shorts(NetWriter w, short[] a)
        {
            a = a ?? new short[0];
            Count(a.Length);
            w.Byte((byte)a.Length);
            foreach (var v in a) w.Short(v);
        }

        public static short[] Shorts(NetReader r)
        {
            var a = new short[r.Byte()];
            for (int i = 0; i < a.Length; i++) a[i] = r.Short();
            return a;
        }

        public static void Bytes(NetWriter w, byte[] a)
        {
            a = a ?? new byte[0];
            Count(a.Length);
            w.Byte((byte)a.Length);
            foreach (var v in a) w.Byte(v);
        }

        public static byte[] Bytes(NetReader r)
        {
            var a = new byte[r.Byte()];
            for (int i = 0; i < a.Length; i++) a[i] = r.Byte();
            return a;
        }

        public static void Strs(NetWriter w, string[] a)
        {
            a = a ?? new string[0];
            Count(a.Length);
            w.Byte((byte)a.Length);
            foreach (var v in a) w.Str(v);
        }

        public static string[] Strs(NetReader r)
        {
            var a = new string[r.Byte()];
            for (int i = 0; i < a.Length; i++) a[i] = r.Str();
            return a;
        }
    }

    /// <summary>Joiner to host: first message, carries protocol version and display name.</summary>
    public struct Hello
    {
        public int Proto; public string Name; public string AppVersion;
        public void Write(NetWriter w) { w.Int(Proto); w.Str(Name); w.Str(AppVersion); }
        public static Hello Read(NetReader r) => new Hello { Proto = r.Int(), Name = r.Str(), AppVersion = r.Str() };
    }

    /// <summary>Joiner to host: a tap on a hole.</summary>
    public struct Tap
    {
        public byte Hole;
        public void Write(NetWriter w) { w.Byte(Hole); }
        public static Tap Read(NetReader r) => new Tap { Hole = r.Byte() };
    }

    /// <summary>Joiner to host: ask to pause.</summary>
    public struct PauseReq
    {
        public void Write(NetWriter w) { }
        public static PauseReq Read(NetReader r) => new PauseReq();
    }

    /// <summary>Joiner to host: choose a bot/skill level.</summary>
    public struct SetLevel
    {
        public byte Level;
        public void Write(NetWriter w) { w.Byte(Level); }
        public static SetLevel Read(NetReader r) => new SetLevel { Level = r.Byte() };
    }

    /// <summary>Joiner to host: a new name for this phone's seat (the host cleans it).</summary>
    public struct Rename
    {
        public string Name;
        public void Write(NetWriter w) { w.Str(Name); }
        public static Rename Read(NetReader r) => new Rename { Name = r.Str() };
    }

    /// <summary>Joiner to host: leaving.</summary>
    public struct Leave
    {
        public void Write(NetWriter w) { }
        public static Leave Read(NetReader r) => new Leave();
    }

    /// <summary>Host to joiner: accepted, here is your seat.</summary>
    public struct Welcome
    {
        public byte Seat;
        public void Write(NetWriter w) { w.Byte(Seat); }
        public static Welcome Read(NetReader r) => new Welcome { Seat = r.Byte() };
    }

    /// <summary>Host to joiner: refused. Reasons: "update", "full", "inround".</summary>
    public struct Refuse
    {
        public string Reason;
        public void Write(NetWriter w) { w.Str(Reason); }
        public static Refuse Read(NetReader r) => new Refuse { Reason = r.Str() };
    }

    /// <summary>One lobby seat. State: 0 empty, 1 human, 2 bot, 3 dropped.</summary>
    public struct SeatInfo
    {
        public byte State; public string Name; public byte Level;
        public void Write(NetWriter w) { w.Byte(State); w.Str(Name); w.Byte(Level); }
        public static SeatInfo Read(NetReader r) => new SeatInfo { State = r.Byte(), Name = r.Str(), Level = r.Byte() };
    }

    /// <summary>Host to joiner: lobby state, always four seats.</summary>
    public struct Lobby
    {
        public byte Difficulty; public bool Teams; public SeatInfo[] Seats;
        public void Write(NetWriter w)
        {
            w.Byte(Difficulty); w.Bool(Teams);
            for (int i = 0; i < 4; i++)
                (Seats != null && i < Seats.Length ? Seats[i] : new SeatInfo()).Write(w);
        }
        public static Lobby Read(NetReader r)
        {
            var l = new Lobby { Difficulty = r.Byte(), Teams = r.Bool(), Seats = new SeatInfo[4] };
            for (int i = 0; i < 4; i++) l.Seats[i] = SeatInfo.Read(r);
            return l;
        }
    }

    /// <summary>Host to joiner: round is starting.</summary>
    public struct Start
    {
        public byte Players; public byte YourSeat; public float DelaySeconds;
        public void Write(NetWriter w) { w.Byte(Players); w.Byte(YourSeat); w.Float(DelaySeconds); }
        public static Start Read(NetReader r) => new Start { Players = r.Byte(), YourSeat = r.Byte(), DelaySeconds = r.Float() };
    }

    /// <summary>Host to joiner: a board event. Op: 0 pop, 1 duck, 2 dent, 3 whack, 4 miss.</summary>
    public struct Board
    {
        public byte Op; public byte Hole; public byte Kind; public sbyte Team; public short Ticks; public sbyte Points; public bool Grace;
        public void Write(NetWriter w)
        {
            w.Byte(Op); w.Byte(Hole); w.Byte(Kind); w.Byte((byte)Team); w.Short(Ticks); w.Byte((byte)Points); w.Bool(Grace);
        }
        public static Board Read(NetReader r) => new Board
        {
            Op = r.Byte(), Hole = r.Byte(), Kind = r.Byte(), Team = (sbyte)r.Byte(),
            Ticks = r.Short(), Points = (sbyte)r.Byte(), Grace = r.Bool()
        };
    }

    /// <summary>Host to joiner: scoreboard and clock.</summary>
    public struct Hud
    {
        public short[] Scores; public short Secs; public bool Hurry; public byte Streak; public sbyte Leader;
        public void Write(NetWriter w) { Arr.Shorts(w, Scores); w.Short(Secs); w.Bool(Hurry); w.Byte(Streak); w.Byte((byte)Leader); }
        public static Hud Read(NetReader r) => new Hud
        {
            Scores = Arr.Shorts(r), Secs = r.Short(), Hurry = r.Bool(), Streak = r.Byte(), Leader = (sbyte)r.Byte()
        };
    }

    /// <summary>Host to joiner: a bomb thrown from one seat to another.</summary>
    public struct Bomb
    {
        public byte From; public byte To;
        public void Write(NetWriter w) { w.Byte(From); w.Byte(To); }
        public static Bomb Read(NetReader r) => new Bomb { From = r.Byte(), To = r.Byte() };
    }

    /// <summary>Host to joiner: final results, awards and the series so far.</summary>
    public struct RoundEnd
    {
        public short[] Scores; public string[] StatLines; public byte[] AwardSeats; public string[] AwardTitles; public float Seconds;
        /// <summary>The host's series length, and every seat's round wins after this round (the host keeps count).</summary>
        public byte BestOf; public byte[] Wins;
        public void Write(NetWriter w)
        {
            Arr.Shorts(w, Scores); Arr.Strs(w, StatLines); Arr.Bytes(w, AwardSeats); Arr.Strs(w, AwardTitles); w.Float(Seconds);
            w.Byte(BestOf); Arr.Bytes(w, Wins);
        }
        public static RoundEnd Read(NetReader r) => new RoundEnd
        {
            Scores = Arr.Shorts(r), StatLines = Arr.Strs(r), AwardSeats = Arr.Bytes(r), AwardTitles = Arr.Strs(r), Seconds = r.Float(),
            BestOf = r.Byte(), Wins = Arr.Bytes(r)
        };
    }

    /// <summary>Host to joiner: paused or resumed.</summary>
    public struct Paused
    {
        public bool On;
        public void Write(NetWriter w) { w.Bool(On); }
        public static Paused Read(NetReader r) => new Paused { On = r.Bool() };
    }

    /// <summary>Host to joiner: what happens after the round. 0 rematch, 1 lobby, 2 end.</summary>
    public struct After
    {
        public byte Choice;
        public void Write(NetWriter w) { w.Byte(Choice); }
        public static After Read(NetReader r) => new After { Choice = r.Byte() };
    }

    /// <summary>Both ways: clock-sync request.</summary>
    public struct Ping
    {
        public double T;
        public void Write(NetWriter w) { w.Double(T); }
        public static Ping Read(NetReader r) => new Ping { T = r.Double() };
    }

    /// <summary>Both ways: clock-sync reply.</summary>
    public struct Pong
    {
        public double T; public double HostNow;
        public void Write(NetWriter w) { w.Double(T); w.Double(HostNow); }
        public static Pong Read(NetReader r) => new Pong { T = r.Double(), HostNow = r.Double() };
    }
}
