namespace PlayMates.Net
{
    /// <summary>
    /// Estimates a joiner's latency and clock offset from the host, keeping the best (lowest RTT)
    /// of the last 8 ping samples.
    /// </summary>
    public class ClockSync
    {
        const int Window = 8;
        readonly double[] _rtt = new double[Window];
        readonly double[] _offset = new double[Window];
        int _count, _next;

        /// <summary>Round-trip time of the best recent sample (0 before any sample).</summary>
        public double Rtt { get; private set; }

        /// <summary>Estimated one-way delay.</summary>
        public double OneWay => Rtt / 2;

        /// <summary>Host clock minus local clock, from the best recent sample.</summary>
        public double Offset { get; private set; }

        /// <param name="sentLocal">Local time the ping left.</param>
        /// <param name="hostNow">Host clock when it answered.</param>
        /// <param name="recvLocal">Local time the answer arrived.</param>
        public void AddSample(double sentLocal, double hostNow, double recvLocal)
        {
            _rtt[_next] = recvLocal - sentLocal;
            _offset[_next] = hostNow - (sentLocal + recvLocal) / 2;
            _next = (_next + 1) % Window;
            if (_count < Window) _count++;

            int best = 0;
            for (int i = 1; i < _count; i++) if (_rtt[i] < _rtt[best]) best = i;
            Rtt = _rtt[best];
            Offset = _offset[best];
        }
    }
}
