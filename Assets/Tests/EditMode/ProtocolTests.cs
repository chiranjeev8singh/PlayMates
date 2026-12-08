using System.IO;
using System.Collections.Generic;
using NUnit.Framework;

namespace PlayMates.Net.Tests
{
    public class ProtocolTests
    {
        static NetReader Rt(byte[] frame) => new NetReader(frame);

        [Test]
        public void Every_message_round_trips()
        {
            var name = "Mum ❤";

            var hello = new Hello { Proto = 1, Name = name, AppVersion = "1.2.3" };
            var w = new NetWriter(); hello.Write(w);
            var r = Rt(w.ToFrame(Msg.Hello));
            Assert.AreEqual(Msg.Hello, r.Type);
            var hello2 = Hello.Read(r);
            Assert.AreEqual(1, hello2.Proto); Assert.AreEqual(name, hello2.Name); Assert.AreEqual("1.2.3", hello2.AppVersion);

            w = new NetWriter(); new Tap { Hole = 7 }.Write(w);
            r = Rt(w.ToFrame(Msg.Tap)); Assert.AreEqual(7, Tap.Read(r).Hole);

            w = new NetWriter(); new PauseReq().Write(w);
            r = Rt(w.ToFrame(Msg.PauseReq)); Assert.AreEqual(Msg.PauseReq, r.Type); PauseReq.Read(r);

            w = new NetWriter(); new SetLevel { Level = 3 }.Write(w);
            r = Rt(w.ToFrame(Msg.SetLevel)); Assert.AreEqual(3, SetLevel.Read(r).Level);

            w = new NetWriter(); new Rename { Name = "Bea" }.Write(w);
            r = Rt(w.ToFrame(Msg.Rename)); Assert.AreEqual(Msg.Rename, r.Type); Assert.AreEqual("Bea", Rename.Read(r).Name);

            w = new NetWriter(); new Leave().Write(w);
            r = Rt(w.ToFrame(Msg.Leave)); Assert.AreEqual(Msg.Leave, r.Type); Leave.Read(r);

            w = new NetWriter(); new Welcome { Seat = 2 }.Write(w);
            r = Rt(w.ToFrame(Msg.Welcome)); Assert.AreEqual(2, Welcome.Read(r).Seat);

            w = new NetWriter(); new Refuse { Reason = "inround" }.Write(w);
            r = Rt(w.ToFrame(Msg.Refuse)); Assert.AreEqual("inround", Refuse.Read(r).Reason);

            var lobby = new Lobby
            {
                Difficulty = 2, Teams = true,
                Seats = new[]
                {
                    new SeatInfo { State = 1, Name = name, Level = 1 },
                    new SeatInfo { State = 2, Name = "Bot", Level = 3 },
                    new SeatInfo { State = 0, Name = "", Level = 0 },
                    new SeatInfo { State = 3, Name = "Gone", Level = 2 },
                }
            };
            w = new NetWriter(); lobby.Write(w);
            r = Rt(w.ToFrame(Msg.Lobby));
            var lobby2 = Lobby.Read(r);
            Assert.AreEqual(2, lobby2.Difficulty); Assert.IsTrue(lobby2.Teams);
            Assert.AreEqual(4, lobby2.Seats.Length);
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(lobby.Seats[i].State, lobby2.Seats[i].State);
                Assert.AreEqual(lobby.Seats[i].Name, lobby2.Seats[i].Name);
                Assert.AreEqual(lobby.Seats[i].Level, lobby2.Seats[i].Level);
            }

            w = new NetWriter(); new Start { Players = 4, YourSeat = 1, DelaySeconds = 3.5f }.Write(w);
            r = Rt(w.ToFrame(Msg.Start));
            var st = Start.Read(r);
            Assert.AreEqual(4, st.Players); Assert.AreEqual(1, st.YourSeat); Assert.AreEqual(3.5f, st.DelaySeconds);

            var b = new Board { Op = 3, Hole = 8, Kind = 2, Team = -1, Ticks = 1234, Points = -5, Grace = true };
            w = new NetWriter(); b.Write(w);
            r = Rt(w.ToFrame(Msg.Board));
            var b2 = Board.Read(r);
            Assert.AreEqual(3, b2.Op); Assert.AreEqual(8, b2.Hole); Assert.AreEqual(2, b2.Kind);
            Assert.AreEqual(-1, b2.Team); Assert.AreEqual(1234, b2.Ticks); Assert.AreEqual(-5, b2.Points); Assert.IsTrue(b2.Grace);

            var hud = new Hud { Scores = new short[] { 10, -2, 300, 4 }, Secs = 42, Hurry = true, Streak = 5, Leader = -1 };
            w = new NetWriter(); hud.Write(w);
            r = Rt(w.ToFrame(Msg.Hud));
            var hud2 = Hud.Read(r);
            CollectionAssert.AreEqual(hud.Scores, hud2.Scores);
            Assert.AreEqual(42, hud2.Secs); Assert.IsTrue(hud2.Hurry); Assert.AreEqual(5, hud2.Streak); Assert.AreEqual(-1, hud2.Leader);

            w = new NetWriter(); new Bomb { From = 1, To = 3 }.Write(w);
            r = Rt(w.ToFrame(Msg.Bomb));
            var bomb = Bomb.Read(r); Assert.AreEqual(1, bomb.From); Assert.AreEqual(3, bomb.To);

            var re = new RoundEnd
            {
                Scores = new short[] { 1, 2, 3, 4 },
                StatLines = new[] { "a ❤", "b", "c", "d" },
                AwardSeats = new byte[] { 0, 1, 2, 3 },
                AwardTitles = new[] { "Mole Master", "Mum ❤", "x", "y" },
                Seconds = 9.25f,
                BestOf = 3,
                Wins = new byte[] { 2, 0, 1, 0 }
            };
            w = new NetWriter(); re.Write(w);
            r = Rt(w.ToFrame(Msg.RoundEnd));
            var re2 = RoundEnd.Read(r);
            CollectionAssert.AreEqual(re.Scores, re2.Scores);
            CollectionAssert.AreEqual(re.StatLines, re2.StatLines);
            CollectionAssert.AreEqual(re.AwardSeats, re2.AwardSeats);
            CollectionAssert.AreEqual(re.AwardTitles, re2.AwardTitles);
            Assert.AreEqual(9.25f, re2.Seconds);
            Assert.AreEqual(3, re2.BestOf);
            CollectionAssert.AreEqual(re.Wins, re2.Wins);

            w = new NetWriter(); new Paused { On = true }.Write(w);
            r = Rt(w.ToFrame(Msg.Paused)); Assert.IsTrue(Paused.Read(r).On);

            w = new NetWriter(); new After { Choice = 2 }.Write(w);
            r = Rt(w.ToFrame(Msg.After)); Assert.AreEqual(2, After.Read(r).Choice);

            w = new NetWriter(); new Ping { T = 123.456 }.Write(w);
            r = Rt(w.ToFrame(Msg.Ping)); Assert.AreEqual(123.456, Ping.Read(r).T);

            w = new NetWriter(); new Pong { T = 1.5, HostNow = 99.25 }.Write(w);
            r = Rt(w.ToFrame(Msg.Pong));
            var pong = Pong.Read(r); Assert.AreEqual(1.5, pong.T); Assert.AreEqual(99.25, pong.HostNow);
        }

        [Test]
        public void FrameReader_handles_split_and_packed_frames()
        {
            var w1 = new NetWriter(); new Tap { Hole = 4 }.Write(w1);
            var f1 = w1.ToFrame(Msg.Tap);
            var w2 = new NetWriter(); new Hello { Proto = 1, Name = "Mum ❤", AppVersion = "1" }.Write(w2);
            var f2 = w2.ToFrame(Msg.Hello);
            var w3 = new NetWriter(); new Pong { T = 1, HostNow = 2 }.Write(w3);
            var f3 = w3.ToFrame(Msg.Pong);

            var fr = new FrameReader();
            var packed = new byte[f1.Length + f2.Length];
            f1.CopyTo(packed, 0); f2.CopyTo(packed, f1.Length);
            fr.Feed(packed, packed.Length);
            for (int i = 0; i < f3.Length; i++) fr.Feed(new[] { f3[i] }, 1);

            var got = new List<byte[]>();
            while (fr.TryNext(out var f)) got.Add(f);
            Assert.AreEqual(3, got.Count);
            CollectionAssert.AreEqual(f1, got[0]);
            CollectionAssert.AreEqual(f2, got[1]);
            CollectionAssert.AreEqual(f3, got[2]);
        }

        [Test]
        public void FrameReader_rejects_huge_length()
        {
            var fr = new FrameReader();
            var hdr = System.BitConverter.GetBytes(70000);
            if (!System.BitConverter.IsLittleEndian) System.Array.Reverse(hdr);
            fr.Feed(hdr, 4);
            Assert.Throws<InvalidDataException>(() => fr.TryNext(out _));
        }

        [Test]
        public void Oversized_arrays_throw_instead_of_wrapping()
        {
            Assert.Throws<System.ArgumentException>(() => new Hud { Scores = new short[256] }.Write(new NetWriter()));
            Assert.Throws<System.ArgumentException>(() => new RoundEnd { StatLines = new string[256] }.Write(new NetWriter()));
            Assert.Throws<System.ArgumentException>(() => new RoundEnd { AwardTitles = new string[256] }.Write(new NetWriter()));
            Assert.Throws<System.ArgumentException>(() => new RoundEnd { AwardSeats = new byte[256] }.Write(new NetWriter()));
            Assert.Throws<System.ArgumentException>(() => new RoundEnd { Wins = new byte[256] }.Write(new NetWriter()));
        }
    }
}
