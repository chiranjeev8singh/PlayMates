using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PlayMates.Net
{
    /// <summary>This phone's own Wi-Fi (IPv4) address, for showing the join code.</summary>
    public static class LocalAddress
    {
        /// <summary>The best guess at the LAN address: en0 first, then any other up, non-loopback IPv4.
        /// Falls back to asking the OS which address a LAN-bound UDP socket would use, then to 127.0.0.1.</summary>
        public static IPAddress Find()
        {
            IPAddress other = null;
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var a in nic.GetIPProperties().UnicastAddresses)
                    {
                        var ip = a.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) || IsLinkLocal(ip)) continue;
                        if (nic.Name == "en0") return ip;
                        if (other == null) other = ip;
                    }
                }
            }
            catch (Exception) { /* some platforms can't list interfaces */ }
            if (other != null) return other;

            try
            {
                // Connecting a UDP socket sends nothing; it only picks the outgoing address.
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPAddress(new byte[] { 192, 168, 1, 1 }), 9);
                    if (s.LocalEndPoint is IPEndPoint ep && !IPAddress.IsLoopback(ep.Address) && !ep.Address.Equals(IPAddress.Any))
                        return ep.Address;
                }
            }
            catch (Exception) { }
            return IPAddress.Loopback;
        }

        static bool IsLinkLocal(IPAddress ip)
        {
            var b = ip.GetAddressBytes();
            return b[0] == 169 && b[1] == 254;
        }
    }
}
