using TMPro;
using UnityEngine;

namespace PlayMates
{
    /// <summary>
    /// A chunky pill that springs up in a player's zone with one short word ("CONNECTED!", "OUT",
    /// "YOUR TURN"), and a soft scrim that dims a zone that is sitting out. Used by the puzzle games.
    /// The pill sizes itself to its text and starts hidden.
    /// </summary>
    public class ZoneBanner
    {
        public readonly RectTransform Root;
        readonly TextMeshProUGUI text;
        readonly ChunkyBox box;
        readonly float pad;
        bool shown;

        /// <param name="anchor">Where in the zone the pill's centre sits (fractions of the zone).</param>
        /// <param name="offset">Nudge from that anchor, in canvas units.</param>
        public ZoneBanner(RectTransform zone, bool compact, Vector2 anchor, Vector2 offset, float tilt = 0f, string name = "Banner")
        {
            float h = compact ? 52 : 68;
            Root = UI.Rect(name, zone);
            Root.anchorMin = Root.anchorMax = anchor;
            Root.sizeDelta = new Vector2(h * 3, h);
            Root.anchoredPosition = offset;
            Root.localEulerAngles = new Vector3(0, 0, tilt);
            box = UI.Chunky(Root, Palette.Cream, h * 0.5f, 6, "Pill");
            text = UI.Text(Root, "", compact ? 30 : 40, Palette.Ink, TextLook.Plain, "Text");
            text.rectTransform.Stretch(0, 4, 0, 0);
            pad = compact ? 40 : 56;
            Root.localScale = Vector3.zero;
        }

        public bool Shown => shown;

        /// <summary>Pop the pill up with <paramref name="word"/> in <paramref name="ink"/> on <paramref name="fill"/>.</summary>
        public void Show(string word, Color fill, Color ink, float pop = 7f)
        {
            text.text = word;
            text.color = ink;
            box.SetFill(fill);
            float w = text.GetPreferredValues(word).x + pad;
            Root.sizeDelta = new Vector2(Mathf.Max(w, Root.sizeDelta.y * 1.6f), Root.sizeDelta.y);
            Root.SetAsLastSibling();
            shown = true;
            Spring.On(Root).SetRest(Vector3.one);
            Spring.Pop(Root, pop);
        }

        public void Hide()
        {
            if (!shown) return;
            shown = false;
            Spring.On(Root).SetRest(Vector3.zero);
            Root.localScale = Vector3.zero;
        }

        /// <summary>A soft shade over the whole zone (out to the screen edge), hidden until switched on.</summary>
        public static RoundedBox Scrim(MiniGame game, RectTransform zone, int player, float alpha = 0.4f)
        {
            var scrim = UI.Box(zone, Palette.A(Palette.Shade, alpha), 0, "Dim");
            game.FullBleed(scrim.rectTransform, player);
            scrim.gameObject.SetActive(false);
            return scrim;
        }
    }
}
