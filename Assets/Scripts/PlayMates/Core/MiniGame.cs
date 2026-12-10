using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace PlayMates
{
    /// <summary>
    /// Base class for every mini game.
    /// Creates one zone per player, laid out like a shared-device board game: players on the
    /// top side get zones rotated 180° so they face their own edge. Every finger that touches
    /// the screen is routed to the zone it lands in, so all players can tap at once.
    /// Each round opens with a 3-2-1-GO! countdown; gameplay (Tick/OnTouch) starts after it.
    /// Subclasses override BuildZone, OnStart, OnBegin, OnTouch and Tick, and call Finish(scores).
    /// </summary>
    public abstract class MiniGame : MonoBehaviour
    {
        const float Gap = 0f;   // colours meet edge to edge

        public int PlayerCount { get; private set; }
        /// <summary>0 easy, 1 normal, 2 hard. Set before Init.</summary>
        public int Difficulty = 1;
        public bool Done { get; private set; }
        /// <summary>True once the countdown has finished and play is live.</summary>
        public bool Begun { get; private set; }
        public event Action<int[]> Finished;

        /// <summary>Each player's content rect (inside the rotated, clipped zone). Build into these.</summary>
        protected RectTransform[] Zones;
        protected bool[] Flipped;
        protected Backdrop[] Backdrops;
        /// <summary>Set false (in BuildZone/OnStart) to skip the shared countdown.</summary>
        protected bool UseCountdown = true;

        /// <summary>Each player's corner read-out. Games assign their headers here so the HUD kit
        /// (progress track, leader crown) and the win moment can find them.</summary>
        public ZoneHeader[] Huds { get; protected set; }
        /// <summary>The score that wins outright ("First to 20"), or 0 when the clock decides.</summary>
        public virtual int ScoreTarget => 0;
        /// <summary>Solo best is the fastest time to <see cref="ScoreTarget"/> rather than the highest score.</summary>
        public virtual bool BestIsTime => false;
        /// <summary>How long the round took, in seconds, or -1 if the game doesn't track it.</summary>
        public virtual float RoundSeconds => -1;
        /// <summary>Appended to the solo best-time key, so a KID or PRO run keeps its own best.</summary>
        public virtual string BestKeySuffix => "";
        /// <summary>Which team a seat plays for in a team game (2v2), or -1 when everyone plays for themselves.</summary>
        public virtual int TeamOf(int seat) => -1;
        /// <summary>The game puts a shared piece where the players' zones meet (a card pile, a word panel),
        /// so on one phone the pause button moves from the middle to the left end of that seam.</summary>
        public virtual bool UsesCentre => false;
        /// <summary>One short line of round stats for a seat on the results ("92% · best ×7"), or null.</summary>
        public virtual string RoundStatLine(int seat) => null;
        /// <summary>Fun end-of-round awards, each to a different seat where possible ("ON FIRE"), or null.</summary>
        public virtual (int seat, string title)[] RoundAwards => null;
        /// <summary>The scores the round finished with.</summary>
        public int[] FinalScores { get; private set; }
        /// <summary>The round ended because somebody reached <see cref="ScoreTarget"/> (not the clock).</summary>
        public bool ReachedTarget
        {
            get
            {
                if (ScoreTarget <= 0 || FinalScores == null) return false;
                for (int i = 0; i < FinalScores.Length; i++)
                {
                    int v = 0;   // a seat's own score, or its team's total in a team game
                    for (int q = 0; q < FinalScores.Length; q++)
                        if (q == i || (TeamOf(i) >= 0 && TeamOf(q) == TeamOf(i))) v += FinalScores[q];
                    if (v >= ScoreTarget) return true;
                }
                return false;
            }
        }
        /// <summary>A player's zone content rect (faces that player).</summary>
        public RectTransform ZoneOf(int player) => Zones[player];
        /// <summary>The whole zone, out to the screen edge (for flashes that should fill it).</summary>
        public RectTransform ZoneEdgeOf(int player) => (RectTransform)Zones[player].parent;

        /// <summary>Stretch a full-zone overlay (a scrim) made inside <see cref="ZoneOf"/> out to the screen edge.</summary>
        public void FullBleed(RectTransform rt, int player)
        {
            if (edgeLo == null) return;
            rt.offsetMin -= new Vector2(0, edgeLo[player]);
            rt.offsetMax += new Vector2(0, edgeHi[player]);
        }
        /// <summary>True while the pause sheet is open: input is ignored (time is frozen by timeScale).</summary>
        public static bool Paused;

        int leader = -1, leaderCandidate = -1;
        float leaderSince;

        /// <summary>The unsafe bands outside this game's rect (x: below it, behind the home bar; y: above it,
        /// behind the Dynamic Island), in canvas units. Set before Init: the zones' colour reaches the screen
        /// edges while everything played on stays inside the safe area.</summary>
        public Vector2 EdgeInsets;
        float[] edgeLo, edgeHi;   // per zone: how far its colour reaches past its content, at its own bottom / top

        /// <summary>Wi-Fi play: the one seat this phone shows, or -1 to show everyone (one phone).
        /// Set before Init. Every seat still gets a zone, all full size and upright like solo, but only
        /// this one is visible: the rest are see-through and ignore touches, yet keep running.</summary>
        public int ViewSeat = -1;
        /// <summary>True if this phone shows <paramref name="seat"/>'s board (always, on one phone).</summary>
        public bool Shows(int seat) => ViewSeat < 0 || seat == ViewSeat;
        /// <summary>Seconds (game time) from Init to the first "3". Wi-Fi sets it so every phone counts down together.</summary>
        public float CountdownDelay = 0.35f;
        /// <summary>Each zone fills the screen like solo: one player, or one seat per phone on Wi-Fi.</summary>
        protected bool SoloLayout => PlayerCount == 1 || ViewSeat >= 0;

        public void Init(int players)
        {
            PlayerCount = players;
            var root = (RectTransform)transform;
            Zones = new RectTransform[players];
            Flipped = new bool[players];
            Backdrops = new Backdrop[players];
            edgeLo = new float[players];
            edgeHi = new float[players];
            foreach (var (player, min, max, flipped) in ViewSeat >= 0 ? ViewLayout(players, ViewSeat) : Layout(players))
            {
                var outer = UI.Rect($"Zone{player}", root).Anchor(min, max, Gap);
                // A zone on the screen's bottom or top edge reaches on into the unsafe band there.
                float below = min.y <= 0.001f ? EdgeInsets.x : 0f, above = max.y >= 0.999f ? EdgeInsets.y : 0f;
                outer.offsetMin -= new Vector2(0, below);
                outer.offsetMax += new Vector2(0, above);
                outer.pivot = new Vector2(0.5f, 0.5f);
                if (flipped) outer.localEulerAngles = new Vector3(0, 0, 180);
                // In the zone's own space a rotated zone's bottom is the screen's top.
                edgeLo[player] = flipped ? above : below;
                edgeHi[player] = flipped ? below : above;
                UI.ClipChildren(outer);   // stencil mask: RectMask2D clips everything once rotated 180°
                var bd = Backdrop.Create(outer, PlayerStyle.ZoneTop(player), PlayerStyle.ZoneBottom(player));
                Backdrops[player] = bd;
                var bubbleCol = Palette.Darken(PlayerStyle.Color(player), 0.035f);
                UI.Shape(outer, (p, r) => GameIntro.PaintBubbles(p, r, bubbleCol), "Bubbles");   // faint, so the field isn't blank
                var inner = UI.Rect("Content", outer).Stretch(0, edgeLo[player], 0, edgeHi[player]);   // the safe part; shaken on impacts
                Zones[player] = inner;
                Flipped[player] = flipped;
                if (!Shows(player))
                {
                    // Someone else's board on Wi-Fi: kept alive (so its critters still animate) but unseen.
                    var cg = outer.gameObject.AddComponent<CanvasGroup>();
                    cg.alpha = 0;
                    cg.blocksRaycasts = false;
                    cg.interactable = false;
                }
            }
            for (int i = 0; i < players; i++) BuildZone(i, Zones[i]);
            OnStart();
            if (UseCountdown) StartCoroutine(Countdown());
            else BeginPlay();
        }

        /// <summary>Zone anchors per player count: (player, anchorMin, anchorMax, rotated 180°).</summary>
        public static (int, Vector2, Vector2, bool)[] Layout(int n)
        {
            var v = new Func<float, float, Vector2>((x, y) => new Vector2(x, y));
            switch (n)
            {
                case 1: return new[] { (0, v(0, 0), v(1, 1), false) };
                case 2: return new[] { (1, v(0, 0.5f), v(1, 1), true), (0, v(0, 0), v(1, 0.5f), false) };
                case 3: return new[] { (2, v(0, 0.5f), v(1, 1), true), (0, v(0, 0), v(0.5f, 0.5f), false), (1, v(0.5f, 0), v(1, 0.5f), false) };
                default:
                    return new[]
                    {
                        (3, v(0, 0.5f), v(0.5f, 1), true), (2, v(0.5f, 0.5f), v(1, 1), true),
                        (0, v(0, 0), v(0.5f, 0.5f), false), (1, v(0.5f, 0), v(1, 0.5f), false),
                    };
            }
        }

        /// <summary>Wi-Fi layout: every seat fills the whole rect, upright; the seat shown goes last (on top).</summary>
        static (int, Vector2, Vector2, bool)[] ViewLayout(int n, int view)
        {
            var list = new (int, Vector2, Vector2, bool)[n];
            int k = 0;
            for (int i = 0; i < n; i++)
                if (i != view) list[k++] = (i, Vector2.zero, Vector2.one, false);
            list[k] = (view, Vector2.zero, Vector2.one, false);
            return list;
        }

        // --- Countdown ---------------------------------------------------------------

        IEnumerator Countdown()
        {
            yield return new WaitForSeconds(CountdownDelay);   // let the transition open first
            int n = PlayerCount;
            var groups = new RectTransform[n];
            var labels = new TextMeshProUGUI[n];
            var ready = new TextMeshProUGUI[n];
            var discs = new ShapeGraphic[n];
            var scrims = new RoundedBox[n];
            float beat = 0f;   // 0..1 through the current number, drives the draining ring
            for (int i = 0; i < n; i++)
            {
                if (!Shows(i)) continue;   // Wi-Fi: only this phone's own board counts down
                // The board shows under a light scrim so players learn it; the scrim lifts at GO.
                scrims[i] = UI.Box(Zones[i], Palette.A(Palette.Shade, 0.25f), 0, "CountScrim");
                FullBleed(scrims[i].rectTransform, i);
                var g = UI.Rect("Countdown", Zones[i]);
                g.anchorMin = g.anchorMax = new Vector2(0.5f, 0.5f);
                float d = Compact ? 204 : 278;
                g.sizeDelta = new Vector2(d, d);
                groups[i] = g;
                int pi = i;
                discs[i] = UI.Shape(g, (p, r) =>
                {
                    float rad = r.width * 0.5f;
                    p.Circle(r.center, rad, Palette.A(PlayerStyle.Tone(pi), 0.6f));
                    // White ring that drains clockwise over each beat.
                    float left = 1f - beat;
                    if (left > 0.01f)
                    {
                        float a0 = Mathf.PI / 2f, a1 = a0 - Mathf.PI * 2f * left;
                        var pts = Painter.EllipsePoints(r.center, rad - 10f, rad - 10f, a1, a0, 48);
                        p.Polyline(pts, 11f, Palette.A(Palette.Cream, 0.9f));
                    }
                }, "Disc");
                labels[i] = UI.Text(g, "", Compact ? 134 : 180, Palette.Cream, TextLook.Outline, "Number");
                ready[i] = UI.Text(g, "GET READY!", Compact ? 24 : 30, Palette.A(Palette.Cream, 0.8f), TextLook.Outline, "Ready");
                var rr = ready[i].rectTransform;
                rr.anchorMin = rr.anchorMax = new Vector2(0.5f, 0f);
                rr.sizeDelta = new Vector2(400, 50);
                rr.anchoredPosition = new Vector2(0, -34);
                g.SetAsLastSibling();
            }
            string[] steps = { "3", "2", "1", "GO!" };
            for (int s = 0; s < steps.Length; s++)
            {
                bool go = s == steps.Length - 1;
                Sfx.Play(go ? Sfx.Id.Go : Sfx.Id.Beep, 1f, 1f, 0f);
                Haptics.Play(go ? Haptics.Kind.Heavy : Haptics.Kind.Light);
                for (int i = 0; i < n; i++)
                {
                    if (labels[i] == null) continue;
                    labels[i].text = steps[s];
                    labels[i].color = go ? Palette.Gold : Palette.Cream;
                    labels[i].alpha = 1;
                    labels[i].rectTransform.localScale = Vector3.one * 0.2f;
                    labels[i].rectTransform.localEulerAngles = new Vector3(0, 0, go ? -8 : 0);
                    ready[i].gameObject.SetActive(s == 0);
                }
                if (go)
                {
                    BeginPlay();
                    for (int i = 0; i < n; i++)
                    {
                        if (groups[i] == null) continue;
                        if (Fx.Layer != null) Fx.Layer.Burst(groups[i].position, 8, new[] { Palette.Cream }, UIParticles.Kind.Star, 520, 22, 0.45f, 0, UpOf(i));
                        discs[i].gameObject.SetActive(false);
                    }
                }
                float dur = go ? 0.6f : 0.62f;
                yield return Ease.Tween(dur, k =>
                {
                    beat = k;
                    for (int i = 0; i < n; i++)
                    {
                        if (labels[i] == null) continue;
                        float pop = Ease.OutBack(Mathf.Clamp01(k * dur / 0.32f));
                        labels[i].rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, go ? 1.15f : 1f, pop);
                        if (go) labels[i].alpha = k < 0.58f ? 1 : 1 - (k - 0.58f) / 0.42f;
                        if (discs[i] != null && !go) discs[i].Redraw();
                        if (go && scrims[i] != null) scrims[i].color = Palette.A(Palette.Shade, 0.25f * (1 - Mathf.Clamp01(k * 2.5f)));
                    }
                }, Ease.Linear, unscaled: false);
            }
            for (int i = 0; i < n; i++)
            {
                if (groups[i] != null) Destroy(groups[i].gameObject);
                if (scrims[i] != null) Destroy(scrims[i].gameObject);
            }
        }

        void BeginPlay()
        {
            if (Begun) return;
            Begun = true;
            OnBegin();
        }

        /// <summary>Skip the countdown (tests).</summary>
        public void SkipCountdown()
        {
            StopAllCoroutines();
            foreach (var z in Zones)
            {
                var c = z.Find("Countdown");
                if (c != null) Destroy(c.gameObject);
                var sc = z.Find("CountScrim");
                if (sc != null) Destroy(sc.gameObject);
            }
            BeginPlay();
        }

        /// <summary>True when each zone is small (3–4 players), so games can scale things down.</summary>
        public bool Compact => PlayerCount >= 3 && ViewSeat < 0;

        // --- Input -----------------------------------------------------------------

        void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
            ETouch.onFingerDown += OnFingerDown;
        }

        void OnDisable() => ETouch.onFingerDown -= OnFingerDown;

        void OnFingerDown(Finger finger) => Route(finger.screenPosition);

        /// <summary>Send a screen-space press to whichever zone contains it. Public for tests.</summary>
        public void Route(Vector2 screenPos)
        {
            if (Done || Zones == null || !Begun || Paused) return;
            if (ViewSeat >= 0)
            {
                // Wi-Fi: every zone shares the screen, so a touch is always this phone's own seat.
                if (Contains(Zones[ViewSeat], screenPos)) OnTouch(ViewSeat, screenPos);
                return;
            }
            for (int i = 0; i < Zones.Length; i++)
                if (Contains(Zones[i], screenPos))
                {
                    OnTouch(i, screenPos);
                    return;
                }
        }

        /// <summary>True if a screen point lands inside <paramref name="rt"/> (handles the rotated zones).</summary>
        protected static bool Contains(RectTransform rt, Vector2 screenPos) =>
            RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null);

        protected virtual void Update()
        {
            // Desktop / Editor: treat a mouse click as a touch when there is no touchscreen.
            if (Touchscreen.current == null && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                Route(Mouse.current.position.ReadValue());
            if (!Done && Begun && !Paused) Tick(Time.deltaTime);
            if (!Done && Begun) RefreshHud(HudScores);
        }

        /// <summary>The live scores the HUD kit reads each frame (progress track, leader crown).</summary>
        protected virtual int[] HudScores => null;
        /// <summary>Games with their own leader marker (Tap Race's crowns) turn the HUD crown off.</summary>
        protected bool HudCrown = true;
        /// <summary>Games played in rounds (Reaction) show round pips instead of the progress track.</summary>
        protected bool HudPips;

        bool SameTeam(int a, int b) => TeamOf(a) >= 0 && TeamOf(a) == TeamOf(b);

        protected void Finish(int[] scores)
        {
            if (Done) return;
            Done = true;
            FinalScores = (int[])scores.Clone();
            RefreshHud(HudScores ?? scores);   // what the HUD shows (team totals in 2v2), not the raw scores
            Finished?.Invoke(scores);
        }

        // --- Effects helpers ---------------------------------------------------------

        /// <summary>The player's "up" in world space (down the screen for rotated zones).</summary>
        protected Vector2 UpOf(int player) => Zones[player].up;

        protected void Burst(int player, RectTransform at, int n, Color[] colors, UIParticles.Kind kind,
            float speed = 600f, float size = 18f, float life = 0.6f, float gravity = 1400f, float spread = 360f)
        {
            if (Fx.Layer == null) return;
            Fx.Layer.Burst(at.position, n, colors, kind, speed, size, life, gravity, UpOf(player), spread);
        }

        protected void Shake(int player, float amount = 16f) => Shaker.Shake(Zones[player], amount);

        /// <summary>
        /// Updates the shared HUD kit from the scores: each player's progress track (towards
        /// <see cref="ScoreTarget"/>, or towards the leader's score when the clock decides), the
        /// match-point glow at 80% of the target, and the leader's crown. The crown only moves once a
        /// new lead has held for a second, so it never flickers between close players.
        /// </summary>
        protected void RefreshHud(int[] scores)
        {
            if (Huds == null || scores == null) return;
            int best = int.MinValue, bestAt = -1, ties = 0;
            for (int i = 0; i < scores.Length; i++)
            {
                if (scores[i] > best) { best = scores[i]; bestAt = i; ties = 1; }
                else if (scores[i] == best && !SameTeam(i, bestAt)) ties++;   // teammates share a total: not a tie
            }
            int now = PlayerCount > 1 && ties == 1 && best > 0 ? bestAt : -1;
            if (now != leaderCandidate) { leaderCandidate = now; leaderSince = Time.time; }
            if (leaderCandidate != leader && (Time.time - leaderSince >= 1f || Done)) leader = leaderCandidate;

            for (int i = 0; i < Huds.Length && i < scores.Length; i++)
            {
                var h = Huds[i];
                if (h == null) continue;
                float progress = ScoreTarget > 0 ? (float)scores[i] / ScoreTarget : best > 0 ? (float)scores[i] / best : 0f;
                if (!HudPips) h.SetProgress(Mathf.Clamp01(progress), ScoreTarget > 0 && scores[i] >= ScoreTarget * 0.8f);
                if (!Done) h.SetLeader(HudCrown && leader >= 0 && (i == leader || SameTeam(i, leader)));
            }
        }

        // --- Override these --------------------------------------------------------

        protected abstract void BuildZone(int player, RectTransform zone);
        /// <summary>Called once after all zones are built (before the countdown).</summary>
        protected virtual void OnStart() { }
        /// <summary>Called when the countdown says GO!.</summary>
        protected virtual void OnBegin() { }
        protected virtual void OnTouch(int player, Vector2 screenPos) { }
        protected virtual void Tick(float dt) { }
    }

    /// <summary>
    /// A quiet corner read-out along the player's own edge: the score in a darker-tone pill at the
    /// bottom-left, the time left in a smaller pill at the bottom-right, and between them a thin
    /// progress track (how close you are to winning). The leader's pill wears a small gold crown,
    /// and a gold pip pulses on match point. Scores pop (and flash white or dark) when they change.
    /// </summary>
    public class ZoneHeader
    {
        public readonly RectTransform Root;
        readonly TextMeshProUGUI score, timer;
        readonly ChunkyBox timerPill, scorePill;
        readonly HudTrack track;
        readonly RectTransform crown;
        int lastScore = int.MinValue;
        bool isLeader, highlighted;
        readonly Color col, pill, ink;
        readonly RectTransform scoreRT;
        readonly bool compact;
        readonly float trackCentre;
        RectTransform streakChip, goChip;
        TextMeshProUGUI streakText, goText;
        ChunkyBox goBox;
        int shownStreak, shownGo;

        /// <summary>Space the corner read-out takes at the bottom of a zone.</summary>
        public static float Height(bool compact) => compact ? 78 : 96;

        /// <param name="hasTarget">The game is won by reaching a score, so the clock is only a backstop:
        /// its pill is smaller and shows a clock glyph.</param>
        public ZoneHeader(RectTransform zone, int player, bool compact, bool showTimer = true, float unused = 0, bool hasTarget = false, bool emblem = false)
        {
            col = PlayerStyle.Color(player);
            pill = PlayerStyle.Tone(player, 0.1f);
            ink = PlayerStyle.Tone(player, 0.42f);
            float h = compact ? 62 : 76;
            this.compact = compact;
            Root = UI.Rect("Corner", zone);
            Root.anchorMin = Vector2.zero;
            Root.anchorMax = new Vector2(1, 0);
            Root.pivot = new Vector2(0.5f, 0);
            Root.offsetMin = new Vector2(14, 16);
            Root.offsetMax = new Vector2(-14, 16 + h);

            float scoreW = compact ? 116 : 150;
            var sRT = UI.Rect("ScorePill", Root);
            sRT.anchorMin = sRT.anchorMax = new Vector2(0, 0.5f);
            sRT.pivot = new Vector2(0, 0.5f);
            sRT.sizeDelta = new Vector2(scoreW, h);
            scoreRT = sRT;
            scorePill = UI.Chunky(sRT, pill, 40, 0, "Pill");
            score = UI.Text(sRT, "0", compact ? 50 : 64, ink, TextLook.Plain, "Score");
            if (emblem)
            {
                // The seat's hat emblem beside the score, so you know your shape as well as your colour.
                float ew = compact ? 34 : 42;
                score.rectTransform.offsetMin = new Vector2(ew * 0.75f, 0);
                var eRT = UI.Rect("Emblem", sRT);
                eRT.anchorMin = eRT.anchorMax = new Vector2(0, 0.5f);
                eRT.pivot = new Vector2(0, 0.5f);
                eRT.sizeDelta = new Vector2(ew, ew);
                eRT.anchoredPosition = new Vector2(compact ? 12 : 16, 0);
                int seat = player;
                var eCol = ink;
                UI.Shape(eRT, (p, r) => Icons.Emblem(p, r.center, r.width * 0.36f, seat, eCol), "Icon");
            }

            // Leader crown, sitting on the pill's top edge.
            crown = UI.Rect("Crown", sRT);
            crown.anchorMin = crown.anchorMax = new Vector2(0.5f, 1f);
            crown.sizeDelta = compact ? new Vector2(40, 30) : new Vector2(50, 38);
            crown.anchoredPosition = new Vector2(0, compact ? 8 : 10);
            UI.Shape(crown, (p, r) => Icons.Crown(p, new Vector2(r.center.x, r.yMin + 2), r.width * 0.9f, 0), "Icon");
            crown.localScale = Vector3.zero;

            float timerW = 0;
            if (showTimer)
            {
                timerW = hasTarget ? (compact ? 76 : 96) : (compact ? 84 : 104);
                var tRT = UI.Rect("TimerPill", Root);
                tRT.anchorMin = tRT.anchorMax = new Vector2(1, 0.5f);
                tRT.pivot = new Vector2(1, 0.5f);
                tRT.sizeDelta = new Vector2(timerW, h * (hasTarget ? 0.66f : 0.78f));
                timerPill = UI.Chunky(tRT, pill, 40, 0, "Pill");
                timer = UI.Text(tRT, "", hasTarget ? (compact ? 26 : 32) : (compact ? 32 : 40), ink, TextLook.Plain, "Timer");
                if (hasTarget)
                {
                    // Clock glyph before the digits: the score is the goal, the clock is the backstop.
                    timer.rectTransform.offsetMin = new Vector2(compact ? 22 : 28, 0);
                    var clk = UI.Rect("Clock", tRT);
                    clk.anchorMin = clk.anchorMax = new Vector2(0, 0.5f);
                    clk.sizeDelta = compact ? new Vector2(26, 26) : new Vector2(32, 32);
                    clk.anchoredPosition = new Vector2(compact ? 20 : 25, 0);
                    var inkCol = ink;
                    UI.Shape(clk, (p, r) => Glyphs.Clock(p, r, inkCol), "Icon");
                }
            }

            // Progress track between the pills.
            var trRT = UI.Rect("Track", Root);
            trRT.anchorMin = new Vector2(0, 0.5f);
            trRT.anchorMax = new Vector2(1, 0.5f);
            trRT.offsetMin = new Vector2(scoreW + 14, compact ? -5 : -6);
            trRT.offsetMax = new Vector2(-(timerW + 14), compact ? 5 : 6);
            trackCentre = (scoreW - timerW) * 0.5f;
            track = trRT.gameObject.AddComponent<HudTrack>();
            track.raycastTarget = false;
            track.Back = Palette.A(PlayerStyle.Tone(player), 0.5f);
        }

        public RectTransform ScoreRect => (RectTransform)score.transform.parent;

        public void SetScore(int value)
        {
            if (value == lastScore) return;
            bool up = value > lastScore && lastScore != int.MinValue;
            bool down = value < lastScore;
            lastScore = value;
            score.text = value.ToString();
            if (up || down)
            {
                Spring.Pop(score.transform.parent, up ? 6f : 4f);
                scorePill.SetFill(down ? Palette.Darken(col, 0.6f) : Palette.Cream);
                score.color = down ? Palette.Cream : col;
                scorePill.StartCoroutineSafe(Ease.Delay(down ? 0.35f : 0.25f, () =>
                {
                    if (highlighted) return;   // the win moment's white pill stays white
                    if (scorePill) scorePill.SetFill(pill);
                    if (score) score.color = ink;
                }));
            }
        }

        public void SetTimer(string text, bool hurry)
        {
            if (timer == null) return;
            if (timer.text != text && hurry) Spring.Pop(timerPill.transform, 3f);
            timer.text = text;
            timer.color = hurry ? col : ink;
            timerPill.SetFill(hurry ? Palette.Cream : pill);
        }

        /// <summary>How far along the track (0..1); <paramref name="matchPoint"/> makes it pulse gold-tipped.</summary>
        public void SetProgress(float value, bool matchPoint) => track.Set(value, matchPoint);

        /// <summary>The winner's pill: white face, seat-colour digits, so it pops at the win moment.</summary>
        public void Highlight()
        {
            highlighted = true;
            isLeader = false;
            crown.localScale = Vector3.zero;   // the win moment drops its own, bigger crown
            if (goChip != null) { Spring.On(goChip).SetRest(Vector3.zero); goChip.localScale = Vector3.zero; }
            if (streakChip != null) { Spring.On(streakChip).SetRest(Vector3.zero); streakChip.localScale = Vector3.zero; }
            Spring.On(crown).SetRest(Vector3.zero);
            scorePill.SetFill(Palette.Cream);
            score.color = col;
        }

        /// <summary>Round pips ("●●○") in place of the progress track.</summary>
        public void SetPips(int done, int total) => track.SetPips(done, total);

        /// <summary>Show or hide the leader's crown.</summary>
        public void SetLeader(bool on)
        {
            if (on == isLeader) return;
            isLeader = on;
            Spring.On(crown).SetRest(on ? Vector3.one : Vector3.zero);
            if (on) Spring.Pop(crown, 6f);
            else crown.localScale = Vector3.zero;
        }

        /// <summary>A small flat pill (cream by default) with one line of seat-colour text; starts hidden.</summary>
        RectTransform MakeChip(RectTransform parent, string name, float height, float fontSize, out ChunkyBox box, out TextMeshProUGUI text)
        {
            var rt = UI.Rect(name, parent);
            rt.sizeDelta = new Vector2(height * 2, height);
            box = UI.Chunky(rt, Palette.Cream, height * 0.5f, 0, "Pill");
            text = UI.Text(rt, "", fontSize, col, TextLook.Plain, "Text");
            rt.localScale = Vector3.zero;
            return rt;
        }

        static void FitChip(RectTransform chip, TextMeshProUGUI text, float pad)
        {
            float w = text.GetPreferredValues(text.text).x + pad;
            chip.sizeDelta = new Vector2(Mathf.Max(w, chip.sizeDelta.y * 1.4f), chip.sizeDelta.y);
        }

        /// <summary>Correct bops in a row. Shown from 3 as a little "×3" chip on the score pill's corner;
        /// it pops on every step and drops away when the run breaks.</summary>
        public void SetStreak(int n)
        {
            int show = n >= 3 ? n : 0;
            if (show == shownStreak) return;
            shownStreak = show;
            if (streakChip == null)
            {
                streakChip = MakeChip(scoreRT, "Streak", compact ? 30 : 36, compact ? 24 : 28, out _, out streakText);
                streakChip.anchorMin = streakChip.anchorMax = new Vector2(1, 1);
                streakChip.anchoredPosition = new Vector2(compact ? -6 : -8, compact ? -2 : -2);
            }
            var spring = Spring.On(streakChip);
            if (show == 0) { spring.SetRest(Vector3.zero); return; }
            streakText.text = $"×{show}";
            FitChip(streakChip, streakText, compact ? 18 : 22);
            // A bigger step at 5 and 10, so a long run feels like it's building.
            float size = show >= 10 ? 1.2f : show >= 5 ? 1.1f : 1f;
            spring.SetRest(Vector3.one * size);
            Spring.Pop(streakChip, show == 5 || show == 10 ? 8f : 4f);
        }

        /// <summary>Points still needed. From 3 a "3 TO GO" chip sits over the track; at 1 it turns into a
        /// gold "MATCH POINT!" ribbon. 0 or more than 3 hides it.</summary>
        public void SetToGo(int left)
        {
            int show = left >= 1 && left <= 3 ? left : 0;
            if (show == shownGo) return;
            shownGo = show;
            if (goChip == null)
            {
                goChip = MakeChip(Root, "ToGo", compact ? 34 : 42, compact ? 24 : 30, out goBox, out goText);
                goChip.anchorMin = goChip.anchorMax = new Vector2(0.5f, 1);
                goChip.pivot = new Vector2(0.5f, 0);
                // In the narrow 3–4 player zones it rides higher, clear of the crown and the streak chip.
                goChip.anchoredPosition = new Vector2(trackCentre, compact ? 26 : 8);
            }
            var spring = Spring.On(goChip);
            if (show == 0) { spring.SetRest(Vector3.zero); return; }
            bool matchPoint = show == 1;
            goText.text = matchPoint ? "MATCH POINT!" : $"{show} TO GO";
            goText.color = matchPoint ? Palette.Ink : col;
            goBox.SetFill(matchPoint ? Palette.Gold : Palette.Cream);
            FitChip(goChip, goText, compact ? 26 : 34);
            spring.SetRest(Vector3.one);
            Spring.Pop(goChip, matchPoint ? 9f : 5f);
            Sfx.Play(Sfx.Id.Beep, matchPoint ? 0.7f : 0.45f, matchPoint ? 1.5f : 1.25f, 0f);
        }

        /// <summary>Kept for the games that call it; the corner read-out has no face to change.</summary>
        public void SetMood(Icons.Mood m, float seconds = 0) { }
    }

    /// <summary>The thin progress-to-win track: tone background, white fill that eases to the value,
    /// and on match point a gently pulsing fill with a gold pip at its tip.</summary>
    public class HudTrack : ShapeGraphic
    {
        public Color Back;
        float target, shown;
        bool matchPoint;
        int pips, pipsDone;

        public void SetPips(int done, int total)
        {
            if (done == pipsDone && total == pips) return;
            pipsDone = done;
            pips = total;
            Redraw();
        }

        public void Set(float value, bool match)
        {
            if (Mathf.Approximately(value, target) && match == matchPoint) return;
            target = value;
            matchPoint = match;
            Redraw();
        }

        protected override void Awake() { base.Awake(); Paint = Draw; }

        void Update()
        {
            if (Mathf.Abs(shown - target) > 0.002f)
            {
                shown = Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime * 2.5f);
                Redraw();
            }
            else if (matchPoint) Redraw();   // pulse
        }

        void Draw(Painter p, Rect r)
        {
            float h = r.height;
            if (pips > 0)
            {
                float d = h * 2.4f, gap = h * 1.4f;
                float x0 = r.center.x - (pips - 1) * (d + gap) / 2f;
                for (int k = 0; k < pips; k++)
                    p.Circle(new Vector2(x0 + k * (d + gap), r.center.y), d / 2, k < pipsDone ? Palette.A(Palette.Cream, 0.9f) : Back);
                return;
            }
            p.RoundedRect(r, h / 2, Back);
            if (shown <= 0.001f) return;
            float w = Mathf.Max(h, r.width * shown);
            float a = matchPoint ? 0.7f + 0.3f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.2f) : 0.85f;
            p.RoundedRect(new Rect(r.x, r.y, w, h), h / 2, Palette.A(Palette.Cream, a));
            if (matchPoint) p.Circle(new Vector2(r.x + w - h / 2, r.center.y), h * 0.95f, Palette.Gold);
        }
    }

    static class CoroutineExt
    {
        /// <summary>StartCoroutine that silently skips inactive/destroyed hosts.</summary>
        public static void StartCoroutineSafe(this MonoBehaviour host, IEnumerator routine)
        {
            if (host != null && host.isActiveAndEnabled) host.StartCoroutine(routine);
        }
    }
}
