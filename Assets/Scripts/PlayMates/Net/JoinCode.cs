using System.Net;
using System.Net.Sockets;

namespace PlayMates.Net
{
    /// <summary>Turns a host's Wi-Fi address into a short, friendly code ("47-12") and back again.</summary>
    public static class JoinCode
    {
        /// <summary>The last two octets of an IPv4 address, e.g. 192.168.47.12 becomes "47-12".</summary>
        public static string FromAddress(IPAddress host)
        {
            if (host == null) throw new System.ArgumentException("Host address is required.", nameof(host));
            if (host.AddressFamily != AddressFamily.InterNetwork)
                throw new System.ArgumentException("Join codes need an IPv4 address.", nameof(host));
            var b = host.GetAddressBytes();
            return b[2] + "-" + b[3];
        }

        /// <summary>
        /// Accepts "47-12", "47 12", "47.12" (borrowing the first two octets of <paramref name="self"/>),
        /// or a full dotted address like "192.168.47.12". Rejects anything else.
        /// </summary>
        public static bool TryResolve(string typed, IPAddress self, out IPAddress host)
        {
            host = null;
            if (string.IsNullOrWhiteSpace(typed)) return false;
            typed = typed.Trim();

            var parts = typed.Split(new[] { '-', ' ', '.' }, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 4)
            {
                var o = new byte[4];
                for (int i = 0; i < 4; i++) if (!TryOctet(parts[i], out o[i])) return false;
                host = new IPAddress(o);
                return true;
            }
            if (parts.Length == 2)
            {
                if (self == null || self.AddressFamily != AddressFamily.InterNetwork) return false;
                if (!TryOctet(parts[0], out var c) || !TryOctet(parts[1], out var d)) return false;
                var s = self.GetAddressBytes();
                host = new IPAddress(new[] { s[0], s[1], c, d });
                return true;
            }
            return false;
        }

        static bool TryOctet(string s, out byte v)
        {
            v = 0;
            if (s.Length == 0 || s.Length > 3) return false;
            int n = 0;
            foreach (var ch in s)
            {
                if (ch < '0' || ch > '9') return false;
                n = n * 10 + (ch - '0');
            }
            if (n > 255) return false;
            v = (byte)n;
            return true;
        }
    }
}
