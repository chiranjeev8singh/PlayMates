using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;

namespace PlayMates.Net
{
    /// <summary>A game another phone is advertising on the Wi-Fi, e.g. "Dad's game · 2 players".</summary>
    public sealed class FoundGame
    {
        /// <summary>The Bonjour service name, e.g. "Dad's game".</summary>
        public string Name;
        public IPAddress Ip;
        public int Port;
        public int Players;
        public int Max;
        /// <summary>The host's <see cref="NetProtocol.Version"/> (0 if it didn't say).</summary>
        public int Version;
        /// <summary>The host player's name (TXT <c>n</c>).</summary>
        public string HostName;

        /// <summary>Parses the plugin's JSON array <c>[{"name","ip","port","txt"}]</c>.
        /// Entries without a usable IP are skipped; a malformed TXT gives Players=0, Max=4, Version=0.
        /// Malformed JSON returns whatever complete entries came before the damage.</summary>
        public static List<FoundGame> Parse(string json)
        {
            var games = new List<FoundGame>();
            if (string.IsNullOrEmpty(json)) return games;
            try
            {
                foreach (var obj in new FlatJson(json).ReadArrayOfObjects())
                {
                    obj.TryGetValue("ip", out var ipText);
                    if (ipText == null || !IPAddress.TryParse(ipText, out var ip)) continue;
                    obj.TryGetValue("name", out var name);
                    obj.TryGetValue("port", out var portText);
                    obj.TryGetValue("txt", out var txt);
                    var g = new FoundGame { Name = name ?? "", Ip = ip, Port = ToInt(portText), Max = 4, HostName = "" };
                    ApplyTxt(g, txt);
                    games.Add(g);
                }
            }
            catch (FormatException) { /* damaged JSON: keep what we have */ }
            return games;
        }

        // TXT is "players=2/4;v=1;n=Dad". Unknown or broken pairs are ignored.
        static void ApplyTxt(FoundGame g, string txt)
        {
            if (string.IsNullOrEmpty(txt)) return;
            foreach (var pair in txt.Split(';'))
            {
                int eq = pair.IndexOf('=');
                if (eq <= 0) continue;
                string key = pair.Substring(0, eq).Trim();
                string val = pair.Substring(eq + 1);
                switch (key)
                {
                    case "players":
                        var parts = val.Split('/');
                        if (parts.Length == 2 && TryInt(parts[0], out int p) && TryInt(parts[1], out int m) && p >= 0 && m > 0)
                        {
                            g.Players = p;
                            g.Max = m;
                        }
                        break;
                    case "v":
                        g.Version = TryInt(val, out int v) ? v : 0;
                        break;
                    case "n":
                        g.HostName = val;
                        break;
                }
            }
        }

        static bool TryInt(string s, out int v) =>
            int.TryParse(s?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v);

        static int ToInt(string s)
        {
            if (TryInt(s, out int v)) return v;
            // The plugin may write a number like 7777.0; accept it.
            return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? (int)d : 0;
        }

        /// <summary>Just enough JSON for an array of flat objects whose values are strings, numbers, bools or null.</summary>
        sealed class FlatJson
        {
            readonly string _s;
            int _i;

            public FlatJson(string s) { _s = s; }

            public IEnumerable<Dictionary<string, string>> ReadArrayOfObjects()
            {
                Expect('[');
                if (Peek() == ']') yield break;
                while (true)
                {
                    yield return ReadObject();
                    char c = Next();
                    if (c == ']') yield break;
                    if (c != ',') throw new FormatException("Expected , or ]");
                }
            }

            Dictionary<string, string> ReadObject()
            {
                var obj = new Dictionary<string, string>();
                Expect('{');
                if (Peek() == '}') { _i++; return obj; }
                while (true)
                {
                    SkipSpace();
                    string key = ReadString();
                    Expect(':');
                    obj[key] = ReadValue();
                    char c = Next();
                    if (c == '}') return obj;
                    if (c != ',') throw new FormatException("Expected , or }");
                }
            }

            string ReadValue()
            {
                char c = Peek();
                if (c == '"') return ReadString();
                int start = _i;
                while (_i < _s.Length && _s[_i] != ',' && _s[_i] != '}' && _s[_i] != ']' && !char.IsWhiteSpace(_s[_i])) _i++;
                if (_i == start) throw new FormatException("Missing value");
                string raw = _s.Substring(start, _i - start);
                return raw == "null" ? null : raw;
            }

            string ReadString()
            {
                if (Peek() != '"') throw new FormatException("Expected string");
                _i++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (_i >= _s.Length) throw new FormatException("Unterminated string");
                    char c = _s[_i++];
                    if (c == '"') return sb.ToString();
                    if (c != '\\') { sb.Append(c); continue; }
                    if (_i >= _s.Length) throw new FormatException("Bad escape");
                    char e = _s[_i++];
                    switch (e)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 't': sb.Append('\t'); break;
                        case 'r': sb.Append('\r'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (_i + 4 > _s.Length ||
                                !int.TryParse(_s.Substring(_i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int code))
                                throw new FormatException("Bad \\u escape");
                            sb.Append((char)code);
                            _i += 4;
                            break;
                        default: sb.Append(e); break;   // \" \\ \/
                    }
                }
            }

            void SkipSpace()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            char Peek()
            {
                SkipSpace();
                if (_i >= _s.Length) throw new FormatException("Unexpected end");
                return _s[_i];
            }

            char Next()
            {
                char c = Peek();
                _i++;
                return c;
            }

            void Expect(char want)
            {
                if (Next() != want) throw new FormatException("Expected " + want);
            }
        }
    }

    /// <summary>Finds and advertises games on the local Wi-Fi with Bonjour (Plugins/iOS/LanDiscovery.mm).
    /// iOS only; everywhere else the calls do nothing and <see cref="Found"/> is empty.
    /// Call from the main thread: the plugin works on the main run loop.</summary>
    public static class Discovery
    {
#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void hu_advertise(string name, int port, string txt);
        [DllImport("__Internal")] static extern void hu_stop_advertise();
        [DllImport("__Internal")] static extern void hu_browse_start();
        [DllImport("__Internal")] static extern void hu_browse_stop();
        [DllImport("__Internal")] static extern IntPtr hu_browse_json();
        [DllImport("__Internal")] static extern void hu_free(IntPtr p);
#endif

        /// <summary>Advertise this phone's game, e.g. ("Dad's game", 7777, "players=1/4;v=1;n=Dad").
        /// Calling again with the same name and port only updates the TXT (e.g. the player count);
        /// a different name or port replaces the advert.</summary>
        public static void Advertise(string name, int port, string txt)
        {
#if UNITY_IOS && !UNITY_EDITOR
            hu_advertise(name ?? "", port, txt ?? "");
#endif
        }

        public static void StopAdvertise()
        {
#if UNITY_IOS && !UNITY_EDITOR
            hu_stop_advertise();
#endif
        }

        public static void StartBrowse()
        {
#if UNITY_IOS && !UNITY_EDITOR
            hu_browse_start();
#endif
        }

        public static void StopBrowse()
        {
#if UNITY_IOS && !UNITY_EDITOR
            hu_browse_stop();
#endif
        }

#if UNITY_EDITOR
        /// <summary>Editor only: games for <see cref="Found"/> to return (previews of the join list). Null when unused.</summary>
        public static List<FoundGame> FakeFound;
#endif

        /// <summary>Games resolved so far (poll it, e.g. twice a second, while browsing).</summary>
        public static List<FoundGame> Found()
        {
#if UNITY_EDITOR
            if (FakeFound != null) return new List<FoundGame>(FakeFound);
#endif
#if UNITY_IOS && !UNITY_EDITOR
            IntPtr p = hu_browse_json();
            if (p == IntPtr.Zero) return new List<FoundGame>();
            try { return FoundGame.Parse(Marshal.PtrToStringUTF8(p)); }
            finally { hu_free(p); }
#else
            return new List<FoundGame>();
#endif
        }
    }
}
