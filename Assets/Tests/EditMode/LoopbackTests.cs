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

        [Test, Ignore("enabled in Task 6")]
        public void Refuses_join_while_round_running()
        {
            // Session-level rule (HostLobby, Task 6).
        }
    }
}
