using System.Net;
using NUnit.Framework;

namespace PlayMates.Net.Tests
{
    public class NetLogicTests
    {
        [Test]
        public void JoinCode_round_trips_and_resolves()
        {
            var host = IPAddress.Parse("192.168.47.12");
            var self = IPAddress.Parse("192.168.47.3");
            Assert.AreEqual("47-12", JoinCode.FromAddress(host));

            Assert.IsTrue(JoinCode.TryResolve("47-12", self, out var a));
            Assert.AreEqual(host, a);
            Assert.IsTrue(JoinCode.TryResolve("47 12", self, out a));
            Assert.AreEqual(host, a);
            Assert.IsTrue(JoinCode.TryResolve("47.12", self, out a));
            Assert.AreEqual(host, a);
            Assert.IsTrue(JoinCode.TryResolve("10.0.0.9", self, out a));
            Assert.AreEqual(IPAddress.Parse("10.0.0.9"), a);
            Assert.IsTrue(JoinCode.TryResolve("10.0.0.9", null, out a));

            Assert.IsFalse(JoinCode.TryResolve("300-1", self, out _));
            Assert.IsFalse(JoinCode.TryResolve("", self, out _));
            Assert.IsFalse(JoinCode.TryResolve(null, self, out _));
            Assert.IsFalse(JoinCode.TryResolve("47-12", null, out _));
            Assert.IsFalse(JoinCode.TryResolve("a-b", self, out _));
        }

        [Test]
        public void ClockSync_uses_best_sample()
        {
            var c = new ClockSync();
            Assert.AreEqual(0, c.Rtt);
            Assert.AreEqual(0, c.Offset);
            c.AddSample(1.00, 11.10, 1.20);   // rtt 0.20
            c.AddSample(2.00, 12.02, 2.04);   // rtt 0.04, offset 10.00
            c.AddSample(3.00, 13.15, 3.30);   // rtt 0.30
            Assert.AreEqual(0.04, c.Rtt, 1e-9);
            Assert.AreEqual(0.02, c.OneWay, 1e-9);
            Assert.AreEqual(10.0, c.Offset, 1e-9);
            for (int i = 0; i < 8; i++) c.AddSample(5 + i, 15 + i + 0.05, 5 + i + 0.10);
            Assert.AreEqual(0.10, c.Rtt, 1e-9);
        }

        [Test]
        public void LagJudge_rewinds_within_cap()
        {
            var j = new LagJudge(4);
            j.Opened(2, 1.00);
            j.Closed(2, 1.50);
            Assert.IsTrue(j.WasWhackable(2, LagJudge.Rewind(1.56, 0.08)));
            Assert.IsFalse(j.WasWhackable(2, LagJudge.Rewind(1.70, 0.50)));
            Assert.IsFalse(j.WasWhackable(9, 1.2));
        }

        [Test]
        public void MischiefRace_picks_earliest_within_window()
        {
            var m = new MischiefRace();
            m.Claim(2, 1.010, 1.02);
            m.Claim(1, 1.000, 1.02);
            Assert.IsFalse(m.TryResolve(1.05, out var w));
            Assert.AreEqual(-1, w);
            Assert.IsTrue(m.TryResolve(1.071, out w));
            Assert.AreEqual(1, w);
        }
    }
}
