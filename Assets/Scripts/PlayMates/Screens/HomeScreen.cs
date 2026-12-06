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
            if (Style != 0) { BuildV3(root, players); return; }   // design options, HomeScreenOptions.cs
            Backdrop.Create(root, Palette.Paper, Palette.Paper);

            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var content = UI.Rect("Content", safe).Stretch(26, 0, 26, 0);

            var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 18;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;

            BuildHeader(content);

            // ── Who's playing: four seat pills, each a number over that many seat dots ──
            var playersL = UI.Text(content, "WHO'S PLAYING?", 34, Palette.Muted, TextLook.Plain, "PlayersLabel");
            playersL.Layout(prefHeight: 40, flexHeight: 0);
            var seg = UI.Rect("PlayerPicker", content);
            seg.Layout(prefHeight: 128, flexHeight: 0);   // don't let the buttons' stretch take the list's space
            for (int n = 1; n <= 4; n++)
            {
                int count = n;
                var cell = UI.Rect($"Players{n}", seg);
                cell.anchorMin = cell.anchorMax = new Vector2((n - 0.5f) / 4f, 0.5f);
                cell.sizeDelta = new Vector2(146, 120);
                var b = UI.Button(cell, null, Palette.Cream, 0, 40, 6, "Button");
                var num = UI.Text(b.Content, count.ToString(), 52, Palette.Ink, TextLook.Plain, "Number");
                num.rectTransform.Stretch(0, 38, 0, 0);
                int slot = n - 1;
                var dots = UI.Shape(b.Content, (p, r) =>
                {
                    bool on = PlayerCount == count;
                    float d = 26f, y = r.yMin + 28f;
                    float x0 = r.center.x - (count - 1) * d / 2f;
                    for (int k = 0; k < count; k++)
                        Glyphs.SeatDot(p, new Vector2(x0 + k * d, y), 8.5f, PlayerStyle.Color(k), on ? Palette.Cream : Palette.A(Palette.Cream, 0f));
                }, "Seats");
                b.Clicked += () => Select(count);
                segments.Add(b);
                numbers.Add(num);
                seatDots.Add(dots);
            }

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
            gridLayout.spacing = new Vector2(0, 18);
            gridLayout.padding = new RectOffset(0, 0, 6, 30);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 1;
            var fitter = grid.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = grid;

            fx = UIParticles.Create(root, "Fx");
            Fx.Layer = fx;

            Select(players, silent: true);
        }

        void OnEnable() { if (fx != null) Fx.Layer = fx; }

        /// <summary>A solid colour panel across the top (it runs up under the status bar) with
        /// rounded bottom corners, soft tone bubbles, the big white title and the sound toggles.</summary>
        void BuildHeader(RectTransform content)
        {
            var header = UI.Rect("Header", content);
            header.Layout(prefHeight: 330, flexHeight: 0);
            // Ink, not a seat colour: player colours are kept for the players.
            var panelCol = Palette.Ink;
            UI.Shape(header, (p, r) =>
            {
                // Reach past the content insets (26) to the screen edges, and far up past the top.
                var panel = new Rect(r.x - 26, r.y, r.width + 52, r.height + 2000);
                p.RoundedRect(panel, 60, panelCol);
                var tone = Palette.Hex(0x353E70);
                p.Circle(new Vector2(panel.xMin + 70, r.yMax - 40), 150, tone);
                p.Circle(new Vector2(panel.xMax - 60, r.y + 110), 110, tone);
            }, "Panel");

            var bar = UI.Rect("Toggles", header);
            bar.anchorMin = new Vector2(0, 1);
            bar.anchorMax = new Vector2(1, 1);
            bar.pivot = new Vector2(0.5f, 1);
            bar.sizeDelta = new Vector2(0, 84);
            bar.anchoredPosition = new Vector2(0, -14);
            MakeToggle(bar, 0, (p, r) => Icons.Speaker(p, r, Sfx.SoundOn), () => Sfx.SoundOn = !Sfx.SoundOn);
            MakeToggle(bar, 1, (p, r) => Icons.Note(p, r, Sfx.MusicOn), () => Sfx.MusicOn = !Sfx.MusicOn);
            MakeToggle(bar, 2, (p, r) => Glyphs.Phone(p, r, Haptics.On), () => { Haptics.On = !Haptics.On; Haptics.Play(Haptics.Kind.Medium); });

            var title = UI.Text(header, "PLAYMATES", 112, Palette.Cream, TextLook.Outline, "Title");
            title.rectTransform.anchorMin = new Vector2(0, 0.5f);
            title.rectTransform.anchorMax = new Vector2(1, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(0, 130);
            title.rectTransform.anchoredPosition = new Vector2(0, -10);
            title.enableAutoSizing = true;
            title.fontSizeMin = 70;
            title.fontSizeMax = 112;
            StartCoroutine(DropIn(title.rectTransform, 0f));

            var tag = UI.Text(header, "Party games for 1-4 players on one phone!", 32, Palette.Cream, TextLook.Outline, "Tagline");
            tag.rectTransform.anchorMin = new Vector2(0, 0);
            tag.rectTransform.anchorMax = new Vector2(1, 0);
            tag.rectTransform.pivot = new Vector2(0.5f, 0);
            tag.rectTransform.sizeDelta = new Vector2(0, 44);
            tag.rectTransform.anchoredPosition = new Vector2(0, 50);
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
            rt.sizeDelta = new Vector2(80, 82);
            rt.anchoredPosition = new Vector2(-slot * 96, 0);
            var b = UI.Button(rt, null, Palette.Cream, 0, 40, 4, "Button");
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
            if (Style != 0) return;
            // Two columns that fill the width; cards keep a fixed height.
            float w = grid.rect.width;
            if (Mathf.Approximately(w, lastWidth) || w <= 0) return;
            lastWidth = w;
            gridLayout.cellSize = new Vector2(w, 196);
        }

        /// <summary>Choose the player count and show the games that support it. Public for tests.</summary>
        public void Select(int n, bool silent = false)
        {
            if (Style != 0) { SelectV3(n, silent); return; }
            PlayerCount = n;
            for (int k = 0; k < segments.Count; k++)
            {
                bool on = k + 1 == n;
                segments[k].Box.SetFill(on ? Palette.Ink : Palette.Cream);
                numbers[k].color = on ? Palette.Cream : Palette.Ink;
                seatDots[k].Redraw();
                Spring.On(segments[k].transform).SetRest(Vector3.one * (on ? 1.04f : 1f));
                if (on && !silent) { Spring.Pop(segments[k].transform, 7f); Haptics.Play(Haptics.Kind.Light); }
            }
            cards.Clear();
            for (int c = grid.childCount - 1; c >= 0; c--) Destroy(grid.GetChild(c).gameObject);
            int idx = 0;
            foreach (var g in GameCatalog.All)
                if (n >= g.MinPlayers && n <= g.MaxPlayers) Card(g, idx++);
        }

        /// <summary>A full-width flat colour block: big white title and a short line on the left,
        /// the game's picture on a tone disc on the right.</summary>
        void Card(GameInfo g, int index)
        {
            var cell = UI.Rect(g.Id, grid);
            var b = UI.Button(cell, null, g.Color, 0, 44, 0, "Card");
            var face = b.Content;

            UI.Shape(face, (p, r) =>
            {
                var tone = Palette.Darken(g.Color, 0.1f);
                p.Circle(new Vector2(r.xMax - r.height * 0.62f, r.center.y), r.height * 0.44f, tone);
            }, "Bubbles");

            var icon = UI.Rect("Icon", face);
            icon.anchorMin = icon.anchorMax = new Vector2(1, 0.5f);
            icon.sizeDelta = new Vector2(170, 160);
            icon.anchoredPosition = new Vector2(-120, 0);
            UI.Shape(icon, g.PaintIcon, "IconShape");
            Bob.On(icon, 5f, 1.8f, index * 0.27f, 3f);

            var title = UI.Text(face, g.Title.ToUpperInvariant(), 52, Palette.Cream, TextLook.Outline, "Title");
            title.alignment = TextAlignmentOptions.BottomLeft;
            title.rectTransform.Stretch(34, 96, 230, 26);
            title.enableAutoSizing = true;
            title.fontSizeMin = 34;
            title.fontSizeMax = 52;

            var sub = UI.Text(face, g.Subtitle, 28, Palette.Cream, TextLook.Outline, "Subtitle");
            sub.alignment = TextAlignmentOptions.TopLeft;
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.rectTransform.Stretch(34, 18, 230, 104);
            sub.enableAutoSizing = true;
            sub.fontSizeMin = 22;
            sub.fontSizeMax = 28;

            // The win condition at a glance, top-right.
            if (!string.IsNullOrEmpty(g.Chip))
            {
                var chip = UI.Rect("Chip", face);
                chip.anchorMin = chip.anchorMax = new Vector2(1, 1);
                chip.pivot = new Vector2(1, 1);
                chip.sizeDelta = new Vector2(Mathf.Max(150, g.Chip.Length * 15 + 36), 40);
                chip.anchoredPosition = new Vector2(-16, -14);
                UI.Chunky(chip, Palette.A(Palette.Cream, 0.75f), 20, 0, "Pill");
                UI.Text(chip, g.Chip, 24, Palette.Ink, TextLook.Plain, "Label");
            }
            if (g.Id == AppRoot.LastPlayed)
            {
                var tagRT = UI.Rect("LastPlayed", face);
                tagRT.anchorMin = tagRT.anchorMax = new Vector2(0, 1);
                tagRT.pivot = new Vector2(0, 1);
                tagRT.sizeDelta = new Vector2(176, 40);
                tagRT.anchoredPosition = new Vector2(30, -14);
                UI.Chunky(tagRT, Palette.Gold, 20, 0, "Pill");
                UI.Text(tagRT, "LAST PLAYED", 24, Palette.Ink, TextLook.Plain, "Label");
                title.rectTransform.offsetMax = new Vector2(title.rectTransform.offsetMax.x, -50);
            }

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
