using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// Small shared bits for the "spot it first" puzzle races (Odd One Out, Count It, Shadow Match):
    /// each seat's KID / PRO / BOT level, a fair shuffle, how quickly a bot answers, and the cover
    /// that lies over a zone while it is frozen or locked after a wrong tap.
    /// </summary>
    public static class PuzzleKit
    {
        /// <summary>Each seat's <see cref="SeatLevels"/> value for a game of <paramref name="players"/>.</summary>
        public static int[] Levels(int players)
        {
            var levels = new int[players];
            for (int s = 0; s < players; s++) levels[s] = SeatLevels.Get(s, players);
            return levels;
        }

        /// <summary>Shuffles a list in place (Fisher–Yates).</summary>
        public static void Shuffle<T>(IList<T> list)
        {
            for (int k = list.Count - 1; k > 0; k--)
            {
                int j = Random.Range(0, k + 1);
                (list[k], list[j]) = (list[j], list[k]);
            }
        }

        /// <summary>How long a bot takes to answer, in seconds, by the difficulty slider (a little random).
        /// <paramref name="work"/> scales it for a bigger puzzle (1 = an ordinary one).</summary>
        public static float BotDelay(int difficulty, float work = 1f)
        {
            float baseDelay = difficulty switch { 0 => 3.0f, 2 => 1.6f, _ => 2.2f };
            return baseDelay * work * Random.Range(0.75f, 1.3f);
        }

        /// <summary>How often a bot taps the wrong thing, by the difficulty slider.</summary>
        public static float BotMistakes(int difficulty) => difficulty switch { 0 => 0.3f, 2 => 0.08f, _ => 0.16f };
    }

    /// <summary>
    /// A see-through cover over part of a zone, with a pill in the middle ("FROZEN", "LOCKED 1s").
    /// Icy for a freeze, a dim tone for a lock. Starts hidden; <see cref="Show"/> pops it in.
    /// </summary>
    public class FreezeCover
    {
        public readonly RectTransform Root;
        readonly RoundedBox scrim;
        readonly ChunkyBox pill;
        readonly RectTransform pillRT;
        readonly TextMeshProUGUI label;

        /// <summary>Icy blue-white, for a frozen board.</summary>
        public static readonly Color Ice = Palette.A(Palette.Lighten(Palette.Teal, 0.72f), 0.62f);

        public bool Visible => Root.gameObject.activeSelf;

        /// <param name="over">The rect to cover (the cover stretches over it, on top of what's there).</param>
        public FreezeCover(RectTransform over, bool compact, float radius = 28)
        {
            Root = UI.Rect("Cover", over).Stretch();
            scrim = UI.Box(Root, Ice, radius, "Scrim");
            pillRT = UI.Rect("Pill", Root);
            pillRT.anchorMin = pillRT.anchorMax = new Vector2(0.5f, 0.5f);
            pillRT.sizeDelta = compact ? new Vector2(150, 50) : new Vector2(200, 64);
            pill = UI.Chunky(pillRT, Palette.Cream, compact ? 25 : 32, 0, "Box");
            label = UI.Text(pillRT, "", compact ? 26 : 34, Palette.Ink, TextLook.Plain, "Label");
            Root.gameObject.SetActive(false);
        }

        /// <summary>Show the cover with <paramref name="text"/> on its pill, tinted <paramref name="tint"/>
        /// (the icy <see cref="Ice"/> by default) and the pill's text in <paramref name="ink"/>.</summary>
        public void Show(string text, Color? tint = null, Color? ink = null)
        {
            bool was = Visible;
            Root.gameObject.SetActive(true);
            Root.SetAsLastSibling();
            scrim.SetFill(tint ?? Ice);
            label.text = text;
            label.color = ink ?? Palette.Ink;
            float w = label.GetPreferredValues(text).x + pillRT.sizeDelta.y * 0.9f;
            pillRT.sizeDelta = new Vector2(Mathf.Max(w, pillRT.sizeDelta.y * 2f), pillRT.sizeDelta.y);
            if (!was) Spring.Pop(pillRT, 6f);
        }

        /// <summary>Change the pill's words while shown (a lock's seconds counting down).</summary>
        public void SetText(string text)
        {
            if (label.text != text) label.text = text;
        }

        public void Hide()
        {
            if (Visible) Root.gameObject.SetActive(false);
        }
    }
}
