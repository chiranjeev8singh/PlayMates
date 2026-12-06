using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>Home: pick 1–4 players, then a game. Only games that support the chosen
    /// player count are shown.</summary>
    public partial class HomeScreen : MonoBehaviour
    {
        public event Action<GameInfo, int> PlayRequested;
        public int PlayerCount { get; private set; }
        /// <summary>The game cards currently shown (tests).</summary>
        public IReadOnlyList<Pressable> Cards => cards;


        readonly List<Pressable> segments = new List<Pressable>();
        readonly List<Pressable> cards = new List<Pressable>();
        readonly List<TextMeshProUGUI> numbers = new List<TextMeshProUGUI>();
        readonly List<ShapeGraphic> seatDots = new List<ShapeGraphic>();
        UIParticles fx;

        public static HomeScreen Create(RectTransform parent, int players)
        {
            var rt = UI.Rect("Home", parent).Stretch();
            var home = rt.gameObject.AddComponent<HomeScreen>();
            home.Build(rt, players);
            return home;
        }

        void Build(RectTransform root, int players) => BuildD(root, players);   // HomeScreenD.cs

        void OnEnable() { if (fx != null) Fx.Layer = fx; }

        IEnumerator DropIn(RectTransform rt, float delay)
        {
            rt.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(delay + 0.1f);
            yield return Ease.Tween(0.45f, k => rt.localScale = Vector3.one * k, Ease.OutElastic);
        }

        static void PaintPlayerFaces(Painter p, Rect r, int n)
        {
            float s = Mathf.Min(r.width, r.height);
            Vector2[] spots = n switch
            {
                1 => new[] { new Vector2(0, 0) },
                2 => new[] { new Vector2(-0.24f, 0), new Vector2(0.24f, 0) },
                3 => new[] { new Vector2(-0.25f, -0.18f), new Vector2(0.25f, -0.18f), new Vector2(0, 0.22f) },
                _ => new[] { new Vector2(-0.23f, 0.21f), new Vector2(0.23f, 0.21f), new Vector2(-0.23f, -0.21f), new Vector2(0.23f, -0.21f) },
            };
            float fs = n == 1 ? s * 0.9f : n == 2 ? s * 0.55f : s * 0.48f;
            for (int k = 0; k < n; k++)
            {
                var c = r.center + spots[k] * s;
                Icons.Face(p, new Rect(c.x - fs / 2, c.y - fs / 2, fs, fs), PlayerStyle.Color(k));
            }
        }

        /// <summary>Choose the player count and show the games that support it. Public for tests.</summary>
        public void Select(int n, bool silent = false) => SelectD(n, silent);

        IEnumerator PopIn(RectTransform rt, float delay)
        {
            rt.localScale = Vector3.one * 0.01f;
            yield return new WaitForSecondsRealtime(delay);
            if (rt == null) yield break;
            Spring.On(rt).SetRest(Vector3.one);
            yield return Ease.Tween(0.4f, k => { if (rt != null) rt.localScale = Vector3.one * Mathf.Max(0.01f, k); }, Ease.OutBack);
        }
    }
}
