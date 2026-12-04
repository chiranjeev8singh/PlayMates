using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>Runs one game, then shows results with Play Again / Home.</summary>
    public class GameHost : MonoBehaviour
    {
        public event Action Closed;
        public MiniGame Game { get; private set; }
        public GameInfo Info { get; private set; }
        public int PlayerCount { get; private set; }

        RectTransform area, results;
        Button close;

        public static GameHost Create(RectTransform canvas, GameInfo info, int players)
        {
            var rt = UI.Rect("GameHost", canvas).Stretch();
            var host = rt.gameObject.AddComponent<GameHost>();
            host.Info = info;
            host.PlayerCount = players;
            host.Build(rt);
            return host;
        }

        void Build(RectTransform root)
        {
            UI.Box(root, Color.black, 0, "Background");
            area = UI.Rect("Area", root).Stretch();
            var safe = area.gameObject.AddComponent<SafeArea>();
            safe.Sides = false;

            // Close button, top-left inside the safe area.
            var closeArea = UI.Rect("CloseArea", root).Stretch();
            closeArea.gameObject.AddComponent<SafeArea>();
            close = UI.Button(closeArea, "", new Color(0, 0, 0, 0), 0, 40, "Close");
            var crt = (RectTransform)close.transform;
            crt.anchorMin = crt.anchorMax = new Vector2(0, 1);
            crt.pivot = new Vector2(0, 1);
            crt.sizeDelta = new Vector2(64, 64);
            crt.anchoredPosition = new Vector2(6, -4);
            UI.Shape(crt, (p, r) =>
            {
                var c = r.center; float d = r.height * 0.2f; var col = new Color(1, 1, 1, 0.85f);
                p.Line(c + new Vector2(-d, d), c + new Vector2(d, -d), 4, col);
                p.Line(c + new Vector2(-d, -d), c + new Vector2(d, d), 4, col);
            }, "X");
            close.onClick.AddListener(() => Closed?.Invoke());

            NewRound();
        }

        /// <summary>Start a fresh round of the same game. Public for tests.</summary>
        public void NewRound()
        {
            if (results != null) { Destroy(results.gameObject); results = null; }
            var rt = UI.Rect(Info.Id, area).Stretch();
            Game = (MiniGame)rt.gameObject.AddComponent(Info.GameType);
            Game.Finished += OnFinished;
            Game.Init(PlayerCount);
            close.gameObject.SetActive(true);
        }

        void OnFinished(int[] scores)
        {
            Destroy(Game.gameObject);
            Game = null;
            close.gameObject.SetActive(false);
            results = BuildResults(scores);
        }

        RectTransform BuildResults(int[] scores)
        {
            var root = UI.Rect("Results", transform).Stretch();
            var panel = UI.Rect("Panel", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(540, 0);
            var col = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            col.spacing = 26;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true;
            col.childForceExpandHeight = false;
            var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            UI.Text(panel, scores.Length == 1 ? "Score" : "Results", 64, Color.white, true, "Title").Layout(prefHeight: 80);

            int best = int.MinValue;
            foreach (var s in scores) best = Mathf.Max(best, s);
            for (int i = 0; i < scores.Length; i++)
            {
                var row = UI.Rect($"Row{i}", panel);
                row.Layout(prefHeight: 50);
                var dot = UI.Rect("Dot", row);
                dot.anchorMin = dot.anchorMax = new Vector2(0, 0.5f);
                dot.sizeDelta = new Vector2(38, 38);
                dot.anchoredPosition = new Vector2(19, 0);
                UI.Box(dot, PlayerStyle.Color(i), 19, "Circle");
                var name = UI.Text(row, PlayerStyle.Name(i), 40, Color.white, false, "Name");
                name.alignment = TextAlignmentOptions.Left;
                name.rectTransform.Stretch(58, 0, 0, 0);
                var score = UI.Text(row, scores[i].ToString(), 40, Color.white, true, "Score");
                score.alignment = TextAlignmentOptions.Right;
                score.rectTransform.Stretch(0, 0, 70, 0);
                if (scores.Length > 1 && scores[i] == best)
                {
                    var trophy = UI.Rect("Trophy", row);
                    trophy.anchorMin = trophy.anchorMax = new Vector2(1, 0.5f);
                    trophy.sizeDelta = new Vector2(48, 48);
                    trophy.anchoredPosition = new Vector2(-24, 0);
                    UI.Shape(trophy, Icons.Trophy, "Icon");
                }
            }

            var buttons = UI.Rect("Buttons", panel);
            buttons.Layout(prefHeight: 84);
            var again = UI.Button(buttons, "Play Again", Palette.Accent, 20, 30, "PlayAgain");
            ((RectTransform)again.transform).Anchor(new Vector2(0, 0), new Vector2(0.55f, 1));
            ((RectTransform)again.transform).offsetMax = new Vector2(-10, 0);
            again.onClick.AddListener(NewRound);
            var home = UI.Button(buttons, "Home", Palette.Secondary, 20, 30, "Home");
            ((RectTransform)home.transform).Anchor(new Vector2(0.55f, 0), new Vector2(1, 1));
            ((RectTransform)home.transform).offsetMin = new Vector2(10, 0);
            home.onClick.AddListener(() => Closed?.Invoke());
            return root;
        }
    }
}
