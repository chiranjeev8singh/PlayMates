using System.Collections.Generic;
using PlayMates.Logic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace PlayMates
{
    /// <summary>
    /// Hot Potato for 1–4 players: one bomb with a hidden fuse. Tap your zone to throw it on (with three
    /// or four players a tap sends it to the next player clockwise, a swipe aims it at anyone). Whoever
    /// holds it at the BANG loses a life and gets the next bomb. The last player with lives left wins.
    ///
    /// The fuse is never shown: the spark flickers faster, the tick speeds up and the bomb shakes harder
    /// as it gets close (a KID holder also sees a soft glow in the last 2 s). Fuses get shorter as the
    /// round goes on, and from 40 s it's sudden death (2–4 s), so a round can't drag. A throw takes
    /// 0.4 s; a bomb whose fuse runs out in the air goes off as it lands. Solo: you against a bot that
    /// sits at the top of the screen. State lives in plain fields so a Wi-Fi host could own it later.
    /// </summary>
    public class HotPotatoGame : MiniGame
    {
        const float FlightTime = 0.4f;
        const float BangPause = 1.1f;     // smoke clears, then a fresh bomb
        const float Backstop = 90f;       // if it somehow drags on, most lives wins
        const int Lives = 3, KidLives = 5;

        /// <summary>The players who can hold the bomb: the seats, plus the bot in a solo game.</summary>
        public int Sides { get; private set; }
        /// <summary>Lives left per side (the solo bot is side 1).</summary>
        public int[] LivesLeft { get; private set; }
        /// <summary>Who has the bomb (or is about to: it's flying to them while <see cref="FlyingTo"/> is set).</summary>
        public int Holder { get; private set; }
        public int FlyingTo { get; private set; } = -1;
        public override int ScoreTarget => 1;   // the winner is the one with any life left (never "time's up")
        protected override int[] HudScores => scores;

        int[] scores, maxLives, levels, throwsBy, bangsOn;
        bool[] inPlay;
        float[] heldFor;
        int flyFrom = -1, bombs;
        float flyT, fuse, fuseTotal, elapsed, pause, botWait, tickAcc, tickGap, buzzAcc;
        bool ending;

        // Swipe-to-aim (3–4 players): the finger that went down on the holder's zone, and where.
        int aimFinger = -1;
        Vector2 aimStart;
        bool listening;

        // View
        ZoneHeader[] headers;
        RectTransform board, bombRT;
        ShapeGraphic bombView, trailView;
        TMPro.TextMeshProUGUI[] phew;
        RectTransform[] hints;
        TMPro.TextMeshProUGUI botLives;
        Vector2 trailFrom, trailTo;
        float trailFade;

        bool Solo => PlayerCount == 1;
        bool IsBot(int side) => Solo ? side == 1 : levels[side] == SeatLevels.Bot;
        int Level(int side) => Solo && side == 1 ? SeatLevels.Bot : levels[side];
        /// <summary>The zone a side plays in (the solo bot shares the one zone, at its top).</summary>
        int ZoneFor(int side) => Solo ? 0 : side;
        float BombSize => Compact ? 130f : SoloLayout ? 220f : 190f;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (scores == null)
            {
                Sides = Solo ? 2 : PlayerCount;
                int n = Sides;
                scores = new int[PlayerCount];
                LivesLeft = new int[n]; maxLives = new int[n]; levels = new int[n];
                throwsBy = new int[n]; bangsOn = new int[n]; inPlay = new bool[n]; heldFor = new float[n];
                for (int s = 0; s < n; s++)
                {
                    levels[s] = s < PlayerCount ? SeatLevels.Get(s, PlayerCount) : SeatLevels.Bot;
                    maxLives[s] = levels[s] == SeatLevels.Kid ? KidLives : Lives;
                    LivesLeft[s] = maxLives[s];
                    inPlay[s] = true;
                }
                Huds = headers = new ZoneHeader[PlayerCount];
                HudPips = true;   // the track shows lives as pips, not progress
                phew = new TMPro.TextMeshProUGUI[n];
                hints = new RectTransform[n];
            }
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0, emblem: PlayerCount > 1);
            float headerH = ZoneHeader.Height(Compact);

            // "PHEW... stay ready" while someone else has it (the upper part of the zone).
            var t = UI.Text(zone, "", Compact ? 40 : 54, Palette.Cream, TextLook.Outline, "Phew");
            var trt = t.rectTransform;
            trt.anchorMin = new Vector2(0, Solo ? 0.08f : 0.72f);
            trt.anchorMax = new Vector2(1, Solo ? 0.08f : 0.72f);
            trt.sizeDelta = new Vector2(0, 120);
            trt.anchoredPosition = new Vector2(0, Solo ? headerH + 90 : 0);
            phew[i] = t;

            // "TAP TO THROW" pill under the bomb while you hold it.
            var pill = UI.Rect("Hint", zone);
            pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 0);
            pill.sizeDelta = new Vector2(Compact ? 290 : 330, Compact ? 50 : 62);
            pill.anchoredPosition = new Vector2(0, headerH + (Compact ? 34 : 56));
            UI.Chunky(pill, Palette.Cream, Compact ? 25 : 31, 0, "Pill");
            UI.Text(pill, PlayerCount >= 3 ? "TAP · SWIPE TO AIM" : "TAP TO THROW", Compact ? 22 : 32, PlayerStyle.Color(i), TextLook.Plain, "Label");
            pill.localScale = Vector3.zero;
            hints[i] = pill;

            if (Solo) BuildBotCorner(zone);
            else if (levels[i] == SeatLevels.Bot)
            {
                var tag = UI.Text(zone, "BOT", Compact ? 30 : 38, Palette.A(Palette.Cream, 0.8f), TextLook.Outline, "BotTag");
                tag.rectTransform.anchorMin = tag.rectTransform.anchorMax = new Vector2(0.5f, 1);
                tag.rectTransform.sizeDelta = new Vector2(200, 50);
                tag.rectTransform.anchoredPosition = new Vector2(0, -40);
            }
        }

        /// <summary>Solo: the bot's face and lives at the top of the screen.</summary>
        void BuildBotCorner(RectTransform zone)
        {
            var face = UI.Rect("BotFace", zone);
            face.anchorMin = face.anchorMax = new Vector2(0.5f, 1);
            face.sizeDelta = new Vector2(96, 96);
            face.anchoredPosition = new Vector2(0, -150);
            var col = Palette.Darken(PlayerStyle.Color(0), 0.35f);
            UI.Shape(face, (p, r) => Icons.Face(p, r, col, Icons.Mood.Cool), "Face");
            botLives = UI.Text(zone, "", 34, Palette.Cream, TextLook.Outline, "BotLives");
            var rt = botLives.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(300, 48);
            rt.anchoredPosition = new Vector2(0, -226);
        }

        protected override void OnStart()
        {
            // The bomb flies between zones, which clip their own content: it lives on a layer above them all.
            board = UI.Rect("Board", transform).Stretch();
            board.SetAsLastSibling();
            trailView = UI.Shape(board, PaintTrail, "Trail");
            bombRT = UI.Rect("Bomb", board);
            bombRT.anchorMin = bombRT.anchorMax = new Vector2(0.5f, 0.5f);
            bombRT.sizeDelta = new Vector2(BombSize, BombSize);
            bombView = UI.Shape(bombRT, PaintBomb, "Shape");

            Holder = Random.Range(0, Sides);
            NewBomb(Holder, quiet: true);
            bombRT.gameObject.SetActive(false);   // it would cover the countdown: it drops in at GO
            Refresh();
        }

        protected override void OnBegin()
        {
            bombRT.gameObject.SetActive(true);
            PlaceBomb();
            Spring.Pop(bombRT, 8f);
            Sfx.Play(Sfx.Id.Fuse, 0.8f);
            ETouch.onFingerDown += FingerDown;
            ETouch.onFingerMove += FingerMove;
            ETouch.onFingerUp += FingerUp;
            listening = true;
            botWait = BotDelay();
        }

        void OnDestroy()
        {
            if (!listening) return;
            ETouch.onFingerDown -= FingerDown;
            ETouch.onFingerMove -= FingerMove;
            ETouch.onFingerUp -= FingerUp;
        }

        // ── The round ──────────────────────────────────────────────────────────────────────

        protected override void Tick(float dt)
        {
            elapsed += dt;
            if (pause > 0)
            {
                pause -= dt;
                if (pause <= 0)
                {
                    if (ending) { Finish(scores); return; }
                    NewBomb(inPlay[Holder] ? Holder : PotatoRules.NextClockwise(Holder, Angles(), inPlay));
                }
                return;
            }
            if (elapsed >= Backstop)
            {
                bombRT.gameObject.SetActive(false);   // it sits above the zones: keep it off the win moment
                trailFade = 0;
                trailView.Redraw();
                Finish(scores);
                return;
            }

            fuse -= dt;
            if (FlyingTo >= 0)
            {
                flyT += dt / FlightTime;
                if (flyT >= 1f) Land();
            }
            else heldFor[Holder] += dt;

            if (fuse <= 0 && FlyingTo < 0) { Bang(Holder); return; }

            if (FlyingTo < 0 && IsBot(Holder))
            {
                botWait -= dt;
                if (botWait <= 0) BotThrow();
            }
            Cues(dt);
            PlaceBomb();
        }

        /// <summary>0 when the bomb was just lit, 1 at the bang. Drives every warning cue.</summary>
        float Closeness => fuseTotal > 0 ? Mathf.Clamp01(1f - fuse / fuseTotal) : 0f;

        /// <summary>The tick speeds up as the fuse burns (louder for a KID holder, quieter and uneven for
        /// PRO), and a human holder feels a rumble that quickens near the end.</summary>
        void Cues(float dt)
        {
            float c = Closeness;
            int level = Level(Holder);
            tickAcc += dt;
            if (tickAcc >= tickGap)
            {
                tickAcc = 0;
                float vol = level == SeatLevels.Kid ? 1f : level == SeatLevels.Pro ? 0.4f : 0.65f;
                Sfx.Play(Sfx.Id.Tick, vol, 1f + 0.35f * c, 0f);
                tickGap = Mathf.Lerp(0.7f, 0.13f, c * Mathf.Sqrt(c));
                if (level == SeatLevels.Pro) tickGap *= Random.Range(0.6f, 1.4f);
            }
            if (c > 0.6f && FlyingTo < 0 && !IsBot(Holder))
            {
                buzzAcc += dt;
                if (buzzAcc >= Mathf.Lerp(0.5f, 0.16f, (c - 0.6f) / 0.4f))
                {
                    buzzAcc = 0;
                    Haptics.Play(Haptics.Kind.Light);
                }
            }
        }

        /// <summary>A fresh bomb (and fuse) for <paramref name="side"/>.</summary>
        void NewBomb(int side, bool quiet = false)
        {
            Holder = side;
            FlyingTo = -1;
            flyFrom = -1;
            aimFinger = -1;
            bombs++;
            fuseTotal = fuse = PotatoRules.FuseSeconds(elapsed, Difficulty, Random.value);
            tickAcc = 0;
            tickGap = 0.7f;
            buzzAcc = 0;
            botWait = BotDelay();
            bombRT.gameObject.SetActive(true);
            PlaceBomb();
            if (!quiet)
            {
                Sfx.Play(Sfx.Id.Fuse, 0.8f);
                Sfx.Play(Sfx.Id.Pop, 0.6f);
                Spring.Pop(bombRT, 8f);
            }
            Refresh();
        }

        /// <summary>Throw the bomb from the holder to <paramref name="to"/>.</summary>
        void Throw(int to)
        {
            if (Done || pause > 0 || FlyingTo >= 0 || to < 0 || to == Holder || !inPlay[to]) return;
            throwsBy[Holder]++;
            flyFrom = Holder;
            FlyingTo = to;
            flyT = 0;
            trailFade = 1f;
            aimFinger = -1;
            Sfx.Play(Sfx.Id.Whoosh, 0.8f, 1.1f);
            if (!IsBot(flyFrom)) Haptics.Play(Haptics.Kind.Light);
            Refresh();
        }

        void Land()
        {
            Holder = FlyingTo;
            FlyingTo = -1;
            botWait = BotDelay();
            Sfx.Play(Sfx.Id.Tap, 0.7f, 0.8f);
            Spring.Pop(bombRT, 5f);
            Refresh();
        }

        void Bang(int loser)
        {
            LivesLeft[loser]--;
            bangsOn[loser]++;
            aimFinger = -1;   // a finger still down from before the bang must not throw the next bomb
            var zone = ZoneFor(loser);
            Sfx.Play(Sfx.Id.Boom);
            Haptics.Play(Haptics.Kind.Heavy);
            Burst(zone, bombRT, 26, Fx.Fire, UIParticles.Kind.Circle, 760, 28, 0.6f, 300);
            Burst(zone, bombRT, 12, Fx.SmokeCols, UIParticles.Kind.Smoke, 240, 36, 1f, -200);
            Fx.Layer?.Ring(bombRT.position, Palette.Cream, BombSize * 0.9f, 0.45f);
            Fx.Flash(this, Solo && loser == 1 ? (Transform)board : ZoneEdgeOf(zone), Palette.A(Palette.Bad, Solo && loser == 1 ? 0.3f : 0.55f), 0.4f);
            Shake(zone, 26f);
            var z = Zones[zone];
            var at = (Vector2)z.InverseTransformPoint(bombRT.position) - z.rect.center;
            Fx.FloatText(this, z, at + new Vector2(0, 40), "BANG!", Palette.Gold, Compact ? 64 : 86, 40f, 0.9f);
            Fx.FloatText(this, z, at - new Vector2(0, 60), Solo && loser == 1 ? "BOT -1 LIFE" : "-1 LIFE", Palette.Cream, Compact ? 34 : 44, -50f, 1f);
            bombRT.gameObject.SetActive(false);
            trailFade = 0;
            trailView.Redraw();

            int alive = 0;
            if (LivesLeft[loser] <= 0)
            {
                inPlay[loser] = false;
                ShowOut(loser);
            }
            foreach (bool b in inPlay) if (b) alive++;
            ending = alive <= 1;
            pause = ending ? 1.0f : BangPause;
            Refresh();
        }

        // ── Bots ───────────────────────────────────────────────────────────────────────────

        /// <summary>A bot holds on for a human-ish moment (shorter on Hard).</summary>
        float BotDelay() => Difficulty == 2 ? Random.Range(0.25f, 0.8f) : Difficulty == 0 ? Random.Range(0.45f, 1.4f) : Random.Range(0.3f, 1.2f);

        void BotThrow()
        {
            if (Sides == 2) { Throw(1 - Holder); return; }
            var angles = Angles();
            int to = PotatoRules.NextClockwise(Holder, angles, inPlay);
            if (Random.value < 0.5f)
            {
                // Sometimes it aims at somebody else instead.
                var pick = new List<int>(3);
                for (int q = 0; q < Sides; q++) if (q != Holder && inPlay[q]) pick.Add(q);
                if (pick.Count > 0) to = pick[Random.Range(0, pick.Count)];
            }
            Throw(to);
        }

        // ── Input ──────────────────────────────────────────────────────────────────────────

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            int side = player;   // solo: the only seat is side 0
            if (IsBot(side) || !inPlay[side] || side != Holder || FlyingTo >= 0 || pause > 0) return;
            // Two sides (or a mouse): a tap throws at once. Three or four on a touchscreen: the finger
            // handlers decide on lift-off, so a swipe can aim.
            if (Sides == 2) Throw(1 - side);
            else if (Touchscreen.current == null) Throw(PotatoRules.NextClockwise(side, Angles(), inPlay));
        }

        bool CanAim => Sides > 2 && !Done && Begun && !Paused && pause <= 0 && FlyingTo < 0 && !IsBot(Holder);

        void FingerDown(Finger f)
        {
            if (!CanAim || aimFinger >= 0) return;
            if (!Contains(Zones[ZoneFor(Holder)], f.screenPosition)) return;
            aimFinger = f.index;
            aimStart = f.screenPosition;
        }

        float SwipeMin => Mathf.Max(30f, Screen.height * 0.035f);

        void FingerMove(Finger f)
        {
            if (f.index != aimFinger) return;
            if (!CanAim) { aimFinger = -1; return; }
            var d = f.screenPosition - aimStart;
            if (d.magnitude < SwipeMin * 1.6f) return;   // a clear swipe throws without waiting for lift-off
            int to = AimAt(d);
            if (to >= 0) Throw(to);
        }

        void FingerUp(Finger f)
        {
            if (f.index != aimFinger) return;
            aimFinger = -1;
            if (!CanAim) return;
            var d = f.screenPosition - aimStart;
            int to = d.magnitude >= SwipeMin ? AimAt(d) : -1;
            Throw(to >= 0 ? to : PotatoRules.NextClockwise(Holder, Angles(), inPlay));
        }

        int AimAt(Vector2 swipe)
        {
            var (xs, ys) = Centres();
            return PotatoRules.Aim(Holder, swipe.x, swipe.y, xs, ys, inPlay);
        }

        /// <summary>Each side's zone centre in screen pixels.</summary>
        (float[] xs, float[] ys) Centres()
        {
            var xs = new float[Sides];
            var ys = new float[Sides];
            for (int s = 0; s < Sides; s++)
            {
                var z = Zones[ZoneFor(s)];
                var c = RectTransformUtility.WorldToScreenPoint(null, z.TransformPoint(z.rect.center));
                xs[s] = c.x;
                ys[s] = Solo ? (s == 1 ? Screen.height * 0.75f : Screen.height * 0.25f) : c.y;
            }
            return (xs, ys);
        }

        /// <summary>Each side's direction from the screen's centre (for "next clockwise").</summary>
        float[] Angles()
        {
            var (xs, ys) = Centres();
            var a = new float[Sides];
            float cx = Screen.width * 0.5f, cy = Screen.height * 0.5f;
            for (int s = 0; s < Sides; s++) a[s] = Mathf.Atan2(ys[s] - cy, xs[s] - cx);
            return a;
        }

        // ── View ───────────────────────────────────────────────────────────────────────────

        /// <summary>Where a side's bomb rests (in board space), and which way up it faces them.</summary>
        Vector2 Spot(int side, out float rot)
        {
            var z = Zones[ZoneFor(side)];
            var r = z.rect;
            float y = Solo ? (side == 1 ? r.yMin + r.height * 0.7f : r.yMin + r.height * 0.36f) : r.center.y - r.height * 0.02f;
            rot = Flipped[ZoneFor(side)] ? 180f : 0f;
            return board.InverseTransformPoint(z.TransformPoint(new Vector2(r.center.x, y)));
        }

        void PlaceBomb()
        {
            if (bombRT == null || !bombRT.gameObject.activeSelf) return;
            Vector2 pos;
            float rot;
            if (FlyingTo >= 0)
            {
                var a = Spot(flyFrom, out float r0);
                var b = Spot(FlyingTo, out float r1);
                float k = Ease.InOutSine(Mathf.Clamp01(flyT));
                pos = Arc(a, b, k);
                // Turn to face the catcher; half a spin extra when it stays the same way up.
                rot = Mathf.Lerp(r0, Mathf.Approximately(r0, r1) ? r1 + 360f : r1, k);
                // It swells mid-air (on the drawing, so it never fights the landing pop on bombRT).
                bombView.rectTransform.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(Mathf.PI * k));
                trailFrom = a;
                trailTo = b;
                trailView.Redraw();
            }
            else
            {
                pos = Spot(Holder, out rot);
                bombView.rectTransform.localScale = Vector3.one;
                float c = Closeness;
                float amp = (Compact ? 7f : 10f) * c * c;
                pos += new Vector2(Random.Range(-amp, amp), Random.Range(-amp, amp));
                if (trailFade > 0)
                {
                    trailFade = Mathf.Max(0, trailFade - Time.deltaTime * 4f);
                    trailView.Redraw();
                }
            }
            bombRT.anchoredPosition = pos;
            bombRT.localEulerAngles = new Vector3(0, 0, rot);
            bombView.Redraw();   // the spark flickers every frame
        }

        static Vector2 Arc(Vector2 a, Vector2 b, float k)
        {
            var mid = (a + b) * 0.5f;
            var d = b - a;
            var ctrl = mid + new Vector2(-d.y, d.x) * 0.22f;
            float u = 1 - k;
            return u * u * a + 2 * u * k * ctrl + k * k * b;
        }

        /// <summary>A dotted arc behind a thrown bomb, fading once it lands.</summary>
        void PaintTrail(Painter p, Rect r)
        {
            if (FlyingTo < 0 && trailFade <= 0) return;
            float upto = FlyingTo >= 0 ? Mathf.Clamp01(flyT) : 1f;
            float alpha = FlyingTo >= 0 ? 0.85f : 0.85f * trailFade;
            const int dots = 14;
            for (int k = 1; k < dots; k++)
            {
                float t = (float)k / dots;
                if (t > upto) break;
                p.Circle(Arc(trailFrom, trailTo, t), Compact ? 4f : 6f, Palette.A(Palette.Cream, alpha));
            }
        }

        /// <summary>The bomb: round and dark with a face. Near the end its eyes go wide and it sweats; a KID
        /// holder sees a soft orange glow in the last 2 s.</summary>
        void PaintBomb(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center - new Vector2(0, s * 0.05f);
            float br = s * 0.34f;
            float close = FlyingTo >= 0 ? 0f : Closeness;
            float t = Time.time;

            if (FlyingTo < 0 && Level(Holder) == SeatLevels.Kid && fuse < 2f && pause <= 0)
                p.Circle(c, br * (1.45f + 0.08f * Mathf.Sin(t * 10f)), Palette.A(Palette.Orange, 0.28f + 0.12f * Mathf.Sin(t * 10f)));

            p.Ellipse(c - new Vector2(0, br * 1.02f), br * 0.75f, br * 0.16f, Palette.A(Palette.Ink, 0.2f));   // shadow
            // Fuse, then the body over its root.
            var tip = c + new Vector2(br * 0.5f, br * 1.38f);
            p.Polyline(new[] { c + new Vector2(0, br * 0.9f), c + new Vector2(br * 0.2f, br * 1.3f), tip }, br * 0.12f, Palette.Fuse);
            p.Circle(c, br, Palette.BombBody);
            p.Ellipse(c + new Vector2(-br * 0.38f, br * 0.4f), br * 0.28f, br * 0.17f, new Color(1, 1, 1, 0.3f));
            p.RoundedRect(new Rect(c.x - br * 0.22f, c.y + br * 0.82f, br * 0.44f, br * 0.24f), br * 0.06f, Palette.Hex(0x5A5470));

            // Eyes: calm, then wide with tiny pupils when it's about to blow.
            bool scared = close > 0.75f;
            foreach (float sx in new[] { -1f, 1f })
            {
                var e = c + new Vector2(sx * br * 0.32f, -br * 0.02f);
                float er = scared ? br * 0.22f : br * 0.16f;
                p.Ellipse(e, er, er * 1.1f, Color.white);
                p.Circle(e + new Vector2(0, -er * 0.15f), scared ? br * 0.055f : br * 0.085f, Palette.Ink);
            }
            if (scared) p.Ellipse(c + new Vector2(br * 0.78f, br * 0.3f), br * 0.09f, br * 0.14f, Palette.A(Palette.Hex(0x9FE3FF), 0.9f));   // a bead of sweat

            // The spark: it flickers faster as the fuse burns down.
            float flick = 0.75f + 0.3f * Mathf.Sin(t * (28f + 50f * close)) + Random.Range(0f, 0.15f * close);
            p.Star(tip, br * 0.34f * flick, br * 0.13f, Palette.Orange, 6, t * 9f);
            p.Star(tip, br * 0.19f * flick, br * 0.07f, Palette.Gold, 6, -t * 9f);
        }

        /// <summary>Hints, headers and the bot's lives, from the current state.</summary>
        void Refresh()
        {
            for (int s = 0; s < Sides; s++)
            {
                bool holding = s == Holder && FlyingTo < 0 && pause <= 0 && inPlay[s];
                if (hints[s] != null)
                {
                    bool show = holding && !IsBot(s);
                    var spring = Spring.On(hints[s]);
                    spring.SetRest(show ? Vector3.one : Vector3.zero);
                    if (show) Spring.Pop(hints[s], 4f);
                }
                if (phew[s] != null)
                {
                    bool calm = inPlay[s] && s != Holder && FlyingTo != s && pause <= 0 && !IsBot(s);
                    phew[s].text = calm ? "PHEW...\n<size=55%>stay ready</size>" : "";
                }
            }
            for (int i = 0; i < PlayerCount; i++)
            {
                scores[i] = LivesLeft[i];
                headers[i].SetScore(LivesLeft[i]);
                headers[i].SetPips(LivesLeft[i], maxLives[i]);
                headers[i].SetTimer($"R{bombs}", false);
            }
            if (botLives != null) botLives.text = LivesLeft[1] == 1 ? "BOT · 1 LIFE" : $"BOT · {Mathf.Max(0, LivesLeft[1])} LIVES";
        }

        /// <summary>Out of lives: the zone dims and says so.</summary>
        void ShowOut(int side)
        {
            if (Solo) return;   // the round is over anyway
            var z = Zones[side];
            var scrim = UI.Box(z, Palette.A(Palette.Shade, 0.4f), 0, "OutScrim");
            FullBleed(scrim.rectTransform, side);
            var label = UI.Text(z, "OUT!", Compact ? 64 : 84, Palette.Cream, TextLook.Outline, "Out");
            label.rectTransform.localScale = Vector3.zero;
            StartCoroutine(Ease.Tween(0.3f, k => { if (label) label.rectTransform.localScale = Vector3.one * k; }, Ease.OutBack, unscaled: false));
            headers[side].Root.SetAsLastSibling();
        }

        // ── Results ────────────────────────────────────────────────────────────────────────

        public override string RoundStatLine(int seat)
        {
            if (throwsBy == null || seat < 0 || seat >= PlayerCount) return null;
            return $"{throwsBy[seat]} throws · held {heldFor[seat]:0.0}s";
        }

        /// <summary>HOT HANDS (most throws) and BOMB MAGNET (most bangs), to different seats.</summary>
        public override (int seat, string title)[] RoundAwards
        {
            get
            {
                if (throwsBy == null || PlayerCount < 2) return null;
                var list = new List<(int, string)>(2);
                int a = -1;
                for (int s = 0; s < PlayerCount; s++) if (throwsBy[s] > 0 && (a < 0 || throwsBy[s] > throwsBy[a])) a = s;
                if (a >= 0) list.Add((a, "HOT HANDS"));
                int b = -1;
                for (int s = 0; s < PlayerCount; s++) if (s != a && bangsOn[s] > 0 && (b < 0 || bangsOn[s] > bangsOn[b])) b = s;
                if (b >= 0) list.Add((b, "BOMB MAGNET"));
                return list.Count > 0 ? list.ToArray() : null;
            }
        }

        /// <summary>The game card picture: the bomb with a lit fuse and a dotted throw arc.</summary>
        public static void Card(Painter p, Rect r)
        {
            float s = Mathf.Min(r.width, r.height);
            var c = r.center + new Vector2(0, -s * 0.08f);
            float br = s * 0.28f;
            for (int k = 0; k < 6; k++)
            {
                float a = Mathf.PI * (0.92f - k * 0.14f);
                p.Circle(r.center + new Vector2(Mathf.Cos(a) * s * 0.4f, Mathf.Sin(a) * s * 0.3f + s * 0.12f), s * 0.022f, Palette.Cream);
            }
            var tip = c + new Vector2(br * 0.5f, br * 1.38f);
            p.Polyline(new[] { c + new Vector2(0, br * 0.9f), c + new Vector2(br * 0.2f, br * 1.3f), tip }, br * 0.12f, Palette.Fuse);
            p.Circle(c, br, Palette.BombBody);
            p.Ellipse(c + new Vector2(-br * 0.38f, br * 0.4f), br * 0.28f, br * 0.17f, new Color(1, 1, 1, 0.3f));
            p.RoundedRect(new Rect(c.x - br * 0.22f, c.y + br * 0.82f, br * 0.44f, br * 0.24f), br * 0.06f, Palette.Hex(0x5A5470));
            foreach (float sx in new[] { -1f, 1f })
            {
                var e = c + new Vector2(sx * br * 0.32f, -br * 0.02f);
                p.Ellipse(e, br * 0.2f, br * 0.22f, Color.white);
                p.Circle(e + new Vector2(0, -br * 0.03f), br * 0.07f, Palette.Ink);
            }
            p.Star(tip, br * 0.34f, br * 0.13f, Palette.Orange, 6);
            p.Star(tip, br * 0.19f, br * 0.07f, Palette.Gold, 6, 0.3f);
        }
    }
}
