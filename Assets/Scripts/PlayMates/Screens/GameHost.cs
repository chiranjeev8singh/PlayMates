using System;
using System.Collections;
using System.Linq;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Runs one game, then celebrates the results with Play Again / Home.</summary>
    public class GameHost : MonoBehaviour
    {
        public event Action Closed;
        public MiniGame Game { get; private set; }
        public GameInfo Info { get; private set; }
        public int PlayerCount { get; private set; }
        /// <summary>The results overlay, while it is showing.</summary>
        public RectTransform Results => results;

        RectTransform area, results;
        Pressable close;
        UIParticles fx;

        public int Difficulty { get; private set; } = 1;

        public static GameHost Create(RectTransform parent, GameInfo info, int players, int difficulty = 1)
        {
            var rt = UI.Rect("GameHost", parent).Stretch();
            var host = rt.gameObject.AddComponent<GameHost>();
            host.Info = info;
            host.PlayerCount = players;
            host.Difficulty = difficulty;
            host.Build(rt);
            return host;
        }

        void Build(RectTransform root)
        {
            UI.Box(root, Palette.Cream, 0, "Background");   // shows as thin white lines between zones
            area = UI.Rect("Area", root).Stretch();
            var safe = area.gameObject.AddComponent<SafeArea>();
            safe.Sides = false;

            fx = UIParticles.Create(root, "Fx");
            Fx.Layer = fx;

            // Round close button, top-left inside the safe area.
            var closeArea = UI.Rect("CloseArea", root).Stretch();
            closeArea.gameObject.AddComponent<SafeArea>();
            var crt = UI.Rect("Close", closeArea);
            if (PlayerCount == 1)
            {
                crt.anchorMin = crt.anchorMax = new Vector2(0, 1);
                crt.pivot = new Vector2(0, 1);
                crt.anchoredPosition = new Vector2(14, -14);
            }
            else
            {
                // Where the players' halves meet, so it sits in nobody's corner.
                crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                crt.anchoredPosition = Vector2.zero;
            }
            crt.sizeDelta = new Vector2(70, 72);
            close = UI.Button(crt, "", Palette.Cream, 14, 35, 4, "Button");
            UI.Shape(close.Content, Icons.Cross, "X");
            close.Clicked += () => Closed?.Invoke();

            NewRound();
        }

        void OnEnable() { if (fx != null) Fx.Layer = fx; }

        /// <summary>Start a fresh round of the same game. Public for tests.</summary>
        public void NewRound()
        {
            if (results != null) { Destroy(results.gameObject); results = null; }
            fx.Clear();
            var rt = UI.Rect(Info.Id, area).Stretch();
            Game = (MiniGame)rt.gameObject.AddComponent(Info.GameType);
            Game.Difficulty = Difficulty;
            Game.Finished += OnFinished;
            Game.Init(PlayerCount);
            close.transform.parent.gameObject.SetActive(true);
        }

        void OnFinished(int[] scores) => StartCoroutine(EndRound(scores));

        IEnumerator EndRound(int[] scores)
        {
            // "TIME'S UP!" across every zone, then the results.
            Sfx.Play(Sfx.Id.Beep, 1f, 0.8f, 0);
            Haptics.Play(Haptics.Kind.Heavy);
            var stamp = UI.Text(area, Info.Id == "reaction" ? "FINISH!" : "TIME'S UP!", 120, Palette.Gold, TextLook.Outline, "TimesUp");
            stamp.rectTransform.localEulerAngles = new Vector3(0, 0, -6);
            stamp.rectTransform.localScale = Vector3.zero;
            yield return Ease.Tween(0.35f, k => stamp.rectTransform.localScale = Vector3.one * k, Ease.OutBack);
            yield return new WaitForSecondsRealtime(0.75f);

            Destroy(Game.gameObject);
            Game = null;
            Destroy(stamp.gameObject);
            close.transform.parent.gameObject.SetActive(false);
            results = BuildResults(scores);
        }

        RectTransform BuildResults(int[] scores)
        {
            int n = scores.Length;
            int best = scores.Max();
            int winners = scores.Count(s => s == best);
            int winner = n > 1 && winners == 1 ? Array.IndexOf(scores, best) : -1;
            var app = AppRoot.Instance;
            if (winner >= 0 && app != null) app.SessionWins[winner]++;

            bool newBest = false;
            int bestEver = 0;
            if (n == 1)
            {
                string key = $"pm.best.{Info.Id}";
                bestEver = PlayerPrefs.GetInt(key, int.MinValue);
                if (scores[0] > bestEver) { newBest = bestEver != int.MinValue; bestEver = scores[0]; PlayerPrefs.SetInt(key, bestEver); }
                if (bestEver == int.MinValue) bestEver = scores[0];
            }

            var root = UI.Rect("Results", transform).Stretch();
            var heroColor = winner >= 0 ? PlayerStyle.Color(winner) : Palette.Purple;
            Backdrop.Create(root, heroColor, heroColor, "ResultsBackdrop");
            UI.Shape(root, (p, r) => GameIntro.PaintBubbles(p, r, Palette.Darken(heroColor, 0.12f)), "Bubbles");
            var safe = UI.Rect("Safe", root).Stretch();
            safe.gameObject.AddComponent<SafeArea>();
            var content = UI.Rect("Content", safe).Stretch(30, 30, 30, 150);   // sits nearer the middle

            // Hero: winner's face (or trophy) bouncing over the banner.
            var hero = UI.Rect("Hero", content);
            hero.anchorMin = hero.anchorMax = new Vector2(0.5f, 1f);
            hero.sizeDelta = new Vector2(230, 230);
            hero.anchoredPosition = new Vector2(0, -150);
            if (winner >= 0)
            {
                var face = UI.Rect("Face", hero).Stretch();
                UI.Shape(face, (p, r) =>
                {
                    // White disc so a face in the winner's colour stands out on their background.
                    p.Circle(r.center, Mathf.Min(r.width, r.height) * 0.5f, Palette.Cream);
                    Icons.Face(p, new Rect(r.x + r.width * 0.08f, r.y + r.height * 0.08f, r.width * 0.84f, r.height * 0.84f), heroColor, Icons.Mood.Cool);
                }, "WinnerFace");
                var crown = UI.Rect("Crown", hero);
                crown.anchorMin = crown.anchorMax = new Vector2(0.5f, 1f);
                crown.sizeDelta = new Vector2(150, 110);
                crown.anchoredPosition = new Vector2(0, 6);
                crown.localEulerAngles = new Vector3(0, 0, 10);
                UI.Shape(crown, (p, r) => Icons.Crown(p, new Vector2(r.center.x, r.yMin + 8), r.width * 0.8f, 5f), "Icon");
            }
            else UI.Shape(hero, Icons.Trophy, "Trophy");
            Bob.On(hero, 10f, 1.4f, 0f, 4f);

            string bannerText = n == 1 ? (newBest ? "NEW BEST!" : "NICE ONE!")
                              : winner >= 0 ? $"{PlayerStyle.Name(winner)} WINS!" : "IT'S A TIE!";
            var banner = UI.Text(content, bannerText, 104, winner >= 0 ? Palette.Cream : Palette.Gold, TextLook.Outline, "Banner");
            var brt = banner.rectTransform;
            brt.anchorMin = new Vector2(0, 1);
            brt.anchorMax = new Vector2(1, 1);
            brt.sizeDelta = new Vector2(0, 130);
            brt.anchoredPosition = new Vector2(0, -340);
            brt.localEulerAngles = new Vector3(0, 0, -4);
            banner.enableAutoSizing = true;
            banner.fontSizeMin = 60;
            banner.fontSizeMax = 104;

            // Score panel.
            var panelRT = UI.Rect("Panel", content);
            panelRT.anchorMin = new Vector2(0, 1);
            panelRT.anchorMax = new Vector2(1, 1);
            panelRT.pivot = new Vector2(0.5f, 1);
            float rowH = 100;
            float panelH = n == 1 ? 250 : n * rowH + 56;
            panelRT.sizeDelta = new Vector2(0, panelH);
            panelRT.anchoredPosition = new Vector2(0, -430);
            UI.Chunky(panelRT, Palette.Cream, 40, 14, "Box");
            var rows = UI.Rect("Rows", panelRT).Stretch(24, 30, 24, 18);

            var countUps = new (TextMeshProUGUI label, int value)[n];
            if (n == 1)
            {
                var big = UI.Text(rows, "0", 150, heroColor, TextLook.Outline, "Score");
                big.rectTransform.Stretch(0, 60, 0, 0);
                countUps[0] = (big, scores[0]);
                var bestL = UI.Text(rows, $"Best: {bestEver}", 40, Palette.Ink, TextLook.Plain, "Best");
                bestL.rectTransform.TopStrip(60);
                bestL.rectTransform.anchorMin = bestL.rectTransform.anchorMax = new Vector2(0.5f, 0);
                bestL.rectTransform.pivot = new Vector2(0.5f, 0);
                bestL.rectTransform.sizeDelta = new Vector2(400, 60);
                bestL.rectTransform.anchoredPosition = Vector2.zero;
            }
            else
            {
                var order = Enumerable.Range(0, n).OrderByDescending(i => scores[i]).ToArray();
                int rank = 0;
                for (int pos = 0; pos < n; pos++)
                {
                    int i = order[pos];
                    if (pos > 0 && scores[i] < scores[order[pos - 1]]) rank = pos;
                    var row = UI.Rect($"Row{pos}", rows);
                    row.anchorMin = new Vector2(0, 1);
                    row.anchorMax = new Vector2(1, 1);
                    row.pivot = new Vector2(0.5f, 1);
                    row.sizeDelta = new Vector2(0, rowH - 8);
                    row.anchoredPosition = new Vector2(0, -pos * rowH);

                    var medalRT = UI.Rect("Medal", row);
                    medalRT.anchorMin = medalRT.anchorMax = new Vector2(0, 0.5f);
                    medalRT.sizeDelta = new Vector2(70, 70);
                    medalRT.anchoredPosition = new Vector2(35, 0);
                    int rk = rank;
                    UI.Shape(medalRT, (p, r) => Icons.Medal(p, r, rk), "Icon");
                    UI.Text(medalRT, (rank + 1).ToString(), 38, Palette.Ink, TextLook.Plain, "Rank");

                    var faceRT = UI.Rect("Face", row);
                    faceRT.anchorMin = faceRT.anchorMax = new Vector2(0, 0.5f);
                    faceRT.sizeDelta = new Vector2(80, 80);
                    faceRT.anchoredPosition = new Vector2(125, 0);
                    int pi = i;
                    var mood = rank == 0 ? Icons.Mood.Happy : Icons.Mood.Sad;
                    UI.Shape(faceRT, (p, r) => Icons.Face(p, r, PlayerStyle.Color(pi), mood), "Avatar");

                    var name = UI.Text(row, PlayerStyle.Name(i), 46, PlayerStyle.Color(i), TextLook.Outline, "Name");
                    name.alignment = TextAlignmentOptions.Left;
                    name.rectTransform.Stretch(180, 0, 0, 0);

                    int wins = app != null ? app.SessionWins[i] : 0;
                    if (wins > 0)
                    {
                        var winsL = UI.Text(row, $"{wins} win{(wins == 1 ? "" : "s")}", 26, Palette.Muted, TextLook.Plain, "Wins");
                        winsL.alignment = TextAlignmentOptions.Left;
                        winsL.rectTransform.Stretch(268, 0, 0, 0);
                    }

                    var score = UI.Text(row, "0", 58, PlayerStyle.Color(i), TextLook.Outline, "Score");
                    score.alignment = TextAlignmentOptions.Right;
                    score.rectTransform.Stretch(0, 0, 8, 0);
                    countUps[pos] = (score, scores[i]);
                }
            }

            // Buttons.
            var buttons = UI.Rect("Buttons", content);
            buttons.anchorMin = new Vector2(0, 1);
            buttons.anchorMax = new Vector2(1, 1);
            buttons.pivot = new Vector2(0.5f, 1);
            buttons.sizeDelta = new Vector2(0, 120);
            buttons.anchoredPosition = new Vector2(0, -430 - panelH - 36);
            var again = UI.Button(buttons, "Play Again", Palette.Good, 44, 34, 14, "PlayAgain");
            ((RectTransform)again.transform).Anchor(new Vector2(0, 0), new Vector2(0.58f, 1));
            ((RectTransform)again.transform).offsetMax = new Vector2(-10, 0);
            again.Clicked += () => AppRoot.Instance.Go(NewRound);
            var home = UI.Button(buttons, "Home", Palette.SkyBottom, 44, 34, 14, "Home");
            ((RectTransform)home.transform).Anchor(new Vector2(0.58f, 0), new Vector2(1, 1));
            ((RectTransform)home.transform).offsetMin = new Vector2(10, 0);
            home.Clicked += () => Closed?.Invoke();

            fx.transform.SetAsLastSibling();
            StartCoroutine(Celebrate(root, hero, brt, panelRT, buttons, countUps, winner >= 0 || newBest || n == 1));
            return root;
        }

        IEnumerator Celebrate(RectTransform root, RectTransform hero, RectTransform banner, RectTransform panel,
            RectTransform buttons, (TextMeshProUGUI label, int value)[] countUps, bool party)
        {
            // Flash → sting → banner → payoff (scores count up) → hold.
            Fx.Flash(this, root, Palette.A(Palette.Gold, 0.6f), 0.15f);
            Sfx.Play(Sfx.Id.Win, 1f, 1f, 0);
            Haptics.Play(Haptics.Kind.Heavy);
            foreach (var t in new Transform[] { hero, banner, panel, buttons }) t.localScale = Vector3.zero;

            yield return Ease.Tween(0.4f, k => hero.localScale = Vector3.one * k, Ease.OutBack);
            if (party) fx.Confetti(110);
            fx.Burst(hero.position, 30, Palette.Confetti, UIParticles.Kind.Star, 900, 26, 0.9f, 1200);
            yield return Ease.Tween(0.35f, k => banner.localScale = Vector3.one * k, Ease.OutBack);
            yield return Ease.Tween(0.3f, k => panel.localScale = Vector3.one * k, Ease.OutBack);

            // Count the scores up.
            int maxAbs = Mathf.Max(1, countUps.Max(c => Mathf.Abs(c.value)));
            float dur = Mathf.Clamp(maxAbs * 0.04f, 0.4f, 1.1f);
            int lastShown = 0;
            yield return Ease.Tween(dur, k =>
            {
                foreach (var (label, value) in countUps)
                    if (label != null) label.text = Mathf.RoundToInt(value * k).ToString();
                int shown = Mathf.RoundToInt(maxAbs * k);
                if (shown != lastShown) { lastShown = shown; Sfx.Play(Sfx.Id.Tick, 0.5f, 1f + k * 0.6f, 0); }
            }, Ease.OutCubic);
            foreach (var (label, _) in countUps) if (label != null) Spring.Pop(label.transform, 5f);

            yield return Ease.Tween(0.3f, k => buttons.localScale = Vector3.one * k, Ease.OutBack);
        }
    }
}
