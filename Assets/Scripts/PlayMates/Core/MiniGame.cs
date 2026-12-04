using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace PlayMates
{
    /// <summary>
    /// Base class for every mini game.
    ///
    /// Creates one zone per player, laid out like a shared-device board game: players on the
    /// top side get zones rotated 180° so they face their own edge. Every finger that touches
    /// the screen is routed to the zone it lands in, so all players can tap at once.
    /// Subclasses override BuildZone, OnStart, OnTouch and Tick, and call Finish(scores).
    /// </summary>
    public abstract class MiniGame : MonoBehaviour
    {
        const float Gap = 2f;

        public int PlayerCount { get; private set; }
        public bool Done { get; private set; }
        public event Action<int[]> Finished;

        protected RectTransform[] Zones;

        public void Init(int players)
        {
            PlayerCount = players;
            var root = (RectTransform)transform;
            Zones = new RectTransform[players];
            foreach (var (player, min, max, flipped) in Layout(players))
            {
                var z = UI.Rect($"Zone{player}", root).Anchor(min, max, Gap);
                z.pivot = new Vector2(0.5f, 0.5f);
                if (flipped) z.localEulerAngles = new Vector3(0, 0, 180);
                UI.ClipChildren(z);   // stencil mask: RectMask2D clips everything once rotated 180°
                UI.Box(z, PlayerStyle.ZoneColor(player), 0, "Background");
                Zones[player] = z;
            }
            for (int i = 0; i < players; i++) BuildZone(i, Zones[i]);
            OnStart();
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
            if (Done || Zones == null) return;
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
            if (!Done) Tick(Time.deltaTime);
        }

        protected void Finish(int[] scores)
        {
            if (Done) return;
            Done = true;
            Finished?.Invoke(scores);
        }

        // --- Override these --------------------------------------------------------

        protected abstract void BuildZone(int player, RectTransform zone);
        protected virtual void OnStart() { }
        protected virtual void OnTouch(int player, Vector2 screenPos) { }
        protected virtual void Tick(float dt) { }
    }
}
