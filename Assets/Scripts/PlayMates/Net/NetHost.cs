using System.Net;
using System.Net.Sockets;

namespace PlayMates.Net
{
    /// <summary>Listens for joiners on the first free port in 47470..47479.</summary>
    public sealed class NetHost
    {
        public const int FirstPort = 47470;
        public const int LastPort = 47479;

        TcpListener _listener;

        /// <summary>Binds the first free port and returns it; throws <see cref="SocketException"/> if all are busy.</summary>
        public int Start()
        {
            Stop();
            SocketException last = null;
            for (int port = FirstPort; port <= LastPort; port++)
            {
                var l = new TcpListener(IPAddress.Any, port);
                try
                {
                    l.Start();
                    _listener = l;
                    return port;
                }
                catch (SocketException e) { last = e; try { l.Stop(); } catch (SocketException) { } }
            }
            throw last ?? new SocketException((int)SocketError.AddressAlreadyInUse);
        }

        /// <summary>Non-blocking: hands over one waiting joiner, if any.</summary>
        public bool AcceptPending(out NetLink link)
        {
            link = null;
            var l = _listener;
            if (l == null) return false;
            try
            {
                if (!l.Pending()) return false;
                var tcp = l.AcceptTcpClient();
                tcp.NoDelay = true;
                link = new NetLink(tcp);
                return true;
            }
            catch (SocketException) { return false; }
        }

        public void Stop()
        {
            var l = _listener;
            _listener = null;
            if (l == null) return;
            try { l.Stop(); } catch (SocketException) { }
        }
    }
}
