using System;
using PlayMates.Net;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// On the host phone: hears the real game's board events and sends each joiner the ones for its own
    /// board, as Board/Hud/Bomb messages. The mapping and the Hud throttle live in
    /// <see cref="SeatRelay"/> (Net, tested there); this only adapts the game to it.
    /// Set it as <see cref="WhackAMoleGame.Observer"/> and call <see cref="Flush"/> every frame.
    /// </summary>
    public sealed class HostRelay : IWhackObserver
    {
        readonly WhackAMoleGame game;
        readonly SeatRelay relay;

        /// <param name="isRemote">True for a seat on another phone with a live link.</param>
        /// <param name="send">Sends a frame to that seat's phone.</param>
        public HostRelay(WhackAMoleGame game, Func<int, bool> isRemote, Action<int, byte[]> send)
        {
            this.game = game;
            relay = new SeatRelay(isRemote, send);
        }

        /// <summary>Relays to the session's links.</summary>
        public HostRelay(WhackAMoleGame game, HostSession session) : this(game, session.IsRemote, session.SendTo) { }

        public void Pop(int seat, int hole, Icons.Critter kind, int team, int ticks) => relay.Pop(seat, hole, (int)kind, team, ticks);
        public void Duck(int seat, int hole, bool grace) => relay.Duck(seat, hole, grace);
        public void Dent(int seat, int hole) => relay.Dent(seat, hole);
        public void Whack(int seat, int hole, Icons.Critter kind, int team, int points) => relay.Whack(seat, hole, (int)kind, team, points);
        public void Miss(int seat, int hole) => relay.Miss(seat, hole);
        public void Bomb(int from, int to) => relay.Bomb(from, to);

        /// <summary>One Hud per seat (the streak is that seat's own); the relay drops repeats and spaces them out.</summary>
        public void Hud()
        {
            if (game == null || game.Scores == null) return;
            double now = NetClock.Now;
            var scores = new short[game.Scores.Length];
            for (int i = 0; i < scores.Length; i++) scores[i] = (short)Mathf.Clamp(game.Scores[i], short.MinValue, short.MaxValue);
            int secs = Mathf.CeilToInt(game.TicksLeft / 10f);
            bool hurry = game.Begun && secs <= 10;
            int leader = game.Leader;
            for (int seat = 0; seat < game.PlayerCount; seat++)
            {
                relay.Hud(seat, new Net.Hud
                {
                    Scores = scores, Secs = (short)secs, Hurry = hurry,
                    Streak = (byte)Mathf.Clamp(game.StreakOf(seat), 0, 255), Leader = (sbyte)leader
                }, now);
            }
        }

        /// <summary>Sends any Hud held back by the throttle. Call every frame while the round runs.</summary>
        public void Flush() => relay.Flush(NetClock.Now);
    }
}
