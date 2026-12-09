using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PlayMates.Net
{
    /// <summary>This phone's own Wi-Fi (IPv4) address, for showing the join code.</summary>
    public static class LocalAddress
    {
        /// <summary>The Wi-Fi address (en0 first, then any other en*, then a bridge* such as a phone's own
        /// Personal Hotspot), or 127.0.0.1 when there's no Wi-Fi. Cellular, VPN (utun) and other links
        /// never count: a code made from them couldn't work for anyone on the Wi-Fi.</summary>
        /// <remarks>If the interfaces can't be listed, or none has a name we know (en, bridge, pdp_ip, utun…),
        /// the names can't be trusted: then any LAN address will do, as a last resort the one the OS would
        /// send from.</remarks>
        public static IPAddress Find()
        {
            var list = Candidates(out bool listed);
            if (listed && KnowsNames(list)) return Pick(list) ?? IPAddress.Loopback;
            return PickAny(list) ?? RouteAddress() ?? IPAddress.Loopback;
        }

        static readonly string[] AppleNames = { "en", "bridge", "pdp_ip", "utun", "lo", "awdl", "llw", "ipsec", "anpi", "ap" };

        /// <summary>True if any interface has a name in Apple's scheme, so <see cref="Pick"/>'s rule applies.</summary>
        public static bool KnowsNames(IEnumerable<(string name, IPAddress ip)> candidates)
        {
            foreach (var (name, _) in candidates)
                if (name != null)
                    foreach (var p in AppleNames)
                        if (name.StartsWith(p, StringComparison.Ordinal) && name.Length > p.Length && char.IsDigit(name[p.Length])) return true;
            return false;
        }

        /// <summary>Any usable LAN (IPv4, not loopback or link-local) address, for platforms with unknown names.</summary>
        public static IPAddress PickAny(IEnumerable<(string name, IPAddress ip)> candidates)
        {
            foreach (var (_, ip) in candidates)
                if (Usable(ip)) return ip;
            return null;
        }

        static bool Usable(IPAddress ip) =>
            ip != null && ip.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ip) && !IsLinkLocal(ip);

        static IPAddress RouteAddress()
        {
            try
            {
                // Connecting a UDP socket sends nothing; it only picks the outgoing address.
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPAddress(new byte[] { 192, 168, 1, 1 }), 9);
                    if (s.LocalEndPoint is IPEndPoint ep && Usable(ep.Address)) return ep.Address;
                }
            }
            catch (Exception) { }
            return null;
        }

        /// <summary>The best of the given (interface name, address) pairs, or null for none:
        /// en0, then other en*, then bridge*, skipping loopback, link-local and non-IPv4.</summary>
        public static IPAddress Pick(IEnumerable<(string name, IPAddress ip)> candidates)
        {
            IPAddress en = null, bridge = null;
            foreach (var (name, ip) in candidates)
            {
                if (!Usable(ip)) continue;
                if (name == "en0") return ip;
                if (IsEn(name)) { if (en == null) en = ip; }
                else if (name != null && name.StartsWith("bridge", StringComparison.Ordinal)) { if (bridge == null) bridge = ip; }
            }
            return en ?? bridge;
        }

        static bool IsEn(string name) =>
            name != null && name.Length > 2 && name.StartsWith("en", StringComparison.Ordinal) && char.IsDigit(name[2]);

        static List<(string, IPAddress)> Candidates(out bool listed)
        {
            var list = new List<(string, IPAddress)>();
            listed = true;
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in nic.GetIPProperties().UnicastAddresses) list.Add((nic.Name, a.Address));
                }
            }
            catch (Exception) { listed = false; /* some platforms can't list interfaces */ }
            return list;
        }

        static bool IsLinkLocal(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 169 && b[1] == 254;
        }
    }
}
