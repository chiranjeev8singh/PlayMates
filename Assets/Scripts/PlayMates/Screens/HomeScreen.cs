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
    public class HomeScreen : MonoBehaviour
    {
        public event Action<GameInfo, int> PlayRequested;
        public int PlayerCount { get; private set; }
        /// <summary>The game cards currently shown (tests).</summary>
        public IReadOnlyList<Pressable> Cards => cards;

        static readonly Color[] TitleColors = { PlayerStyle.Color(0), PlayerStyle.Color(3), PlayerStyle.Color(2), PlayerStyle.Color(1), Palette.Purple };

        readonly List<Pressable> segments = new List<Pressable>();
        readonly List<Pressable> cards = new List<Pressable>();
        RectTransform grid;
        GridLayoutGroup gridLayout;
        float lastWidth = -1;
        UIParticles fx;

        public static HomeScreen Create(RectTransform parent, int players)
        {
            var rt = UI.Rect("Home", parent).Stretch();
            var home = rt.gameObject.AddComponent<HomeScreen>();
            home.Build(rt, players);
            return home;
        }

        void Build(RectTransform root, int players)
        {
            Backdrop.Create(root, Palette.Paper, Palette.Paper);
            UI.Shape(root, (p, r) => GameIntro.PaintBubbles(p, r, Palette.Darken(Palette.Paper, 0.06f)), "Bubbles");
            var ambient = UIParticles.Create(root, "Floaties");
            ambient.AmbientPerSecond = 2.2f;

            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var content = UI.Rect("Content", safe).Stretch(26, 0, 26, 16);

            var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 14;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;

            // Settings row (sound / music) at the top right.
            var top = UI.Rect("TopBar", content);
            top.Layout(prefHeight: 74, flexHeight: 0);
            MakeToggle(top, 0, (p, r) => Icons.Speaker(p, r, Sfx.SoundOn), () => Sfx.SoundOn = !Sfx.SoundOn);
            MakeToggle(top, 1, (p, r) => Icons.Note(p, r, Sfx.MusicOn), () => Sfx.MusicOn = !Sfx.MusicOn);

            BuildTitle(content);

            var playersL = UI.Text(content, "How many players?", 38, Palette.Ink, TextLook.Plain, "PlayersLabel");
            playersL.Layout(prefHeight: 52, flexHeight: 0);

            var seg = UI.Rect("PlayerPicker", content);
            seg.Layout(prefHeight: 138, flexHeight: 0);   // don't let the buttons' stretch take the list's space
            for (int n = 1; n <= 4; n++)
            {
                int count = n;
                var cell = UI.Rect($"Players{n}", seg).Anchor(new Vector2((n - 1) / 4f, 0), new Vector2(n / 4f, 1), 6);
                var b = UI.Button(cell, null, Palette.Cream, 0, 28, 12, "Button");
                var faces = UI.Shape(b.Content, (p, r) => PaintPlayerFaces(p, r, count), "Faces");
                faces.rectTransform.Stretch(6, 34, 6, 4);
                var num = UI.Text(b.Content, count.ToString(), 34, Palette.Ink, TextLook.Plain, "Number");
                num.rectTransform.anchorMin = new Vector2(0, 0);
                num.rectTransform.anchorMax = new Vector2(1, 0);
                num.rectTransform.pivot = new Vector2(0.5f, 0);
                num.rectTransform.sizeDelta = new Vector2(0, 38);
                num.rectTransform.anchoredPosition = new Vector2(0, -2);
                b.Clicked += () => Select(count);
                segments.Add(b);
            }

            var pickL = UI.Text(content, "Pick a game!", 38, Palette.Ink, TextLook.Plain, "GamesLabel");
            pickL.Layout(prefHeight: 52, flexHeight: 0);

            var scrollRT = UI.Rect("Scroll", content);
            scrollRT.Layout(flexHeight: 1);
            var scroll = scrollRT.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            var viewport = UI.Rect("Viewport", scrollRT).Stretch();
            viewport.gameObject.AddComponent<RectMask2D>().padding = new Vector4(-20, 0, -20, -10);
            UI.Box(viewport, new Color(0, 0, 0, 0), 0, "HitArea").raycastTarget = true;   // lets empty space drag the list
            grid = UI.Rect("Grid", viewport);
            grid.anchorMin = new Vector2(0, 1);
            grid.anchorMax = new Vector2(1, 1);
            grid.pivot = new Vector2(0.5f, 1);
            grid.offsetMin = grid.offsetMax = Vector2.zero;
            gridLayout = grid.gameObject.AddComponent<GridLayoutGroup>();
            gridLayout.spacing = new Vector2(18, 18);
            gridLayout.padding = new RectOffset(0, 0, 6, 30);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 2;
            var fitter = grid.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = grid;

            fx = UIParticles.Create(root, "Fx");
            Fx.Layer = fx;

            Select(players, silent: true);
        }

        void OnEnable() { if (fx != null) Fx.Layer = fx; }

        void BuildTitle(RectTransform content)
        {
            var title = UI.Rect("Title", content);
            title.Layout(prefHeight: 150, flexHeight: 0);
            const string word = "PlayMates";
            const float size = 124f, overlap = 2f;
            var letters = new TextMeshProUGUI[word.Length];
            var widths = new float[word.Length];
            float total = 0;
            for (int k = 0; k < word.Length; k++)
            {
                letters[k] = UI.Text(title, word[k].ToString(), size, TitleColors[k % TitleColors.Length], TextLook.Outline, $"L{k}");
                widths[k] = letters[k].GetPreferredValues(word[k].ToString()).x - overlap;
                total += widths[k];
            }
            float x = -total / 2;
            for (int k = 0; k < word.Length; k++)
            {
                var rt = letters[k].rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(widths[k] + 30, 150);
                rt.anchoredPosition = new Vector2(x + widths[k] / 2, 0);
                x += widths[k];
                rt.localEulerAngles = new Vector3(0, 0, (k % 2 == 0 ? 1 : -1) * 4);
                Bob.On(rt, 8f, 1.6f, k * 0.11f, 5f);
                StartCoroutine(DropIn(rt, 0.05f * k));
            }
            var tag = UI.Text(content, "Party games for 1-4 players on one phone!", 28, Palette.Muted, TextLook.Plain, "Tagline");
            tag.Layout(prefHeight: 34, flexHeight: 0);
        }

        IEnumerator DropIn(RectTransform rt, float delay)
        {
            rt.localScale = Vector3.zero;
            yield return new WaitForSecondsRealtime(delay + 0.1f);
            yield return Ease.Tween(0.45f, k => rt.localScale = Vector3.one * k, Ease.OutElastic);
        }

        void MakeToggle(RectTransform bar, int slot, Action<Painter, Rect> icon, Action toggle)
        {
            var rt = UI.Rect($"Toggle{slot}", bar);
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(1, 0.5f);
            rt.sizeDelta = new Vector2(78, 74);
            rt.anchoredPosition = new Vector2(-slot * 90, 0);
            var b = UI.Button(rt, null, Palette.Cream, 0, 30, 8, "Button");
            var g = UI.Shape(b.Content, (p, r) => icon(p, r), "Icon");
            b.Clicked += () => { toggle(); g.Redraw(); };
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

        void Update()
        {
            // Two columns that fill the width; cards keep a fixed height.
            float w = grid.rect.width;
            if (Mathf.Approximately(w, lastWidth) || w <= 0) return;
            lastWidth = w;
            gridLayout.cellSize = new Vector2((w - gridLayout.spacing.x) / 2f, 340);
        }

        /// <summary>Choose the player count and show the games that support it. Public for tests.</summary>
        public void Select(int n, bool silent = false)
        {
            PlayerCount = n;
            for (int k = 0; k < segments.Count; k++)
            {
                bool on = k + 1 == n;
                segments[k].Box.SetFill(on ? Palette.Gold : Palette.Cream);
                if (on && !silent) Spring.Pop(segments[k].transform, 7f);
            }
            cards.Clear();
            for (int c = grid.childCount - 1; c >= 0; c--) Destroy(grid.GetChild(c).gameObject);
            int idx = 0;
            foreach (var g in GameCatalog.All)
                if (n >= g.MinPlayers && n <= g.MaxPlayers) Card(g, idx++);
        }

        void Card(GameInfo g, int index)
        {
            var cell = UI.Rect(g.Id, grid);
            var b = UI.Button(cell, null, g.Color, 0, 40, 16, "Card");
            var face = b.Content;

            var icon = UI.Rect("Icon", face);
            icon.anchorMin = new Vector2(0.5f, 1);
            icon.anchorMax = new Vector2(0.5f, 1);
            icon.sizeDelta = new Vector2(170, 150);
            icon.anchoredPosition = new Vector2(0, -92);
            UI.Shape(icon, g.PaintIcon, "IconShape");
            Bob.On(icon, 6f, 1.8f, index * 0.27f, 4f);

            var title = UI.Text(face, g.Title, 42, Palette.Cream, TextLook.Outline, "Title");
            title.rectTransform.anchorMin = new Vector2(0, 0);
            title.rectTransform.anchorMax = new Vector2(1, 0);
            title.rectTransform.pivot = new Vector2(0.5f, 0);
            title.rectTransform.sizeDelta = new Vector2(-16, 56);
            title.rectTransform.anchoredPosition = new Vector2(0, 76);
            title.enableAutoSizing = true;
            title.fontSizeMin = 26;
            title.fontSizeMax = 42;

            var sub = UI.Text(face, g.Subtitle, 23, Palette.A(Palette.Cream, 0.95f), TextLook.Plain, "Subtitle");
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.rectTransform.anchorMin = new Vector2(0, 0);
            sub.rectTransform.anchorMax = new Vector2(1, 0);
            sub.rectTransform.pivot = new Vector2(0.5f, 0);
            sub.rectTransform.sizeDelta = new Vector2(-28, 70);
            sub.rectTransform.anchoredPosition = new Vector2(0, 8);
            sub.alignment = TextAlignmentOptions.Top;

            b.Clicked += () => PlayRequested?.Invoke(g, PlayerCount);
            cards.Add(b);
            StartCoroutine(PopIn((RectTransform)b.transform, 0.06f * index));
        }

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
