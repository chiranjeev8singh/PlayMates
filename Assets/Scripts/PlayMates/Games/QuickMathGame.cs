using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Each player gets their own sums: correct +1, wrong −1. 20 seconds.
    /// Answer "buttons" are plain hit areas (not uGUI Buttons) so every player can answer at once.</summary>
    public class QuickMathGame : MiniGame
    {
        public struct Question { public string Text; public int Answer; public int[] Options; }

        public int[] Scores { get; private set; }
        public Question[] Questions { get; private set; }
        public RoundedBox[][] Options { get; private set; }   // [player][0..2]
        public int TimeLeft = 20;

        TextMeshProUGUI[] headers, questionLabels;
        TextMeshProUGUI[][] optionLabels;
        float acc;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                Scores = new int[PlayerCount];
                Questions = new Question[PlayerCount];
                Options = new RoundedBox[PlayerCount][];
                optionLabels = new TextMeshProUGUI[PlayerCount][];
                headers = new TextMeshProUGUI[PlayerCount];
                questionLabels = new TextMeshProUGUI[PlayerCount];
            }
            Questions[i] = Make();

            headers[i] = UI.Text(zone, "", 26, Color.white, false, "Header");
            headers[i].rectTransform.anchoredPosition = new Vector2(0, 130);
            questionLabels[i] = UI.Text(zone, "", 64, Color.white, true, "Question");
            questionLabels[i].rectTransform.anchoredPosition = new Vector2(0, 50);

            var row = UI.Rect("Options", zone);
            row.anchorMin = new Vector2(0, 0.5f);
            row.anchorMax = new Vector2(1, 0.5f);
            row.offsetMin = new Vector2(16, -120);
            row.offsetMax = new Vector2(-16, -30);
            Options[i] = new RoundedBox[3];
            optionLabels[i] = new TextMeshProUGUI[3];
            for (int k = 0; k < 3; k++)
            {
                var cell = UI.Rect($"Option{k}", row).Anchor(new Vector2(k / 3f, 0), new Vector2((k + 1) / 3f, 1), 6);
                Options[i][k] = UI.Box(cell, new Color(1, 1, 1, 0.22f), 18, "Box");
                optionLabels[i][k] = UI.Text(cell, "", 36, Color.white, true, "Label");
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

        void Answer(int player, int k)
        {
            var q = Questions[player];
            bool correct = q.Options[k] == q.Answer;
            Scores[player] += correct ? 1 : -1;
            var box = Options[player][k];
            box.CrossFadeColor(correct ? new Color(0.6f, 1.6f, 0.6f) : new Color(1.6f, 0.5f, 0.5f), 0f, true, true);
            box.CrossFadeColor(Color.white, 0.25f, true, true);
            Questions[player] = Make();
            Refresh(player);
        }

        void Refresh(int i)
        {
            var q = Questions[i];
            headers[i].text = $"{TimeLeft}s · {Scores[i]}";
            questionLabels[i].text = q.Text;
            for (int k = 0; k < 3; k++) optionLabels[i][k].text = q.Options[k].ToString();
        }

        static Question Make()
        {
            int a = Random.Range(2, 13), b = Random.Range(2, 13);
            bool add = Random.value < 0.5f;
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
