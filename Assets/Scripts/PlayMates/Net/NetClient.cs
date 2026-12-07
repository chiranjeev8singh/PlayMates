using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace PlayMates.Net
{
    /// <summary>Joiner side: opens one connection to the host.</summary>
    public static class NetClient
    {
        /// <summary>Returns a live link, or null on timeout or refusal. Never throws for those.</summary>
        public static async Task<NetLink> Connect(IPAddress ip, int port, double timeoutSeconds = 3.0)
        {
            var tcp = new TcpClient { NoDelay = true };
            try
            {
                var connect = tcp.ConnectAsync(ip, port);
                var winner = await Task.WhenAny(connect, Task.Delay(TimeSpan.FromSeconds(timeoutSeconds))).ConfigureAwait(false);
                if (winner != connect || connect.IsFaulted || !tcp.Connected)
                {
                    Abandon(tcp, connect);
                    return null;
                }
                return new NetLink(tcp);
            }
            catch (Exception)
            {
                try { tcp.Close(); } catch (Exception) { }
                return null;
            }
        }

        static void Abandon(TcpClient tcp, Task connect)
        {
            try { tcp.Close(); } catch (Exception) { }
            connect.ContinueWith(t => { var _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted); // observe
        }
    }
}
