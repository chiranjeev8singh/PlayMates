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

        public void Init(int players)
        {
            PlayerCount = players;
            var root = (RectTransform)transform;
            Zones = new RectTransform[players];
            Flipped = new bool[players];
            Backdrops = new Backdrop[players];
            foreach (var (player, min, max, flipped) in Layout(players))
            {
                var outer = UI.Rect($"Zone{player}", root).Anchor(min, max, Gap);
                outer.pivot = new Vector2(0.5f, 0.5f);
                if (flipped) outer.localEulerAngles = new Vector3(0, 0, 180);
                UI.ClipChildren(outer);   // stencil mask: RectMask2D clips everything once rotated 180°
                var inner = UI.Rect("Content", outer).Stretch();   // shaken on impacts
                var bd = Backdrop.Create(inner, PlayerStyle.ZoneTop(player), PlayerStyle.ZoneBottom(player));
                Backdrops[player] = bd;
                Zones[player] = inner;
                Flipped[player] = flipped;
            }
            for (int i = 0; i < players; i++) BuildZone(i, Zones[i]);
            OnStart();
            if (UseCountdown) StartCoroutine(Countdown());
            else BeginPlay();
        }

        /// <summary>Zone anchors per player count: (player, anchorMin, anchorMax, rotated 180°).</summary>
        static (int, Vector2, Vector2, bool)[] Layout(int n)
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

        // --- Countdown ---------------------------------------------------------------

        IEnumerator Countdown()
        {
            yield return new WaitForSeconds(0.35f);   // let the transition open first
            var labels = new TextMeshProUGUI[PlayerCount];
            for (int i = 0; i < PlayerCount; i++)
            {
                labels[i] = UI.Text(Zones[i], "", Compact ? 150 : 190, Palette.Cream, TextLook.Outline, "Countdown");
                labels[i].rectTransform.SetAsLastSibling();
            }
            string[] steps = { "3", "2", "1", "GO!" };
            for (int s = 0; s < steps.Length; s++)
            {
                bool go = s == steps.Length - 1;
                Sfx.Play(go ? Sfx.Id.Go : Sfx.Id.Beep, 1f, 1f, 0f);
                if (go) Haptics.Play(Haptics.Kind.Medium);
                for (int i = 0; i < PlayerCount; i++)
                {
                    labels[i].text = steps[s];
                    labels[i].color = go ? Palette.Gold : Palette.Cream;
                    labels[i].alpha = 1;
                    labels[i].rectTransform.localScale = Vector3.one * 0.2f;
                    labels[i].rectTransform.localEulerAngles = new Vector3(0, 0, go ? -8 : 0);
                }
                if (go) BeginPlay();
                float dur = go ? 0.7f : 0.62f;
                yield return Ease.Tween(dur, k =>
                {
                    for (int i = 0; i < PlayerCount; i++)
                    {
                        if (labels[i] == null) continue;
                        float pop = Ease.OutBack(Mathf.Clamp01(k * dur / 0.32f));
                        labels[i].rectTransform.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1f, pop) * (1 + 0.1f * k);
                        labels[i].alpha = k < 0.7f ? 1 : 1 - (k - 0.7f) / 0.3f;
                    }
                }, Ease.Linear, unscaled: false);
            }
            foreach (var l in labels) if (l != null) Destroy(l.gameObject);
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
            }
            BeginPlay();
        }

        /// <summary>True when each zone is small (3–4 players), so games can scale things down.</summary>
        protected bool Compact => PlayerCount >= 3;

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
            if (Done || Zones == null || !Begun) return;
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
            if (!Done && Begun) Tick(Time.deltaTime);
        }

        protected void Finish(int[] scores)
        {
            if (Done) return;
            Done = true;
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
    /// bottom-left, the time left in a smaller one at the bottom-right. No faces, names or bars, so
    /// the colour field does the talking. Scores pop (and flash white or dark) when they change.
    /// </summary>
    public class ZoneHeader
    {
        public readonly RectTransform Root;
        readonly TextMeshProUGUI score, timer;
        readonly ChunkyBox timerPill, scorePill;
        int lastScore = int.MinValue;
        readonly Color col, pill, ink;

        /// <summary>Space the corner read-out takes at the bottom of a zone.</summary>
        public static float Height(bool compact) => compact ? 74 : 92;

        public ZoneHeader(RectTransform zone, int player, bool compact, bool showTimer = true, float unused = 0)
        {
            col = PlayerStyle.Color(player);
            pill = PlayerStyle.Tone(player, 0.1f);
            ink = PlayerStyle.Tone(player, 0.42f);
            float h = compact ? 62 : 76;
            Root = UI.Rect("Corner", zone);
            Root.anchorMin = Vector2.zero;
            Root.anchorMax = new Vector2(1, 0);
            Root.pivot = new Vector2(0.5f, 0);
            Root.offsetMin = new Vector2(14, 12);
            Root.offsetMax = new Vector2(-14, 12 + h);

            var sRT = UI.Rect("ScorePill", Root);
            sRT.anchorMin = sRT.anchorMax = new Vector2(0, 0.5f);
            sRT.pivot = new Vector2(0, 0.5f);
            sRT.sizeDelta = new Vector2(compact ? 116 : 150, h);
            scorePill = UI.Chunky(sRT, pill, 40, 0, "Pill");
            score = UI.Text(sRT, "0", compact ? 50 : 64, ink, TextLook.Plain, "Score");

            if (showTimer)
            {
                var tRT = UI.Rect("TimerPill", Root);
                tRT.anchorMin = tRT.anchorMax = new Vector2(1, 0.5f);
                tRT.pivot = new Vector2(1, 0.5f);
                tRT.sizeDelta = new Vector2(compact ? 84 : 104, h * 0.78f);
                timerPill = UI.Chunky(tRT, pill, 40, 0, "Pill");
                timer = UI.Text(tRT, "", compact ? 32 : 40, ink, TextLook.Plain, "Timer");
            }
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

        /// <summary>Kept for the games that call it; the corner read-out has no face to change.</summary>
        public void SetMood(Icons.Mood m, float seconds = 0) { }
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
