using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>Helpers for building uGUI hierarchies from code.</summary>
    public static class UI
    {
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>Fill the parent, inset by the given amounts.</summary>
        public static RectTransform Stretch(this RectTransform rt, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Place between fractional anchors of the parent, inset by <paramref name="inset"/>.</summary>
        public static RectTransform Anchor(this RectTransform rt, Vector2 min, Vector2 max, float inset = 0)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        /// <summary>A strip along the top of the parent, <paramref name="height"/> tall.</summary>
        public static RectTransform TopStrip(this RectTransform rt, float height, float left = 0, float right = 0)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -height);
            rt.offsetMax = new Vector2(-right, 0);
            return rt;
        }

        public static RoundedBox Box(Transform parent, Color fill, float radius, string name = "Box")
        {
            var rt = Rect(name, parent).Stretch();
            var box = rt.gameObject.AddComponent<RoundedBox>();
            box.Fill = fill;
            box.Radius = radius;
            box.raycastTarget = false;
            return box;
        }

        public static ShapeGraphic Shape(Transform parent, System.Action<Painter, UnityEngine.Rect> paint, string name = "Shape")
        {
            var rt = Rect(name, parent).Stretch();
            var g = rt.gameObject.AddComponent<ShapeGraphic>();
            g.Paint = paint;
            g.raycastTarget = false;
            return g;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color? color = null, bool bold = false, string name = "Text")
        {
            var rt = Rect(name, parent).Stretch();
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.text = text;
            t.fontSize = size;
            t.color = color ?? Color.white;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static TextMeshProUGUI Outlined(this TextMeshProUGUI t, float width = 0.2f)
        {
            t.outlineWidth = width;
            t.outlineColor = new Color32(0, 0, 0, 190);
            return t;
        }

        public static Button Button(Transform parent, string label, Color fill, float radius, float fontSize, string name = "Button")
        {
            var box = Box(parent, fill, radius, name);
            box.raycastTarget = true;
            var b = box.gameObject.AddComponent<Button>();
            b.targetGraphic = box;
            var colors = b.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f);
            colors.fadeDuration = 0.06f;
            b.colors = colors;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            if (!string.IsNullOrEmpty(label))
                Text(box.transform, label, fontSize, Color.white, true, "Label");
            return b;
        }

        /// <summary>Add a LayoutElement with fixed preferred sizes (-1 = don't care).</summary>
        /// <summary>
        /// Clip children to this rect with a stencil Mask. Use this instead of RectMask2D anywhere
        /// that may sit inside a 180°-rotated player zone: RectMask2D builds its clip rect from
        /// corners 0 and 2, which swap under rotation and give a negative rect that hides everything.
        /// </summary>
        public static void ClipChildren(RectTransform rt)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.color = Color.white;
            img.raycastTarget = false;
            rt.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        }

        public static LayoutElement Layout(this Component c, float prefWidth = -1, float prefHeight = -1, float flexWidth = -1, float flexHeight = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = prefWidth;
            le.preferredHeight = prefHeight;
            le.flexibleWidth = flexWidth;
            le.flexibleHeight = flexHeight;
            return le;
        }
    }
}
