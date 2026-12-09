using System;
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

        /// <summary>Binds <paramref name="preferred"/> if it is free (a restart keeps its port), else the first
        /// free one, and returns it; throws <see cref="SocketException"/> if all are busy.</summary>
        public int Start(int preferred = 0)
        {
            Stop();
            SocketException last = null;
            if (preferred >= FirstPort && preferred <= LastPort && TryBind(preferred, ref last)) return preferred;
            for (int port = FirstPort; port <= LastPort; port++)
                if (port != preferred && TryBind(port, ref last)) return port;
            throw last ?? new SocketException((int)SocketError.AddressAlreadyInUse);
        }

        bool TryBind(int port, ref SocketException last)
        {
            var l = new TcpListener(IPAddress.Any, port);
            try
            {
                l.Start();
                _listener = l;
                return true;
            }
            catch (SocketException e) { last = e; try { l.Stop(); } catch (SocketException) { } return false; }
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
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException || e is InvalidOperationException)
            {
                return false;   // a listener iOS took back while asleep: HostSession.Relisten makes a new one
            }
        }

        public void Stop()
        {
            var l = _listener;
            _listener = null;
            if (l == null) return;
            try { l.Stop(); } catch (Exception) { }
        }
    }
}
