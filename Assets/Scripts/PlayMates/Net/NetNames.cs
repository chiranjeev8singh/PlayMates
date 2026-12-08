using System;
using System.Globalization;
using System.Text;

namespace PlayMates.Net
{
    /// <summary>
    /// Player names as they travel: in a Hello, the lobby and the Bonjour advert. Trimmed, without
    /// the TXT record's ';' and '=', at most 16 characters (never half an emoji), and "Player" if empty.
    /// </summary>
    public static class NetNames
    {
        public const int MaxChars = 16;
        /// <summary>Bonjour's limit on a service name, in UTF-8 bytes.</summary>
        public const int MaxServiceBytes = 63;
        public const string Fallback = "Player";
        const string GameSuffix = "'s game";

        public static string Clean(string name)
        {
            if (name == null) return Fallback;
            var sb = new StringBuilder(name.Length);
            foreach (char c in name)
                if (c != ';' && c != '=' && !char.IsControl(c)) sb.Append(c);
            string s = sb.ToString().Trim();
            s = FirstChars(s, MaxChars).Trim();
            return s.Length == 0 ? Fallback : s;
        }

        /// <summary>"Dad's game", shortened (by whole characters) to fit Bonjour's 63 bytes.</summary>
        public static string ServiceName(string name)
        {
            string n = Clean(name);
            int chars = new StringInfo(n).LengthInTextElements;
            while (chars > 1 && Encoding.UTF8.GetByteCount(n + GameSuffix) > MaxServiceBytes)
                n = FirstChars(n, --chars);
            return n + GameSuffix;
        }

        /// <summary>The advert's TXT record, e.g. "players=2/4;v=1;n=Dad".</summary>
        public static string Txt(int players, string name) =>
            "players=" + players + "/" + HostLobby.MaxSeats + ";v=" + NetProtocol.Version + ";n=" + Clean(name);

        // The first n user-visible characters (text elements), so surrogate pairs stay whole.
        static string FirstChars(string s, int n)
        {
            var info = new StringInfo(s);
            return info.LengthInTextElements <= n ? s : info.SubstringByTextElements(0, n);
        }
    }

    /// <summary>Ready-made frames for the messages the session sends.</summary>
    public static class Frames
    {
        public static byte[] Make(Msg type, Action<NetWriter> write)
        {
            var w = new NetWriter();
            write?.Invoke(w);
            return w.ToFrame(type);
        }

        public static byte[] Hello(Hello m) => Make(Msg.Hello, m.Write);
        public static byte[] Welcome(Welcome m) => Make(Msg.Welcome, m.Write);
        public static byte[] Refuse(Refuse m) => Make(Msg.Refuse, m.Write);
        public static byte[] Lobby(Lobby m) => Make(Msg.Lobby, m.Write);
        public static byte[] Ping(double t) => Make(Msg.Ping, new Ping { T = t }.Write);
        public static byte[] Pong(double t, double now) => Make(Msg.Pong, new Pong { T = t, HostNow = now }.Write);
        public static byte[] Leave() => Make(Msg.Leave, null);
        public static byte[] SetLevel(byte level) => Make(Msg.SetLevel, new SetLevel { Level = level }.Write);
        public static byte[] Rename(string name) => Make(Msg.Rename, new Rename { Name = name }.Write);
        public static byte[] Board(Board m) => Make(Msg.Board, m.Write);
        public static byte[] Hud(Hud m) => Make(Msg.Hud, m.Write);
        public static byte[] Bomb(Bomb m) => Make(Msg.Bomb, m.Write);
        public static byte[] Start(Start m) => Make(Msg.Start, m.Write);
        public static byte[] Tap(int hole) => Make(Msg.Tap, new Tap { Hole = (byte)hole }.Write);
        public static byte[] PauseReq() => Make(Msg.PauseReq, null);
        public static byte[] Paused(bool on) => Make(Msg.Paused, new Paused { On = on }.Write);
        public static byte[] After(byte choice) => Make(Msg.After, new After { Choice = choice }.Write);
        public static byte[] RoundEnd(RoundEnd m) => Make(Msg.RoundEnd, m.Write);
    }
}
