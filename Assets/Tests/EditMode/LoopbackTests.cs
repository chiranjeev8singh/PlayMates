using System;
using System.Diagnostics;
using System.Net;
using System.Threading;
using NUnit.Framework;

namespace PlayMates.Net.Tests
{
    public class LoopbackTests
    {
        NetHost _host;
        NetLink _hostSide, _client;

        [TearDown]
        public void TearDown()
        {
            _client?.Close();
            _hostSide?.Close();
            _host?.Stop();
            _client = null; _hostSide = null; _host = null;
        }

        static bool WaitFor(Func<bool> cond, double seconds = 3.0)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                if (cond()) return true;
                Thread.Sleep(5);
            }
            return cond();
        }

        void Connect()
        {
            _host = new NetHost();
            int port = _host.Start();
            var task = NetClient.Connect(IPAddress.Loopback, port, 3.0);
            Assert.IsTrue(WaitFor(() => _host.AcceptPending(out _hostSide)), "host never accepted");
            Assert.IsTrue(task.Wait(3000));
            _client = task.Result;
            Assert.IsNotNull(_client);
        }

        static byte[] Frame<T>(Msg type, Action<NetWriter> write)
        {
            var w = new NetWriter();
            write(w);
            return w.ToFrame(type);
        }

        [Test]
        public void Hello_gets_welcome()
        {
            Connect();
            _client.Send(Frame<Hello>(Msg.Hello, w => new Hello { Proto = NetProtocol.Version, Name = "Mo", AppVersion = "1" }.Write(w)));
            NetReader got = null;
            Assert.IsTrue(WaitFor(() => _hostSide.TryReceive(out got)));
            Assert.AreEqual(Msg.Hello, got.Type);
            Assert.AreEqual("Mo", Hello.Read(got).Name);

            _hostSide.Send(Frame<Welcome>(Msg.Welcome, w => new Welcome { Seat = 1 }.Write(w)));
            NetReader back = null;
            Assert.IsTrue(WaitFor(() => _client.TryReceive(out back)));
            Assert.AreEqual(Msg.Welcome, back.Type);
            Assert.AreEqual(1, Welcome.Read(back).Seat);
        }

        [Test]
        public void Taps_arrive_in_order()
        {
            Connect();
            for (int i = 0; i < 50; i++)
            {
                byte hole = (byte)(i % 9);
                _client.Send(Frame<Tap>(Msg.Tap, w => new Tap { Hole = hole }.Write(w)));
            }
            int n = 0;
            WaitFor(() =>
            {
                while (_hostSide.TryReceive(out var r))
                {
                    Assert.AreEqual(Msg.Tap, r.Type);
                    Assert.AreEqual(n % 9, Tap.Read(r).Hole);
                    n++;
                }
                return n == 50;
            });
            Assert.AreEqual(50, n);
        }

        [Test]
        public void Closed_client_is_detected()
        {
            Connect();
            Assert.IsTrue(_hostSide.Alive);
            _client.Close();
            Assert.IsFalse(_client.Alive);
            Assert.IsTrue(WaitFor(() => !_hostSide.Alive, 2.5), "host never noticed the close");
        }

        [Test]
        public void Silent_link_times_out_on_tick()
        {
            Connect();
            Assert.IsTrue(_hostSide.Alive);
            _hostSide.Tick(_hostSide.LastHeard + 1.0);
            Assert.IsTrue(_hostSide.Alive);
            _hostSide.Tick(_hostSide.LastHeard + 2.5);
            Assert.IsFalse(_hostSide.Alive);
        }

        [Test]
        public void Connect_to_nobody_times_out()
        {
            var sw = Stopwatch.StartNew();
            var task = NetClient.Connect(IPAddress.Loopback, 47499, 3.0);
            Assert.IsTrue(task.Wait(4000));
            Assert.IsNull(task.Result);
            Assert.Less(sw.Elapsed.TotalSeconds, 3.5);
        }

        [Test]
        public void Frame_sent_just_before_Close_is_still_delivered()
        {
            Connect();
            _hostSide.Send(Frame<Welcome>(Msg.Welcome, w => new Welcome { Seat = 3 }.Write(w)));
            _hostSide.Close();
            Assert.IsFalse(_hostSide.Alive);
            NetReader got = null;
            Assert.IsTrue(WaitFor(() => _client.TryReceive(out got)), "queued frame lost on Close");
            Assert.AreEqual(3, Welcome.Read(got).Seat);
            Assert.IsTrue(WaitFor(() => !_client.Alive, 2.5), "client never saw the close");
        }

        [Test]
        public void Connect_to_unroutable_address_really_times_out()
        {
            var sw = Stopwatch.StartNew();
            var task = NetClient.Connect(IPAddress.Parse("10.255.255.1"), 47470, 0.5);
            Assert.IsTrue(task.Wait(3000));
            double t = sw.Elapsed.TotalSeconds;
            Assert.IsNull(task.Result);
            if (t < 0.1) Assert.Inconclusive("OS refused the route instantly (" + t + " s); timeout path not exercised");
            Assert.LessOrEqual(t, 1.0);
        }

        // ── Session (Task 6a) ────────────────────────────────────────────────────────

        [Test]
        public void Lobby_assigns_lowest_free_seat()
        {
            var lobby = new HostLobby("Host");
            Assert.AreEqual(1, lobby.Join("A"));
            Assert.AreEqual(2, lobby.Join("B"));
            lobby.Leave(1);
            Assert.AreEqual(1, lobby.Join("C"));
            Assert.AreEqual("C", lobby.Seats[1].Name);
            Assert.AreEqual(HostLobby.Human, lobby.Seats[0].State, "the host sits in seat 0");
            Assert.IsNull(lobby.Reason);
        }

        [Test]
        public void Refuses_join_while_round_running()
        {
            var lobby = new HostLobby("Host");
            lobby.InRound = true;
            Assert.AreEqual(-1, lobby.Join("A"));
            Assert.AreEqual("inround", lobby.Reason);

            var ok = lobby.Admit(new Hello { Proto = NetProtocol.Version, Name = "A" }, out _, out var r);
            Assert.IsFalse(ok);
            Assert.AreEqual("inround", r.Reason);
            Assert.AreEqual(HostLobby.Empty, lobby.Seats[1].State, "a refusal leaves the lobby alone");
        }

        [Test]
        public void Refusal_order_is_update_then_inround_then_full()
        {
            var lobby = new HostLobby("Host");
            lobby.Join("A"); lobby.Join("B"); lobby.Join("C");
            Assert.AreEqual(-1, lobby.Join("D"));
            Assert.AreEqual("full", lobby.Reason);
            lobby.InRound = true;
            Assert.IsFalse(lobby.Admit(new Hello { Proto = NetProtocol.Version, Name = "D" }, out _, out var r));
            Assert.AreEqual("inround", r.Reason);
            Assert.IsFalse(lobby.Admit(new Hello { Proto = 99, Name = "D" }, out _, out r));
            Assert.AreEqual("update", r.Reason);
        }

        // A raw client against a real HostSession: the host's own refuse-then-close path, nothing faked.
        // Returns the refusal reason the client heard; asserts the host hung up and the seat stayed free.
        string RefusedByRealHost(HostSession host, byte[] hello)
        {
            int port = host.Start();
            var task = NetClient.Connect(IPAddress.Loopback, port, 3.0);
            Assert.IsTrue(task.Wait(3000));
            _client = task.Result;
            Assert.IsNotNull(_client);
            _client.Send(hello);

            NetReader back = null;
            Assert.IsTrue(WaitFor(() => { host.Pump(NetClock.Now); return _client.TryReceive(out back); }), "no reply from the host");
            Assert.AreEqual(Msg.Refuse, back.Type);
            string reason = Refuse.Read(back).Reason;
            // The test never closes _client: going dead proves the host hung up.
            Assert.IsTrue(WaitFor(() => { host.Pump(NetClock.Now); return !_client.Alive; }, 2.5), "host never hung up");
            Assert.IsNull(host.Links[1], "a refused joiner holds no seat");
            Assert.AreEqual(HostLobby.Empty, host.Lobby.Seats[1].State);
            return reason;
        }

        [Test]
        public void Version_mismatch_refused()
        {
            var host = new HostSession("Host");
            try
            {
                var hello = Frames.Hello(new Hello { Proto = 99, Name = "Old", AppVersion = "0.9" });
                Assert.AreEqual("update", RefusedByRealHost(host, hello));
            }
            finally { host.Stop(); }
        }

        [Test]
        public void Version_mismatch_refused_even_if_the_rest_of_hello_is_different()
        {
            var host = new HostSession("Host");
            try
            {
                // A future Hello: Proto first, then bytes this version can't parse (a 0xFFFF string length).
                var hello = Frames.Make(Msg.Hello, w => { w.Int(99); w.Byte(0xFF); w.Byte(0xFF); w.Byte(0x7F); });
                Assert.AreEqual("update", RefusedByRealHost(host, hello));
            }
            finally { host.Stop(); }
        }

        [Test]
        public void Real_host_refuses_join_while_round_running()
        {
            var host = new HostSession("Host");
            try
            {
                host.Lobby.InRound = true;
                var hello = Frames.Hello(new Hello { Proto = NetProtocol.Version, Name = "Late", AppVersion = "1" });
                Assert.AreEqual("inround", RefusedByRealHost(host, hello));
            }
            finally { host.Stop(); }
        }

        [Test]
        public void Joiners_get_the_lobby_and_see_each_other_arrive()
        {
            var host = new HostSession("Host");
            JoinerSession a = null, b = null;
            try
            {
                int port = host.Start();
                int hostChanges = 0;
                host.LobbyChanged += () => hostChanges++;

                a = new JoinerSession("Ann", "1");
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Seat == 1 && a.HasLobby && a.Lobby.Seats[1].Name == "Ann", a), "Ann never got her lobby");
                Assert.AreEqual(JoinerSession.Phase.In, a.Current);
                Assert.AreEqual("Host", a.Lobby.Seats[0].Name);
                Assert.AreEqual(HostLobby.Empty, a.Lobby.Seats[2].State);

                b = new JoinerSession(" Bo;b= ", "1");
                b.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Lobby.Seats[2].State == HostLobby.Human && b.Seat == 2, a, b), "Ann never saw Bob arrive");
                Assert.AreEqual("Bob", a.Lobby.Seats[2].Name, "the host cleans names");
                Assert.IsNotNull(host.Links[1]); Assert.IsNotNull(host.Links[2]); Assert.IsNull(host.Links[3]);
                Assert.Greater(hostChanges, 1);

                // Host-side lobby edits reach everyone.
                host.AddBot();
                host.SetDifficulty(2);
                Assert.IsTrue(Pump(host, () => b.Lobby.Seats[3].State == HostLobby.Bot && b.Lobby.Difficulty == 2, a, b), "bot never showed");

                // A joiner's own level goes up and comes back.
                a.SetLevel(1);
                Assert.IsTrue(Pump(host, () => b.Lobby.Seats[1].Level == 1, a, b), "level never came back");

                // Clocks: both ends learn the round trip.
                Assert.IsTrue(Pump(host, () => a.Link.Clock.Rtt > 0 && host.Links[1].Clock.Rtt > 0, a, b), "no RTT");

                // Ann leaves: her seat frees and Bob hears about it.
                int left = -1;
                host.SeatLeft += s => left = s;
                a.Leave();
                Assert.IsTrue(Pump(host, () => b.Lobby.Seats[1].State == HostLobby.Empty, b), "Bob never saw Ann go");
                Assert.AreEqual(1, left);
                Assert.IsNull(host.Links[1]);
            }
            finally
            {
                a?.Leave(); b?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Host_gone_ends_the_joiner()
        {
            var host = new HostSession("Host");
            JoinerSession a = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                string ended = null;
                a.Ended += why => ended = why;
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Current == JoinerSession.Phase.In, a));
                host.Stop();
                Assert.IsTrue(WaitFor(() => { a.Pump(NetClock.Now); return ended != null; }, 3.0), "joiner never noticed");
                Assert.AreEqual(JoinerSession.Lost, ended);
            }
            finally { a?.Leave(); host.Stop(); }
        }

        [Test]
        public void Joiner_refused_when_full_hears_why()
        {
            var host = new HostSession("Host");
            JoinerSession d = null;
            try
            {
                int port = host.Start();
                host.AddBot(); host.AddBot(); host.AddBot();
                d = new JoinerSession("Dee", "1");
                string ended = null;
                d.Ended += why => ended = why;
                d.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => ended != null, d), "never refused");
                Assert.AreEqual("full", ended);
                Assert.AreEqual(JoinerSession.Phase.Over, d.Current);
            }
            finally { d?.Leave(); host.Stop(); }
        }

        [Test]
        public void Round_start_closes_gaps_and_tells_each_joiner_its_seat()
        {
            var host = new HostSession("Host");
            JoinerSession a = null, b = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Seat == 1, a), "Ann never seated");
                b = new JoinerSession("Bob", "1");
                b.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => b.Seat == 2, a, b), "Bob never seated");
                host.AddBot();   // seat 3
                a.Leave();
                Assert.IsTrue(Pump(host, () => host.Lobby.Seats[1].State == HostLobby.Empty, b), "Ann never left");

                Start got = default; bool heard = false;
                b.RoundStart += (s, at) => { got = s; heard = true; };
                int players = host.BeginRound(1.0, out float delay);

                // [Host, empty, Bob, Bot] plays as [Host, Bob, Bot]: seats 0..n-1 with no gap.
                Assert.AreEqual(3, players);
                Assert.IsTrue(host.Lobby.InRound);
                Assert.AreEqual("Bob", host.Lobby.Seats[1].Name);
                Assert.AreEqual(HostLobby.Bot, host.Lobby.Seats[2].State);
                Assert.AreEqual(HostLobby.Empty, host.Lobby.Seats[3].State);
                Assert.IsNotNull(host.Links[1]); Assert.IsNull(host.Links[2]); Assert.IsNull(host.Links[3]);
                Assert.GreaterOrEqual(delay, 1.0f);

                Assert.IsTrue(Pump(host, () => heard, b), "Bob never heard Start");
                Assert.AreEqual(1, got.YourSeat);
                Assert.AreEqual(3, got.Players);
                Assert.AreEqual(delay, got.DelaySeconds, 1e-6);
                Assert.AreEqual(1, b.Seat, "the joiner takes its new seat");
                Assert.AreEqual("Bob", b.Lobby.Seats[1].Name, "the lobby came before Start");

                // Bob's taps now come from seat 1.
                int tapSeat = -1;
                host.SeatMessage += (s, m) => { if (m.Type == Msg.Tap) tapSeat = s; };
                b.Link.Send(Frames.Tap(4));
                Assert.IsTrue(Pump(host, () => tapSeat >= 0, b), "tap never arrived");
                Assert.AreEqual(1, tapSeat);
            }
            finally
            {
                a?.Leave(); b?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Level_asked_before_welcome_is_kept()
        {
            var host = new HostSession("Host");
            JoinerSession a = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                a.Connect(IPAddress.Loopback, port);
                a.SetLevel(2);   // before the Welcome: remembered, sent once seated
                Assert.IsTrue(Pump(host, () => host.Lobby.Seats[1].Level == 2 && a.HasLobby && a.Lobby.Seats[1].Level == 2, a),
                    "the early level was lost");
            }
            finally
            {
                a?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Host_rename_reaches_the_joiner()
        {
            var host = new HostSession("Host");
            JoinerSession a = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Seat == 1 && a.HasLobby, a), "Ann never seated");
                host.Rename(0, "  Dad;=  ");
                host.Rename(2, "Nobody");   // an empty seat has no name to change
                Assert.IsTrue(Pump(host, () => a.Lobby.Seats[0].Name == "Dad", a), "the new name never arrived");
                Assert.AreEqual("", a.Lobby.Seats[2].Name);
                Assert.AreEqual(HostLobby.Empty, host.Lobby.Seats[2].State);
            }
            finally
            {
                a?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Joiner_rename_in_a_full_lobby_keeps_seat_and_level()
        {
            var host = new HostSession("Host");
            JoinerSession a = null, b = null, c = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1"); a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Seat == 1, a), "Ann never seated");
                b = new JoinerSession("Ben", "1"); b.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => b.Seat == 2, a, b), "Ben never seated");
                c = new JoinerSession("Cat", "1"); c.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => c.Seat == 3, a, b, c), "Cat never seated");
                b.SetLevel(1);   // KID
                Assert.IsTrue(Pump(host, () => host.Lobby.Seats[2].Level == 1, a, b, c), "level never arrived");
                Assert.AreEqual(4, host.Lobby.Taken);

                b.Rename("  Bea;  ");
                Assert.IsTrue(Pump(host, () => a.Lobby.Seats[2].Name == "Bea" && b.Lobby.Seats[2].Name == "Bea" && c.Lobby.Seats[2].Name == "Bea", a, b, c),
                    "not every phone saw the new name");
                Assert.AreEqual("Bea", host.Lobby.Seats[2].Name);
                Assert.AreEqual(2, b.Seat);
                Assert.AreEqual(JoinerSession.Phase.In, b.Current);
                Assert.AreEqual(HostLobby.Human, host.Lobby.Seats[2].State);
                Assert.AreEqual(1, host.Lobby.Seats[2].Level, "KID was lost");
                Assert.AreEqual(1, b.Lobby.Seats[2].Level);
                Assert.AreEqual(4, host.Lobby.Taken);
                Assert.AreEqual("Ann", host.Lobby.Seats[1].Name);
                Assert.AreEqual("Cat", host.Lobby.Seats[3].Name);
            }
            finally
            {
                a?.Leave(); b?.Leave(); c?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Rename_asked_before_welcome_is_kept()
        {
            var host = new HostSession("Host");
            JoinerSession a = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                a.Rename("Annie");   // before even connecting
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.HasLobby && a.Lobby.Seats[1].Name == "Annie", a), "the early name was lost");
            }
            finally
            {
                a?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Person_cannot_be_removed_mid_round()
        {
            var host = new HostSession("Host");
            JoinerSession a = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Seat == 1, a), "Ann never seated");
                host.BeginRound(1.0, out _);
                host.RemoveSeat(1);
                Pump(host, () => false, a);   // 3 s: nothing must change
                Assert.AreEqual(JoinerSession.Phase.In, a.Current);
                Assert.AreEqual(HostLobby.Human, host.Lobby.Seats[1].State);
                Assert.IsTrue(host.IsRemote(1));
            }
            finally
            {
                a?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Paused_host_keeps_joiners_waiting_past_the_silence_limit()
        {
            var host = new HostSession("Host");
            JoinerSession a = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Seat == 1, a), "Ann never seated");
                bool? heard = null;
                a.PausedChanged += on => heard = on;
                host.SetPaused(true);
                Assert.IsTrue(Pump(host, () => a.HostPaused, a), "Ann never heard the pause");
                Assert.AreEqual(true, heard);

                // The host's phone sleeps: nothing from it for longer than the silence limit.
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < NetLink.SilenceTimeout + 0.6) { a.Pump(NetClock.Now); Thread.Sleep(10); }
                Assert.AreEqual(JoinerSession.Phase.In, a.Current, "a paused host must not count as gone");

                // It wakes, forgives the quiet spell, and resumes.
                host.Forgive();
                host.SetPaused(false);
                Assert.IsTrue(Pump(host, () => !a.HostPaused, a), "Ann never heard the resume");
                Assert.IsTrue(host.IsRemote(1));
                Assert.AreEqual(false, heard);
            }
            finally
            {
                a?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Paused_host_that_never_comes_back_ends_the_joiner()
        {
            var host = new HostSession("Host");
            JoinerSession a = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                Assert.AreEqual(60.0, a.PausedPatience, "a paused host gets a minute by default");
                a.PausedPatience = 1.0;   // short, for the test
                string ended = null;
                a.Ended += why => ended = why;
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Seat == 1, a), "Ann never seated");
                host.SetPaused(true);
                Assert.IsTrue(Pump(host, () => a.HostPaused, a), "Ann never heard the pause");

                // The host goes silent for longer than the patience: the joiner gives up.
                var sw = Stopwatch.StartNew();
                while (sw.Elapsed.TotalSeconds < 1.8 && ended == null) { a.Pump(NetClock.Now); Thread.Sleep(10); }
                Assert.AreEqual(JoinerSession.Lost, ended);
            }
            finally
            {
                a?.Leave(); host.Stop();
            }
        }

        [Test]
        public void Relisten_keeps_the_port_and_the_seated_joiner()
        {
            var host = new HostSession("Host");
            var other = new NetHost();
            JoinerSession a = null, b = null;
            try
            {
                int port = host.Start();
                a = new JoinerSession("Ann", "1");
                a.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => a.Current == JoinerSession.Phase.In, a), "Ann never joined");

                Assert.AreEqual(port, host.Relisten(), "a restart keeps its port");
                Assert.AreNotEqual(port, other.Start(port), "two listeners never share a port");

                b = new JoinerSession("Bob", "1");
                b.Connect(IPAddress.Loopback, port);
                Assert.IsTrue(Pump(host, () => b.Current == JoinerSession.Phase.In && a.HasLobby && a.Lobby.Seats[2].Name == "Bob", a, b),
                    "nobody new could join after the restart");
                Assert.AreEqual(JoinerSession.Phase.In, a.Current, "Ann is still seated");
                Assert.IsTrue(host.IsRemote(1));
            }
            finally { a?.Leave(); b?.Leave(); host.Stop(); other.Stop(); }
        }

        static bool Pump(HostSession host, Func<bool> cond, params JoinerSession[] joiners)
        {
            return WaitFor(() =>
            {
                double now = NetClock.Now;
                host.Pump(now);
                foreach (var j in joiners) j.Pump(now);
                return cond();
            }, 3.0);
        }
    }
}
