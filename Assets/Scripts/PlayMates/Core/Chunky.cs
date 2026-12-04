using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// The house style surface: an ink outline, a darker "lip" underneath, a top face and a soft
    /// highlight band — so every panel and button looks like a squishy toy block.
    /// <see cref="Press"/> (0–1) sinks the top face into the lip.
    /// </summary>
    public class ChunkyBox : ShapeGraphic
    {
        public Color Fill = Color.white;
        [System.NonSerialized] public Color? LipColor;
        public float Radius = 26;
        public float Depth = 10;
        public float Outline = 0;
        public bool Highlight = false;
        [Range(0, 1)] public float Press;

        public void SetFill(Color c) { Fill = c; Redraw(); }
        public void SetPress(float p) { if (!Mathf.Approximately(p, Press)) { Press = p; Redraw(); } }

        /// <summary>The top face's rect in local space (where labels should sit).</summary>
        public Rect Face
        {
            get
            {
                var r = rectTransform.rect;
                var inner = new Rect(r.x + Outline, r.y + Outline, r.width - Outline * 2, r.height - Outline * 2);
                float h = inner.height - Depth;
                return new Rect(inner.x, inner.y + Depth * (1 - Press), inner.width, h);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var p = new Painter(vh, color);
            var r = rectTransform.rect;
            if (r.width <= 1 || r.height <= 1) return;
            float rad = Mathf.Min(Radius, r.height / 2, r.width / 2);
            if (Outline > 0) p.RoundedRect(r, rad, Palette.Ink);
            var inner = new Rect(r.x + Outline, r.y + Outline, r.width - Outline * 2, r.height - Outline * 2);
            float irad = Mathf.Max(0, rad - Outline);
            p.RoundedRect(inner, irad, LipColor ?? Palette.Darken(Fill, 0.38f));
            var face = Face;
            p.RoundedRect(face, irad, Fill);
            if (Highlight && face.height > 30)
            {
                float hh = Mathf.Min(face.height * 0.42f, 60);
                var band = new Rect(face.x + irad * 0.5f, face.yMax - hh - 5, face.width - irad, hh);
                p.RoundedRect(band, Mathf.Min(irad * 0.8f, hh / 2), new Color(1, 1, 1, 0.16f));
            }
        }
    }

    /// <summary>
    /// Makes a ChunkyBox behave like a button: sinks while held, springs back with a pop, and
    /// plays the click sound + a light haptic. Children of <see cref="Content"/> ride the face down.
    /// </summary>
    public class Pressable : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler, IPointerClickHandler
    {
        public event Action Clicked;
        public ChunkyBox Box;
        public RectTransform Content;   // moved down with the face while pressed
        public bool Silent;

        bool down, inside;
        float press;

        public void OnPointerDown(PointerEventData e) { down = true; inside = true; }
        public void OnPointerUp(PointerEventData e) { down = false; }
        public void OnPointerExit(PointerEventData e) { inside = false; }
        public void OnPointerEnter(PointerEventData e) { inside = down; }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Silent) Sfx.Play(Sfx.Id.Click);
            Haptics.Play(Haptics.Kind.Light);
            Spring.Kick(transform, new Vector2(0.10f, -0.06f) * 6f);
            Clicked?.Invoke();
        }

        /// <summary>Fire the click from code (tests, keyboard).</summary>
        public void Click() => OnPointerClick(null);

        void Update()
        {
            float target = down && inside ? 1f : 0f;
            press = Mathf.MoveTowards(press, target, Time.unscaledDeltaTime * 14f);
            if (Box != null)
            {
                Box.SetPress(press);
                if (Content != null)
                    Content.anchoredPosition = new Vector2(0, -Box.Depth * press);
            }
        }
    }
}
