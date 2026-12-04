using System;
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

        readonly List<RoundedBox> segments = new List<RoundedBox>();
        RectTransform grid;
        GridLayoutGroup gridLayout;
        float lastWidth = -1;

        public static HomeScreen Create(RectTransform canvas, int players)
        {
            var rt = UI.Rect("Home", canvas).Stretch();
            var home = rt.gameObject.AddComponent<HomeScreen>();
            home.Build(rt, players);
            return home;
        }

        void Build(RectTransform root, int players)
        {
            UI.Box(root, Palette.Background, 0, "Background");
            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var content = UI.Rect("Content", safe).Stretch(28, 12, 28, 28);

            var col = content.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 22;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;

            var title = UI.Text(content, "PlayMates", 68, Color.white, true, "Title");
            title.alignment = TextAlignmentOptions.Left;
            title.Layout(prefHeight: 84);

            var playersL = UI.Text(content, "Players", 32, new Color(1, 1, 1, 0.8f), true, "PlayersLabel");
            playersL.alignment = TextAlignmentOptions.Left;
            playersL.Layout(prefHeight: 40);

            var seg = UI.Rect("PlayerPicker", content);
            seg.Layout(prefHeight: 76, flexHeight: 0);   // don't let the buttons' stretch take the list's space
            var segRow = seg.gameObject.AddComponent<HorizontalLayoutGroup>();
            segRow.spacing = 10;
            segRow.childControlWidth = segRow.childControlHeight = true;
            segRow.childForceExpandWidth = segRow.childForceExpandHeight = true;
            for (int n = 1; n <= 4; n++)
            {
                int count = n;
                var b = UI.Button(seg, n.ToString(), Palette.Control, 18, 34, $"Players{n}");
                b.onClick.AddListener(() => Select(count));
                segments.Add((RoundedBox)b.targetGraphic);
            }

            var scrollRT = UI.Rect("Scroll", content);
            scrollRT.Layout(flexHeight: 1);
            var scroll = scrollRT.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            var viewport = UI.Rect("Viewport", scrollRT).Stretch();
            viewport.gameObject.AddComponent<RectMask2D>();
            UI.Box(viewport, new Color(0, 0, 0, 0), 0, "HitArea").raycastTarget = true;   // lets empty space drag the list
            grid = UI.Rect("Grid", viewport);
            grid.anchorMin = new Vector2(0, 1);
            grid.anchorMax = new Vector2(1, 1);
            grid.pivot = new Vector2(0.5f, 1);
            grid.offsetMin = grid.offsetMax = Vector2.zero;
            gridLayout = grid.gameObject.AddComponent<GridLayoutGroup>();
            gridLayout.spacing = new Vector2(20, 20);
            gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            gridLayout.constraintCount = 2;
            var fitter = grid.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport;
            scroll.content = grid;

            Select(players);
        }

        void Update()
        {
            // Two columns that fill the width; cards keep a fixed height.
            float w = grid.rect.width;
            if (Mathf.Approximately(w, lastWidth) || w <= 0) return;
            lastWidth = w;
            gridLayout.cellSize = new Vector2((w - gridLayout.spacing.x) / 2f, 310);
        }

        /// <summary>Choose the player count and show the games that support it. Public for tests.</summary>
        public void Select(int n)
        {
            PlayerCount = n;
            for (int k = 0; k < segments.Count; k++)
                segments[k].SetFill(k + 1 == n ? Palette.Accent : Palette.Control);
            for (int c = grid.childCount - 1; c >= 0; c--) Destroy(grid.GetChild(c).gameObject);
            foreach (var g in GameCatalog.All)
                if (n >= g.MinPlayers && n <= g.MaxPlayers) Card(g);
        }

        void Card(GameInfo g)
        {
            var b = UI.Button(grid, null, g.Color, 30, 28, g.Id);
            var card = (RectTransform)b.transform;

            var icon = UI.Rect("Icon", card);
            icon.anchorMin = new Vector2(0.5f, 1);
            icon.anchorMax = new Vector2(0.5f, 1);
            icon.sizeDelta = new Vector2(96, 96);
            icon.anchoredPosition = new Vector2(0, -78);
            if (g.TextIcon != null) UI.Text(icon, g.TextIcon, 52, Color.white, true, "IconText");
            else UI.Shape(icon, g.PaintIcon, "IconShape");

            var title = UI.Text(card, g.Title, 34, Color.white, true, "Title");
            title.rectTransform.anchoredPosition = new Vector2(0, -12);
            var sub = UI.Text(card, g.Subtitle, 22, new Color(1, 1, 1, 0.9f), false, "Subtitle");
            sub.textWrappingMode = TextWrappingModes.Normal;
            sub.rectTransform.Stretch(14, 18, 14, 200);
            sub.alignment = TextAlignmentOptions.Top;

            b.onClick.AddListener(() => PlayRequested?.Invoke(g, PlayerCount));
        }
    }
}
