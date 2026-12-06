using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Each player gets their own sums: correct +1, wrong −1. 20 seconds.
    /// Answer tiles are plain hit areas (not uGUI buttons) so every player can answer at once.</summary>
    public class QuickMathGame : MiniGame
    {
        public struct Question { public string Text; public int Answer; public int[] Options; }

        public int[] Scores { get; private set; }
        protected override int[] HudScores => Scores;
        public Question[] Questions { get; private set; }
        public ChunkyBox[][] Options { get; private set; }   // [player][0..2]
        public int TimeLeft = 20;

        static readonly Color[] TileColors = { Palette.Pink, Palette.Teal, Palette.Orange };

        ZoneHeader[] headers;
        TextMeshProUGUI[] questionLabels;
        ChunkyBox[] cards;
        TextMeshProUGUI[][] optionLabels;
        float acc;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                Scores = new int[PlayerCount];
                Questions = new Question[PlayerCount];
                Options = new ChunkyBox[PlayerCount][];
                optionLabels = new TextMeshProUGUI[PlayerCount][];
                Huds = headers = new ZoneHeader[PlayerCount];
                questionLabels = new TextMeshProUGUI[PlayerCount];
                cards = new ChunkyBox[PlayerCount];
            }
            Questions[i] = Make();
            headers[i] = new ZoneHeader(zone, i, Compact, true, 0);
            float headerH = ZoneHeader.Height(Compact);

            var body = UI.Rect("Body", zone).Stretch(16, headerH + 8, 16, PlayerCount == 1 ? 100 : 44);

            // Question card (top ~55%).
            var cardRT = UI.Rect("Card", body);
            cardRT.anchorMin = new Vector2(0.04f, 0.42f);
            cardRT.anchorMax = new Vector2(0.96f, 0.98f);
            cardRT.offsetMin = cardRT.offsetMax = Vector2.zero;
            cards[i] = UI.Chunky(cardRT, Palette.Cream, 34, 12, "Box");
            questionLabels[i] = UI.Text(cardRT, "", Compact ? 64 : 96, Palette.Ink, TextLook.Plain, "Question");
            questionLabels[i].rectTransform.Stretch(10, 16, 10, 4);
            questionLabels[i].enableAutoSizing = true;
            questionLabels[i].fontSizeMin = 30;
            questionLabels[i].fontSizeMax = Compact ? 64 : 96;

            // Three answer tiles (bottom).
            var row = UI.Rect("Options", body);
            row.anchorMin = new Vector2(0, 0);
            row.anchorMax = new Vector2(1, 0.36f);
            row.offsetMin = row.offsetMax = Vector2.zero;
            Options[i] = new ChunkyBox[3];
            optionLabels[i] = new TextMeshProUGUI[3];
            for (int k = 0; k < 3; k++)
            {
                var cell = UI.Rect($"Option{k}", row).Anchor(new Vector2(k / 3f, 0), new Vector2((k + 1) / 3f, 1), 7);
                Options[i][k] = UI.Chunky(cell, TileColors[k], 28, 12, "Box");
                optionLabels[i][k] = UI.Text(cell, "", Compact ? 44 : 62, Palette.Cream, TextLook.Outline, "Label");
                optionLabels[i][k].rectTransform.Stretch(0, 12, 0, 0);
            }
            Refresh(i);
        }

        protected override void Tick(float dt)
        {
            if (TimeLeft <= 0) return;
            acc += dt;
            if (acc < 1f) return;
            acc -= 1f;
            TimeLeft--;
            if (TimeLeft <= 5 && TimeLeft > 0) Sfx.Play(Sfx.Id.Tick, 1f, 1.2f, 0);
            for (int i = 0; i < PlayerCount; i++) Refresh(i);
            if (TimeLeft == 0) Finish(Scores);
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (TimeLeft <= 0) return;
            for (int k = 0; k < 3; k++)
                if (Contains(Options[player][k].rectTransform, screenPos))
                {
                    Answer(player, k);
                    return;
                }
        }

        /// <summary>Answer option <paramref name="k"/> for <paramref name="player"/>. Public for tests.</summary>
        public void Answer(int player, int k)
        {
            var q = Questions[player];
            bool correct = q.Options[k] == q.Answer;
            Scores[player] += correct ? 1 : -1;
            var box = Options[player][k];
            StartCoroutine(PressTile(box, correct ? Palette.Good : Palette.Bad, TileColors[k]));
            if (correct)
            {
                Sfx.Play(Sfx.Id.Correct);
                Haptics.Play(Haptics.Kind.Medium);
                Burst(player, box.rectTransform, 10, new[] { Palette.Good, Palette.Cream, Palette.Gold }, UIParticles.Kind.Star, 600, 22, 0.5f);
                Fx.FloatText(this, Zones[player], (Vector2)Zones[player].InverseTransformPoint(cards[player].rectTransform.position), "+1", Palette.Good, Compact ? 54 : 72);
                Spring.Pop(cards[player].transform, 3f);
            }
            else
            {
                Sfx.Play(Sfx.Id.Wrong);
                Haptics.Play(Haptics.Kind.Error);
                Shake(player, 14f);
                Fx.FloatText(this, Zones[player], (Vector2)Zones[player].InverseTransformPoint(cards[player].rectTransform.position), "-1", Palette.Bad, Compact ? 54 : 72);
            }
            Questions[player] = Make();
            Refresh(player);
            Spring.Squash(questionLabels[player].transform, 5f);
        }

        IEnumerator PressTile(ChunkyBox box, Color flash, Color normal)
        {
            box.SetFill(flash);
            box.SetPress(1);
            yield return Ease.Tween(0.28f, k => { if (box) box.SetPress(1 - k); }, Ease.OutCubic, unscaled: false);
            if (box) box.SetFill(normal);
        }

        void Refresh(int i)
        {
            var q = Questions[i];
            headers[i].SetTimer(TimeLeft.ToString(), Begun && TimeLeft <= 5);
            headers[i].SetScore(Scores[i]);
            questionLabels[i].text = q.Text + " = ?";
            for (int k = 0; k < 3; k++) optionLabels[i][k].text = q.Options[k].ToString();
        }

        /// <summary>A new sum for the difficulty slider: Easy is small additions, Normal mixes additions and
        /// times tables up to 12, Hard adds two-digit numbers and bigger times tables.</summary>
        Question Make()
        {
            int a, b;
            bool add;
            switch (Difficulty)
            {
                case 0: add = true; a = Random.Range(1, 11); b = Random.Range(1, 11); break;
                case 2:
                    add = Random.value < 0.5f;
                    if (add) { a = Random.Range(12, 60); b = Random.Range(12, 40); }
                    else { a = Random.Range(4, 16); b = Random.Range(6, 13); }
                    break;
                default: add = Random.value < 0.5f; a = Random.Range(2, 13); b = Random.Range(2, 13); break;
            }
            int ans = add ? a + b : a * b;
            var opts = new HashSet<int> { ans };
            while (opts.Count < 3) opts.Add(Mathf.Max(0, ans + Random.Range(-5, 6)));
            return new Question
            {
                Text = add ? $"{a} + {b}" : $"{a} × {b}",
                Answer = ans,
                Options = opts.OrderBy(_ => Random.value).ToArray(),
            };
        }
    }
}
