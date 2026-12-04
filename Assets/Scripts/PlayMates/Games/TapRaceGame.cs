using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>Tap as fast as you can for 10 seconds. The clock starts on the first tap.</summary>
    public class TapRaceGame : MiniGame
    {
        public int[] Taps { get; private set; }
        public int TimeLeft = 10;
        public bool Started;

        TextMeshProUGUI[] counts, subs;
        float acc;

        protected override void BuildZone(int i, RectTransform zone)
        {
            if (Taps == null)
            {
                Taps = new int[PlayerCount];
                counts = new TextMeshProUGUI[PlayerCount];
                subs = new TextMeshProUGUI[PlayerCount];
            }
            counts[i] = UI.Text(zone, "0", 140, Color.white, true, "Count");
            counts[i].rectTransform.Stretch(0, 30, 0, 0);
            subs[i] = UI.Text(zone, "Tap to start", 32, Color.white, false, "Sub");
            subs[i].rectTransform.Stretch(0, 0, 0, 0);
            subs[i].rectTransform.anchoredPosition = new Vector2(0, -90);
        }

        protected override void Tick(float dt)
        {
            if (!Started || TimeLeft <= 0) return;
            acc += dt;
            if (acc < 1f) return;
            acc -= 1f;
            TimeLeft--;
            Refresh();
            if (TimeLeft == 0) Finish(Taps);
        }

        protected override void OnTouch(int player, Vector2 screenPos)
        {
            Started = true;
            if (TimeLeft > 0) Taps[player]++;
            Refresh();
        }

        void Refresh()
        {
            for (int i = 0; i < PlayerCount; i++)
            {
                counts[i].text = Taps[i].ToString();
                subs[i].text = Started ? $"{TimeLeft}s" : "Tap to start";
            }
        }
    }
}
