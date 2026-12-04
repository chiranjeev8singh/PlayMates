using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Whack-a-Mole for 1–4 players.
    ///
    /// Every board gets the *same* pop-up sequence, so in multiplayer the fastest hands win,
    /// not the luckiest board.  mole +1 · golden mole (crown) +3, quick! · bomb −2.
    /// 3-2-1 countdown, then 30 seconds that speed up as time runs out.
    /// </summary>
    public class WhackAMoleGame : MiniGame
    {
        const float TickLength = 0.1f;
        const int CountdownTicks = 30;   // 3s
        const int PlayTicks = 300;       // 30s
        const float HeaderHeight = 64f;

        public int[] Scores { get; private set; }
        public HoleView[][] Boards { get; private set; }   // [player][hole]
        public int Countdown = CountdownTicks;
        public int TicksLeft = PlayTicks;

        TextMeshProUGUI[] timerLabels, scoreLabels, countdownLabels;
        float acc;

        public static int Points(Icons.Critter k) => k switch
        {
            Icons.Critter.Golden => 3,
            Icons.Critter.Bomb => -2,
            _ => 1,
        };

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Scores == null)
            {
                Scores = new int[PlayerCount];
                Boards = new HoleView[PlayerCount][];
                timerLabels = new TextMeshProUGUI[PlayerCount];
                scoreLabels = new TextMeshProUGUI[PlayerCount];
                countdownLabels = new TextMeshProUGUI[PlayerCount];
            }

            // Header: name · timer · score. Kept clear of the close button in single-player.
            var header = UI.Rect("Header", zone).TopStrip(HeaderHeight, PlayerCount == 1 ? 72 : 16, 16);
            var nameL = UI.Text(header, PlayerStyle.Name(i), 28, Color.white, true, "Name");
            nameL.alignment = TextAlignmentOptions.Left;
            timerLabels[i] = UI.Text(header, "", 28, Color.white, false, "Timer");
            scoreLabels[i] = UI.Text(header, "0", 40, Color.white, true, "Score");
            scoreLabels[i].alignment = TextAlignmentOptions.Right;

            // Square board centred below the header.
            var area = UI.Rect("BoardArea", zone).Stretch(12, 12, 12, HeaderHeight + 4);
            var boardRT = UI.Rect("Board", area);
            var fitter = boardRT.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            fitter.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1;
            var board = UI.Box(boardRT, new Color(0.32f, 0.64f, 0.26f), 22, "Grass");
            board.BottomEdge = 10;
            board.EdgeColor = new Color(0.2f, 0.45f, 0.17f);

            var inner = UI.Rect("Holes", boardRT).Stretch(9, 15, 9, 9);
            var holes = new HoleView[9];
            for (int h = 0; h < 9; h++)
            {
                int col = h % 3, row = h / 3;   // row 0 = top
                holes[h] = HoleView.Create(inner);
                ((RectTransform)holes[h].transform).Anchor(
                    new Vector2(col / 3f, (2 - row) / 3f), new Vector2((col + 1) / 3f, (3 - row) / 3f), 3);
            }
            Boards[i] = holes;

            countdownLabels[i] = UI.Text(zone, "", 150, Color.white, true, "Countdown").Outlined(0.3f);
        }

        protected override void OnStart() => RefreshLabels();

        void RefreshLabels()
        {
            int secs = Mathf.CeilToInt(TicksLeft / 10f);
            bool hurry = Countdown == 0 && secs <= 5;
            string cd = Countdown > 0 ? Mathf.CeilToInt(Countdown / 10f).ToString() : "";
            for (int i = 0; i < PlayerCount; i++)
            {
                timerLabels[i].text = $"{secs}s";
                timerLabels[i].color = hurry ? Palette.Bad : Color.white;
                scoreLabels[i].text = Scores[i].ToString();
                countdownLabels[i].text = cd;
            }
        }

        protected override void Tick(float dt)
        {
            acc += dt;
            while (acc >= TickLength && !Done)
            {
                acc -= TickLength;
                Step();
            }
        }

        /// <summary>One 0.1s game tick. Public so tests can drive the game deterministically.</summary>
        public void Step()
        {
            if (Countdown > 0)
            {
                Countdown--;
                RefreshLabels();
                return;
            }

            TicksLeft--;
            float progress = 1f - (float)TicksLeft / PlayTicks;   // 0 → 1

            foreach (var b in Boards)
                foreach (var hv in b)
                    if (hv.Up && --hv.Ttl <= 0) hv.Duck();
            Spawn(progress);
            RefreshLabels();

            if (TicksLeft <= 0) Finish(Scores);
        }

        /// <summary>Pops one critter into the same hole on every board, getting faster over time.</summary>
        void Spawn(float progress)
        {
            float chance = 0.12f + 0.2f * progress;        // ~1.2/s → ~3.2/s
            int maxUp = 2 + (int)(progress * 2.5f);       // 2 → 4 at once
            if (Random.value >= chance) return;
            if (Boards.Any(b => b.Count(h => h.Up) >= maxUp)) return;

            var free = new List<int>();
            for (int h = 0; h < 9; h++)
                if (Boards.All(b => !b[h].Up)) free.Add(h);
            if (free.Count == 0) return;
            int slot = free[Random.Range(0, free.Count)];

            float roll = Random.value;
            var kind = roll < 0.08f ? Icons.Critter.Golden : roll < 0.28f ? Icons.Critter.Bomb : Icons.Critter.Mole;
            int baseTtl = (int)(16 - 8 * progress);        // 1.6s → 0.8s on screen
            int ttl = kind == Icons.Critter.Golden ? baseTtl * 2 / 3 : baseTtl + Random.Range(-2, 3);

            foreach (var b in Boards) b[slot].PopUp(kind, Mathf.Max(4, ttl));
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            if (Countdown > 0) return;
            foreach (var hv in Boards[player])
                if (Contains((RectTransform)hv.transform, screenPos))
                {
                    WhackHole(player, hv);
                    return;
                }
        }

        void WhackHole(int player, HoleView hv)
        {
            if (!hv.Up || hv.Hit) return;
            int pts = Points(hv.Kind);
            Scores[player] += pts;
            hv.Whack(pts);
            scoreLabels[player].text = Scores[player].ToString();
            Haptics.Play(hv.Kind switch
            {
                Icons.Critter.Bomb => Haptics.Kind.Error,
                Icons.Critter.Golden => Haptics.Kind.Heavy,
                _ => Haptics.Kind.Medium,
            });
        }
    }
}
