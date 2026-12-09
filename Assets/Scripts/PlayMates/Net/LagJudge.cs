using System;
using System.Collections.Generic;

namespace PlayMates.Net
{
    /// <summary>Remembers when each hole was open so a late-arriving tap can be judged fairly.</summary>
    public class LagJudge
    {
        const double KeepSeconds = 2.0;
        const double MaxRewind = 0.150;

        struct Span { public double Open, Close; }

        readonly List<Span>[] _spans;
        double _latest;

        public LagJudge(int holes)
        {
            _spans = new List<Span>[holes];
            for (int i = 0; i < holes; i++) _spans[i] = new List<Span>();
        }

        public void Opened(int hole, double t)
        {
            if (!Valid(hole)) return;
            Seen(t);
            _spans[hole].Add(new Span { Open = t, Close = double.PositiveInfinity });
            Prune();
        }

        public void Closed(int hole, double t)
        {
            if (!Valid(hole)) return;
            Seen(t);
            var list = _spans[hole];
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (double.IsPositiveInfinity(list[i].Close))
                {
                    list[i] = new Span { Open = list[i].Open, Close = t };
                    break;
                }
            }
            Prune();
        }

        /// <summary>True if the hole was open at time <paramref name="t"/> (inclusive).</summary>
        public bool WasWhackable(int hole, double t)
        {
            if (!Valid(hole)) return false;
            foreach (var s in _spans[hole]) if (t >= s.Open && t <= s.Close) return true;
            return false;
        }

        /// <summary>True if <paramref name="t"/> falls in the hole's latest opening (inclusive): the critter
        /// there now (or last) was whackable at that moment. A tap made before a newer critter rose, or after
        /// the last one went, is false; so is a hole with no history.</summary>
        public bool InLatestOpening(int hole, double t)
        {
            if (!Valid(hole)) return false;
            var list = _spans[hole];
            if (list.Count == 0) return false;
            var s = list[list.Count - 1];
            return t >= s.Open && t <= s.Close;
        }

        /// <summary>Winds an arrival time back by the one-way delay, capped so cheats can't claim huge lag.</summary>
        public static double Rewind(double arrival, double oneWay) => arrival - Math.Min(oneWay, MaxRewind);

        bool Valid(int hole) => hole >= 0 && hole < _spans.Length;

        void Seen(double t) { if (t > _latest) _latest = t; }

        void Prune()
        {
            foreach (var list in _spans) list.RemoveAll(s => s.Close < _latest - KeepSeconds);
        }
    }

    /// <summary>Settles "who grabbed the mischief mole first" fairly once every nearby claim has had time to arrive.</summary>
    public class MischiefRace
    {
        const double WindowSeconds = 0.050;

        bool _any;
        double _firstNow;
        int _seat = -1;
        double _bestT;

        public void Claim(int seat, double correctedT, double now)
        {
            if (!_any)
            {
                _any = true;
                _firstNow = now;
                _seat = seat;
                _bestT = correctedT;
                return;
            }
            if (correctedT < _bestT || (correctedT == _bestT && seat < _seat))
            {
                _seat = seat;
                _bestT = correctedT;
            }
        }

        /// <summary>True (with the winner) once the window after the first claim has passed; call Reset() afterwards.</summary>
        public bool TryResolve(double now, out int winner)
        {
            winner = -1;
            if (!_any || now - _firstNow < WindowSeconds - 1e-9) return false;
            winner = _seat;
            return true;
        }

        public void Reset()
        {
            _any = false;
            _seat = -1;
            _bestT = 0;
            _firstNow = 0;
        }
    }
}
