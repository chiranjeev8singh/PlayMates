using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PlayMates.Net
{
    /// <summary>Wire protocol constants for Wi-Fi multiplayer.</summary>
    public static class NetProtocol
    {
        /// <summary>Bumped whenever the wire format changes; joiners with a different version are refused.</summary>
        public const int Version = 1;

        /// <summary>Largest frame body (type + payload) we will accept.</summary>
        public const int MaxFrame = 64 * 1024;
    }

    /// <summary>Message type tag: the first byte after the length prefix.</summary>
    public enum Msg : byte
    {
        // Joiner to host
        Hello = 1,
        Tap = 2,
        PauseReq = 3,
        SetLevel = 4,
        Leave = 5,
        Rename = 6,
        // Host to joiner: connection and lobby
        Welcome = 10,
        Refuse = 11,
        Lobby = 12,
        // Host to joiner: round
        Start = 20,
        Board = 21,
        Hud = 22,
        Bomb = 23,
        RoundEnd = 24,
        // Host to joiner: pause and after the round
        Paused = 30,
        After = 31,
        // Both ways
        Ping = 40,
        Pong = 41,
    }

    /// <summary>Builds a message payload (little-endian) and wraps it into a length-prefixed frame.</summary>
    public sealed class NetWriter
    {
        readonly MemoryStream _ms = new MemoryStream();

        public void Byte(byte v) => _ms.WriteByte(v);
        public void Bool(bool v) => _ms.WriteByte(v ? (byte)1 : (byte)0);

        public void Short(short v)
        {
            Span<byte> b = stackalloc byte[2];
            BinaryPrimitives.WriteInt16LittleEndian(b, v);
            _ms.Write(b);
        }

        public void Int(int v)
        {
            Span<byte> b = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(b, v);
            _ms.Write(b);
        }

        public void Float(float v) => Int(BitConverter.SingleToInt32Bits(v));

        public void Double(double v)
        {
            Span<byte> b = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(b, BitConverter.DoubleToInt64Bits(v));
            _ms.Write(b);
        }

        /// <summary>UTF-8 with a ushort byte-length prefix. Null is sent as empty.</summary>
        public void Str(string s)
        {
            var bytes = Encoding.UTF8.GetBytes(s ?? "");
            if (bytes.Length > ushort.MaxValue) throw new ArgumentException("String too long");
            Span<byte> b = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16LittleEndian(b, (ushort)bytes.Length);
            _ms.Write(b);
            _ms.Write(bytes, 0, bytes.Length);
        }

        /// <summary>Frame = int32 LE length (of type + payload), type byte, payload.</summary>
        public byte[] ToFrame(Msg type)
        {
            int bodyLen = 1 + (int)_ms.Length;
            if (bodyLen > NetProtocol.MaxFrame) throw new InvalidDataException("Frame too large");
            var frame = new byte[4 + bodyLen];
            BinaryPrimitives.WriteInt32LittleEndian(frame, bodyLen);
            frame[4] = (byte)type;
            _ms.GetBuffer().AsSpan(0, (int)_ms.Length).CopyTo(frame.AsSpan(5));
            return frame;
        }
    }

    /// <summary>Reads a whole frame (as produced by <see cref="NetWriter.ToFrame"/>).</summary>
    public sealed class NetReader
    {
        readonly byte[] _buf;
        int _pos;

        public Msg Type { get; }

        public NetReader(byte[] frame)
        {
            if (frame == null || frame.Length < 5) throw new InvalidDataException("Frame too short");
            _buf = frame;
            Type = (Msg)frame[4];
            _pos = 5;
        }

        void Need(int n)
        {
            if (_pos + n > _buf.Length) throw new InvalidDataException("Frame truncated");
        }

        public byte Byte() { Need(1); return _buf[_pos++]; }
        public bool Bool() => Byte() != 0;

        public short Short()
        {
            Need(2);
            var v = BinaryPrimitives.ReadInt16LittleEndian(_buf.AsSpan(_pos, 2));
            _pos += 2;
            return v;
        }

        public int Int()
        {
            Need(4);
            var v = BinaryPrimitives.ReadInt32LittleEndian(_buf.AsSpan(_pos, 4));
            _pos += 4;
            return v;
        }

        public float Float() => BitConverter.Int32BitsToSingle(Int());

        public double Double()
        {
            Need(8);
            var v = BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(_buf.AsSpan(_pos, 8)));
            _pos += 8;
            return v;
        }

        public string Str()
        {
            Need(2);
            int len = BinaryPrimitives.ReadUInt16LittleEndian(_buf.AsSpan(_pos, 2));
            _pos += 2;
            Need(len);
            var s = Encoding.UTF8.GetString(_buf, _pos, len);
            _pos += len;
            return s;
        }
    }

    /// <summary>Reassembles frames from a TCP byte stream, however the bytes are chunked.</summary>
    public sealed class FrameReader
    {
        readonly List<byte> _pending = new List<byte>();

        public void Feed(byte[] buf, int count)
        {
            for (int i = 0; i < count; i++) _pending.Add(buf[i]);
        }

        /// <summary>Returns the next complete frame (length prefix included), or false if more bytes are needed.</summary>
        public bool TryNext(out byte[] frame)
        {
            frame = null;
            if (_pending.Count < 4) return false;
            int len = _pending[0] | (_pending[1] << 8) | (_pending[2] << 16) | (_pending[3] << 24);
            if (len < 1 || len > NetProtocol.MaxFrame)
                throw new InvalidDataException("Bad frame length " + len);
            if (_pending.Count < 4 + len) return false;
            frame = _pending.GetRange(0, 4 + len).ToArray();
            _pending.RemoveRange(0, 4 + len);
            return true;
        }
    }
}
