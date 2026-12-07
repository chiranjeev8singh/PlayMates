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

        [Test]
        public void FromAddress_rejects_null_and_ipv6()
        {
            Assert.Throws<System.ArgumentException>(() => JoinCode.FromAddress(null));
            Assert.Throws<System.ArgumentException>(() => JoinCode.FromAddress(IPAddress.IPv6Loopback));
        }

        [Test]
        public void MischiefRace_tie_goes_to_lower_seat()
        {
            var m = new MischiefRace();
            m.Claim(3, 1.0, 1.0);
            m.Claim(1, 1.0, 1.01);
            m.Claim(2, 1.0, 1.02);
            Assert.IsTrue(m.TryResolve(1.1, out var w));
            Assert.AreEqual(1, w);
        }

        [Test]
        public void MischiefRace_empty_and_reset_do_not_resolve()
        {
            var m = new MischiefRace();
            Assert.IsFalse(m.TryResolve(5, out var w));
            Assert.AreEqual(-1, w);
            m.Claim(1, 1.0, 1.0);
            Assert.IsTrue(m.TryResolve(2, out w));
            m.Reset();
            Assert.IsFalse(m.TryResolve(3, out w));
            Assert.AreEqual(-1, w);
        }

        [Test]
        public void MischiefRace_window_boundary_is_exact()
        {
            var m = new MischiefRace();
            m.Claim(1, 1.0, 1.02);
            Assert.IsFalse(m.TryResolve(1.02 + 0.049, out _));
            Assert.IsTrue(m.TryResolve(1.02 + 0.050, out var w));
            Assert.AreEqual(1, w);
        }

        [Test]
        public void LagJudge_bounds_are_inclusive()
        {
            var j = new LagJudge(1);
            j.Opened(0, 1.0);
            j.Closed(0, 1.5);
            Assert.IsTrue(j.WasWhackable(0, 1.0));
            Assert.IsTrue(j.WasWhackable(0, 1.5));
            Assert.IsFalse(j.WasWhackable(0, 0.999));
            Assert.IsFalse(j.WasWhackable(0, 1.501));
        }

        [Test]
        public void LagJudge_open_span_counts_until_closed()
        {
            var j = new LagJudge(1);
            j.Opened(0, 1.0);
            Assert.IsTrue(j.WasWhackable(0, 50.0));
            Assert.IsFalse(j.WasWhackable(0, 0.5));
        }

        [Test]
        public void LagJudge_prunes_old_spans()
        {
            var j = new LagJudge(2);
            j.Opened(0, 1.0);
            j.Closed(0, 1.5);
            j.Opened(1, 3.6);   // latest is now more than 2 s after hole 0 closed
            Assert.IsFalse(j.WasWhackable(0, 1.2));
            Assert.IsTrue(j.WasWhackable(1, 4.0));
        }

        [Test]
        public void ClockSync_offset_follows_surviving_best_after_slide()
        {
            var c = new ClockSync();
            c.AddSample(1.0, 101.02, 1.04);   // rtt 0.04, offset 100 (will be evicted)
            for (int i = 0; i < 7; i++) c.AddSample(10 + i, 20 + i + 0.05, 10 + i + 0.10); // rtt 0.10, offset 10
            Assert.AreEqual(0.04, c.Rtt, 1e-9);
            Assert.AreEqual(100.0, c.Offset, 1e-9);
            c.AddSample(20, 30.05, 20.10);    // evicts the first
            Assert.AreEqual(0.10, c.Rtt, 1e-9);
            Assert.AreEqual(10.0, c.Offset, 1e-9);
        }

        [Test]
        public void Discovery_parses_json()
        {
            const string json = "[" +
                "{\"name\":\"Dad's game\",\"ip\":\"192.168.1.20\",\"port\":7777,\"txt\":\"players=2/4;v=1;n=Dad\"}," +
                "{\"name\":\"Mum \\\"the\\\" game\",\"ip\":\"192.168.1.21\",\"port\":7778,\"txt\":\"garbage;players=x\"}," +
                "{\"name\":\"No IP\",\"ip\":\"not-an-ip\",\"port\":1,\"txt\":\"v=1\"}" +
                "]";
            var games = FoundGame.Parse(json);
            Assert.AreEqual(2, games.Count);

            var a = games[0];
            Assert.AreEqual("Dad's game", a.Name);
            Assert.AreEqual(IPAddress.Parse("192.168.1.20"), a.Ip);
            Assert.AreEqual(7777, a.Port);
            Assert.AreEqual(2, a.Players);
            Assert.AreEqual(4, a.Max);
            Assert.AreEqual(1, a.Version);
            Assert.AreEqual("Dad", a.HostName);

            var b = games[1];
            Assert.AreEqual("Mum \"the\" game", b.Name);
            Assert.AreEqual(7778, b.Port);
            Assert.AreEqual(0, b.Players);
            Assert.AreEqual(4, b.Max);
            Assert.AreEqual(0, b.Version);

            Assert.AreEqual(0, FoundGame.Parse("").Count);
            Assert.AreEqual(0, FoundGame.Parse(null).Count);
            Assert.AreEqual(0, FoundGame.Parse("[").Count);
            Assert.AreEqual(0, FoundGame.Parse("[]").Count);
        }
    }
}
