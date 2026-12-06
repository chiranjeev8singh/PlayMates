using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// The Huddle Up app icon, drawn with the game's own painter: four players' fingers, one from
    /// each corner, racing for one big red button. <see cref="Show"/> puts it over the whole screen
    /// so the Editor can capture it at 1024×1024 (Assets/Branding/AppIcon.png).
    /// </summary>
    public static class BrandArt
    {
        static GameObject overlay;

        static readonly Color InkTone = Palette.Hex(0x353E70);
        static readonly Color[] Skin = { Palette.Hex(0xF6D2B4), Palette.Hex(0xC98C5E), Palette.Hex(0x8E5B3D), Palette.Hex(0xE8B48C) };

        /// <summary>Show the icon over everything, or remove it with show = false.</summary>
        public static void Show(bool show = true)
        {
            if (overlay != null) Object.Destroy(overlay);
            if (!show) return;
            overlay = new GameObject("BrandArt", typeof(RectTransform));
            var canvas = overlay.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;
            UI.Shape(overlay.transform, Icon, "Icon").rectTransform.Stretch();
        }

        /// <summary>Full bleed square; iOS rounds the corners.</summary>
        public static void Icon(Painter p, Rect r)
        {
            float u = r.width;
            var c = r.center;
            p.Rect(r, Palette.Ink);
            p.Circle(c, u * 0.36f, InkTone);
            p.Circle(c, u * 0.25f, Palette.Darken(Palette.Bad, 0.3f));
            p.Circle(c + new Vector2(0, u * 0.012f), u * 0.215f, Palette.Bad);
            p.Ellipse(c + new Vector2(-u * 0.07f, u * 0.08f), u * 0.07f, u * 0.035f, new Color(1, 1, 1, 0.45f));
            Vector2[] dirs = { new(-1, 1), new(1, 1), new(-1, -1), new(1, -1) };
            for (int k = 0; k < 4; k++)
            {
                var d = dirs[k].normalized;
                var tip = c + d * u * 0.19f;
                var knuckle = c + d * u * 0.42f;
                var cuff = c + d * u * 0.48f;
                Capsule(p, knuckle, tip, u * 0.11f, Skin[k]);
                p.Circle(tip + d * u * 0.012f, u * 0.03f, Palette.Lighten(Skin[k], 0.45f));   // nail
                Capsule(p, cuff, c + d * u * 0.95f, u * 0.19f, PlayerStyle.Color(k));          // sleeve
            }
        }

        static void Capsule(Painter p, Vector2 a, Vector2 b, float w, Color c)
        {
            p.Line(a, b, w, c);
            p.Circle(a, w / 2, c);
            p.Circle(b, w / 2, c);
        }
    }
}
