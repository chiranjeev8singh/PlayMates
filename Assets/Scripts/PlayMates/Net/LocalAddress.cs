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
        public static IPAddress Find() => Pick(Candidates()) ?? IPAddress.Loopback;

        /// <summary>True when this phone has a Wi-Fi address to give out (see <see cref="Find"/>).</summary>
        public static bool HasWifi => Pick(Candidates()) != null;

        /// <summary>The best of the given (interface name, address) pairs, or null for none:
        /// en0, then other en*, then bridge*, skipping loopback, link-local and non-IPv4.</summary>
        public static IPAddress Pick(IEnumerable<(string name, IPAddress ip)> candidates)
        {
            IPAddress en = null, bridge = null;
            foreach (var (name, ip) in candidates)
            {
                if (ip == null || ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) || IsLinkLocal(ip)) continue;
                if (name == "en0") return ip;
                if (IsEn(name)) { if (en == null) en = ip; }
                else if (name != null && name.StartsWith("bridge", StringComparison.Ordinal)) { if (bridge == null) bridge = ip; }
            }
            return en ?? bridge;
        }

        static bool IsEn(string name) =>
            name != null && name.Length > 2 && name.StartsWith("en", StringComparison.Ordinal) && char.IsDigit(name[2]);

        static List<(string, IPAddress)> Candidates()
        {
            var list = new List<(string, IPAddress)>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in nic.GetIPProperties().UnicastAddresses) list.Add((nic.Name, a.Address));
                }
            }
            catch (Exception) { /* some platforms can't list interfaces: no Wi-Fi as far as we can tell */ }
            return list;
        }

        static bool IsLinkLocal(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 169 && b[1] == 254;
        }
    }
}
