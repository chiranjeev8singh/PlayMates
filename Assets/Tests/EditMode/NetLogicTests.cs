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
        public void LagJudge_latest_opening_decides_a_late_tap()
        {
            var j = new LagJudge(1);
            Assert.IsFalse(j.InLatestOpening(0, 1.0), "no history: a miss");
            j.Opened(0, 1.0);
            Assert.IsTrue(j.InLatestOpening(0, 1.2), "still up");
            j.Closed(0, 1.5);
            Assert.IsTrue(j.InLatestOpening(0, 1.4), "tapped in time, judged after it went");
            Assert.IsFalse(j.InLatestOpening(0, 1.6), "tapped after it went");
            j.Opened(0, 2.0);
            Assert.IsFalse(j.InLatestOpening(0, 1.4), "an old opening can't score on the new critter");
            Assert.IsFalse(j.InLatestOpening(0, 1.9), "tapped on the empty hole before the new one rose");
            Assert.IsTrue(j.InLatestOpening(0, 2.0), "inclusive from the new opening");
        }

        [Test]
        public void LocalAddress_picks_wifi_only()
        {
            IPAddress A(string s) => IPAddress.Parse(s);
            var cell = ("pdp_ip0", A("10.20.30.40"));
            var vpn = ("utun3", A("100.64.0.2"));
            var wifi = ("en0", A("192.168.1.23"));
            var lan = ("en7", A("192.168.2.5"));
            var hotspot = ("bridge100", A("172.20.10.1"));
            var linkLocal = ("en0", A("169.254.3.4"));
            var v6 = ("en0", IPAddress.IPv6Loopback);

            Assert.AreEqual(A("192.168.1.23"), LocalAddress.Pick(new[] { cell, vpn, lan, hotspot, wifi }), "en0 first");
            Assert.AreEqual(A("192.168.2.5"), LocalAddress.Pick(new[] { cell, hotspot, lan }), "then any en*");
            Assert.AreEqual(A("172.20.10.1"), LocalAddress.Pick(new[] { cell, vpn, hotspot }), "then a hotspot bridge");
            Assert.IsNull(LocalAddress.Pick(new[] { cell, vpn, linkLocal, v6 }), "no Wi-Fi: nothing");
            Assert.IsNull(LocalAddress.Pick(new[] { ("lo0", IPAddress.Loopback), ("enx", A("192.168.9.9")) }));

            // Names in Apple's scheme: the Wi-Fi rule applies (a phone on cellular only has no code).
            Assert.IsTrue(LocalAddress.KnowsNames(new[] { cell }));
            Assert.IsTrue(LocalAddress.KnowsNames(new[] { wifi }));
            // Names we don't know (another platform's, or blank): fall back to any LAN address.
            var odd = new[] { ("Wi-Fi 2", A("169.254.1.1")), ("Wi-Fi 2", A("192.168.5.6")) };
            Assert.IsFalse(LocalAddress.KnowsNames(odd));
            Assert.IsFalse(LocalAddress.KnowsNames(new[] { ("", A("10.0.0.2")), ((string)null, A("10.0.0.3")) }));
            Assert.AreEqual(A("192.168.5.6"), LocalAddress.PickAny(odd));
            Assert.IsNull(LocalAddress.PickAny(new[] { linkLocal, v6 }));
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

        // ── Session names and the host relay (Task 6a) ──────────────────────────────────

        [Test]
        public void Names_are_trimmed_cleaned_and_capped()
        {
            Assert.AreEqual("Dad", NetNames.Clean("  Dad  "));
            Assert.AreEqual("abc", NetNames.Clean("a;b=c"));
            Assert.AreEqual("Player", NetNames.Clean("  ;= "));
            Assert.AreEqual("Player", NetNames.Clean(null));
            Assert.AreEqual("ABCDEFGHIJKLMNOP", NetNames.Clean("ABCDEFGHIJKLMNOPQRS"));
            // 20 emoji: capped at 16 whole characters, never half a surrogate pair.
            string emoji = string.Concat(System.Linq.Enumerable.Repeat("\U0001F600", 20));
            string c = NetNames.Clean(emoji);
            Assert.AreEqual(32, c.Length);
            Assert.IsFalse(char.IsHighSurrogate(c[c.Length - 1]));
        }

        [Test]
        public void Service_name_fits_bonjour()
        {
            Assert.AreEqual("Dad's game", NetNames.ServiceName("Dad"));
            string emoji = NetNames.Clean(string.Concat(System.Linq.Enumerable.Repeat("\U0001F600", 16)));
            string svc = NetNames.ServiceName(emoji);
            Assert.LessOrEqual(System.Text.Encoding.UTF8.GetByteCount(svc), 63);
            Assert.IsTrue(svc.EndsWith("'s game"));
            Assert.IsFalse(svc.Contains("\uFFFD"));
            Assert.AreEqual("players=2/4;v=" + NetProtocol.Version + ";n=Dad", NetNames.Txt(2, "Dad"));
        }

        sealed class Sent
        {
            public readonly System.Collections.Generic.List<(int seat, NetReader m)> All = new System.Collections.Generic.List<(int, NetReader)>();
            public void Add(int seat, byte[] frame) => All.Add((seat, new NetReader(frame)));
        }

        static Hud MakeHud(short a, short b, short secs) =>
            new Hud { Scores = new[] { a, b }, Secs = secs, Hurry = false, Streak = 0, Leader = -1 };

        [Test]
        public void Relay_sends_board_events_to_that_seat_only()
        {
            var sent = new Sent();
            var relay = new SeatRelay(s => s == 1 || s == 2, sent.Add);
            relay.Pop(0, 4, 0, -1, 12);          // the host's own board: nothing to send
            relay.Pop(1, 4, 3, -1, 12);
            relay.Duck(1, 4, true);
            relay.Dent(2, 5);
            relay.Whack(2, 5, 3, 1, 3);
            relay.Miss(1, 0);
            Assert.AreEqual(5, sent.All.Count);
            Assert.AreEqual(1, sent.All[0].seat);
            var pop = Board.Read(sent.All[0].m);
            Assert.AreEqual(Msg.Board, sent.All[0].m.Type);
            Assert.AreEqual(BoardOp.Pop, pop.Op); Assert.AreEqual(4, pop.Hole); Assert.AreEqual(3, pop.Kind);
            Assert.AreEqual(-1, pop.Team); Assert.AreEqual(12, pop.Ticks);
            var duck = Board.Read(sent.All[1].m);
            Assert.AreEqual(BoardOp.Duck, duck.Op); Assert.IsTrue(duck.Grace);
            Assert.AreEqual(BoardOp.Dent, Board.Read(sent.All[2].m).Op);
            var whack = Board.Read(sent.All[3].m);
            Assert.AreEqual(2, sent.All[3].seat);
            Assert.AreEqual(BoardOp.Whack, whack.Op); Assert.AreEqual(3, whack.Points); Assert.AreEqual(1, whack.Team);
            Assert.AreEqual(BoardOp.Miss, Board.Read(sent.All[4].m).Op);
        }

        [Test]
        public void Relay_sends_a_bomb_to_both_remote_ends()
        {
            var sent = new Sent();
            var relay = new SeatRelay(s => s == 1 || s == 2, sent.Add);
            relay.Bomb(1, 2);
            relay.Bomb(0, 1);
            Assert.AreEqual(3, sent.All.Count);
            Assert.AreEqual(1, sent.All[0].seat); Assert.AreEqual(2, sent.All[1].seat);
            Assert.AreEqual(1, sent.All[2].seat);
            var b = Bomb.Read(sent.All[2].m);
            Assert.AreEqual(Msg.Bomb, sent.All[2].m.Type);
            Assert.AreEqual(0, b.From); Assert.AreEqual(1, b.To);
        }

        [Test]
        public void Relay_throttles_hud_but_never_loses_the_last_one()
        {
            var sent = new Sent();
            var relay = new SeatRelay(s => s == 1, sent.Add);
            relay.Hud(0, MakeHud(1, 0, 60), 10.0);       // local seat: never sent
            relay.Hud(1, MakeHud(1, 0, 60), 10.0);
            Assert.AreEqual(1, sent.All.Count);
            relay.Hud(1, MakeHud(1, 0, 60), 10.2);       // same content (fresh array): skipped
            Assert.AreEqual(1, sent.All.Count);
            relay.Hud(1, MakeHud(2, 0, 60), 10.25);      // changed: sent
            Assert.AreEqual(2, sent.All.Count);
            relay.Hud(1, MakeHud(3, 0, 60), 10.28);      // changed again too soon: held
            relay.Hud(1, MakeHud(4, 0, 60), 10.30);
            Assert.AreEqual(2, sent.All.Count);
            relay.Flush(10.32);                           // still too soon
            Assert.AreEqual(2, sent.All.Count);
            relay.Flush(10.36);                           // the held one goes, newest content
            Assert.AreEqual(3, sent.All.Count);
            Assert.AreEqual(Msg.Hud, sent.All[2].m.Type);
            Assert.AreEqual(4, Hud.Read(sent.All[2].m).Scores[0]);
            relay.Flush(10.6);                            // nothing left
            Assert.AreEqual(3, sent.All.Count);
            relay.Hud(1, MakeHud(4, 0, 59), 10.7);       // the clock moving is a change
            Assert.AreEqual(4, sent.All.Count);
        }
    }
}
