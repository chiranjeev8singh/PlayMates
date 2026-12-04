using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Wait for green, then tap. First tap wins the round (+1); tapping early is a
    /// false start (−1). Three rounds.</summary>
    public class ReactionGame : MiniGame
    {
        const int Rounds = 3;
        public enum Phase { Waiting, Go, RoundOver }

        public Phase State { get; private set; }
        public int Round { get; private set; } = 1;
        public int[] Scores { get; private set; }
        int winner = -1;
        float timer;   // counts down to Go (Waiting) or to the next round (RoundOver)

        RoundedBox[] flashes;
        TextMeshProUGUI[] roundLabels, mainLabels, scoreLabels;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                Scores = new int[PlayerCount];
                flashes = new RoundedBox[PlayerCount];
                roundLabels = new TextMeshProUGUI[PlayerCount];
                mainLabels = new TextMeshProUGUI[PlayerCount];
                scoreLabels = new TextMeshProUGUI[PlayerCount];
            }
            flashes[i] = UI.Box(zone, Palette.Go, 0, "Flash");
            flashes[i].enabled = false;
            roundLabels[i] = UI.Text(zone, "", 24, Color.white, false, "Round");
            roundLabels[i].rectTransform.anchoredPosition = new Vector2(0, 70);
            mainLabels[i] = UI.Text(zone, "", 60, Color.white, true, "Main");
            scoreLabels[i] = UI.Text(zone, "", 32, Color.white, true, "Score");
            scoreLabels[i].rectTransform.anchoredPosition = new Vector2(0, -70);
        }

        protected override void OnStart() => StartRound();

        void StartRound()
        {
            State = Phase.Waiting;
            winner = -1;
            timer = Random.Range(1.5f, 4f);
            Refresh();
        }

        protected override void Tick(float dt)
        {
            if (State == Phase.Go) return;
            timer -= dt;
            if (timer > 0) return;
            if (State == Phase.Waiting)
            {
                State = Phase.Go;
                Refresh();
            }
            else if (Round >= Rounds)
            {
                Finish(Scores);
            }
            else
            {
                Round++;
                StartRound();
            }
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            switch (State)
            {
                case Phase.Waiting:
                    Scores[player]--;   // false start
                    break;
                case Phase.Go:
                    Scores[player]++;
                    winner = player;
                    State = Phase.RoundOver;
                    timer = 1f;
                    break;
                default:
                    return;
            }
            Refresh();
        }

        void Refresh()
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                flashes[i].enabled = State == Phase.Go;
                roundLabels[i].text = $"Round {Round}/{Rounds}";
                scoreLabels[i].text = $"Score {Scores[i]}";
                mainLabels[i].text = State switch
                {
                    Phase.Waiting => "Wait…",
                    Phase.Go => "TAP!",
                    _ => winner == i ? "You won!" : "Too slow",
                };
            }
        }
    }
}
