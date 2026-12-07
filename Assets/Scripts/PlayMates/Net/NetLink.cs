using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Sockets;
using System.Threading;

namespace PlayMates.Net
{
    /// <summary>
    /// One TCP connection carrying length-prefixed frames. A background thread reads, another writes,
    /// so the game thread never blocks. Any socket error or malformed frame closes the link quietly.
    /// </summary>
    public sealed class NetLink
    {
        /// <summary>A link with no frame for this many seconds is considered dead.</summary>
        public const double SilenceTimeout = 2.0;

        readonly TcpClient _tcp;
        readonly NetworkStream _stream;
        readonly ConcurrentQueue<byte[]> _inbox = new ConcurrentQueue<byte[]>();
        readonly BlockingCollection<byte[]> _outbox = new BlockingCollection<byte[]>(new ConcurrentQueue<byte[]>());
        long _lastHeardTicks;
        int _closed;

        /// <summary>Latency estimate for this peer; the session fills it in.</summary>
        public ClockSync Clock { get; } = new ClockSync();

        /// <summary>False once closed, errored, or silent for too long.</summary>
        public bool Alive => Volatile.Read(ref _closed) == 0;

        /// <summary>NetClock time the last frame arrived (or the link was created).</summary>
        public double LastHeard => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _lastHeardTicks));

        public NetLink(TcpClient tcp)
        {
            _tcp = tcp;
            _tcp.NoDelay = true;
            _stream = tcp.GetStream();
            TouchHeard();
            new Thread(ReadLoop) { IsBackground = true, Name = "NetLink.Read" }.Start();
            new Thread(WriteLoop) { IsBackground = true, Name = "NetLink.Write" }.Start();
        }

        void TouchHeard() =>
            Interlocked.Exchange(ref _lastHeardTicks, BitConverter.DoubleToInt64Bits(NetClock.Now));

        /// <summary>Queues a full frame (from <see cref="NetWriter.ToFrame"/>); never blocks. No-op once closed.</summary>
        public void Send(byte[] frame)
        {
            if (frame == null || !Alive) return;
            try { _outbox.Add(frame); }
            catch (InvalidOperationException) { } // completed or disposed by Close
        }

        /// <summary>Pops the next received message, if any.</summary>
        public bool TryReceive(out NetReader msg)
        {
            msg = null;
            while (_inbox.TryDequeue(out var frame))
            {
                try { msg = new NetReader(frame); return true; }
                catch (InvalidDataException) { Close(); return false; }
            }
            return false;
        }

        /// <summary>Call every frame from the game thread; closes the link after too long without a frame.</summary>
        public void Tick(double now)
        {
            if (Alive && now - LastHeard > SilenceTimeout) Close();
        }

        /// <summary>Idempotent; unblocks both threads.</summary>
        public void Close()
        {
            if (Interlocked.Exchange(ref _closed, 1) != 0) return;
            try { _outbox.CompleteAdding(); } catch (ObjectDisposedException) { }
            try { _tcp.Client?.Shutdown(SocketShutdown.Both); } catch (Exception) { }
            try { _stream.Close(); } catch (Exception) { }
            try { _tcp.Close(); } catch (Exception) { }
        }

        void ReadLoop()
        {
            try
            {
                var reader = new FrameReader();
                var buf = new byte[4096];
                while (Alive)
                {
                    int n = _stream.Read(buf, 0, buf.Length);
                    if (n <= 0) break; // peer closed
                    reader.Feed(buf, n);
                    while (reader.TryNext(out var frame))
                    {
                        TouchHeard();
                        _inbox.Enqueue(frame);
                    }
                }
            }
            catch (Exception) { } // socket error or bad frame: just close
            Close();
        }

        void WriteLoop()
        {
            try
            {
                foreach (var frame in _outbox.GetConsumingEnumerable())
                {
                    _stream.Write(frame, 0, frame.Length);
                }
            }
            catch (Exception) { }
            Close();
        }
    }
}
