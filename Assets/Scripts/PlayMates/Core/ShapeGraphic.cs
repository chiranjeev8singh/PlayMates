using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace PlayMates
{
    /// <summary>
    /// A UI graphic that draws vector shapes (circles, ellipses, polygons, lines)
    /// with soft anti-aliased edges. Set <see cref="Paint"/> and call
    /// <see cref="Redraw"/> when what it draws changes. Respects RectMask2D.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class ShapeGraphic : MaskableGraphic
    {
        public Action<Painter, Rect> Paint;

        public void Redraw() => SetVerticesDirty();

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Paint == null) return;
            Paint(new Painter(vh, color), rectTransform.rect);
        }
    }

    /// <summary>Immediate-mode drawing into a UI mesh. Coordinates are in the graphic's local space (y up).</summary>
    public readonly struct Painter
    {
        const float Feather = 1.1f;
        readonly VertexHelper vh;
        readonly Color tint;

        // Reusable point buffers so the common shapes don't allocate on every redraw (UI meshes are
        // only built on the main thread). Each one is filled and consumed by Polygon straight away;
        // Polygon never draws another shape, so nothing can overwrite a buffer while it is in use.
        // Ring still builds its own list: Polyline draws Circles while it walks the points.
        static readonly List<Vector2> ellipseBuf = new List<Vector2>(80);
        static readonly List<Vector2> quadBuf = new List<Vector2>(4);
        static readonly List<Vector2> starBuf = new List<Vector2>(32);
        static readonly List<Vector2> roundBuf = new List<Vector2>(72);

        public Painter(VertexHelper vh, Color tint)
        {
            this.vh = vh;
            this.tint = tint;
        }

        int Vert(Vector2 p, Color c)
        {
            vh.AddVert(p, c * tint, Vector4.zero);
            return vh.currentVertCount - 1;
        }

        static Color Clear(Color c) => new Color(c.r, c.g, c.b, 0f);

        /// <summary>Filled polygon, drawn as a fan from <paramref name="center"/> (defaults to the vertex average),
        /// so it must be star-shaped around that point. Edges are anti-aliased.</summary>
        public void Polygon(IList<Vector2> pts, Color c, Vector2? center = null)
        {
            int n = pts.Count;
            if (n < 3) return;
            Vector2 mid = Vector2.zero;
            if (center.HasValue) mid = center.Value;
            else { for (int i = 0; i < n; i++) mid += pts[i]; mid /= n; }

            float area = 0;
            for (int i = 0; i < n; i++)
            {
                var a = pts[i]; var b = pts[(i + 1) % n];
                area += a.x * b.y - b.x * a.y;
            }
            float sign = area >= 0 ? 1f : -1f;   // CCW => outward normal is (dy, -dx)

            int ci = Vert(mid, c);
            int first = vh.currentVertCount;
            for (int i = 0; i < n; i++)
            {
                var prev = pts[(i - 1 + n) % n]; var cur = pts[i]; var next = pts[(i + 1) % n];
                var e1 = (cur - prev).normalized; var e2 = (next - cur).normalized;
                var n1 = new Vector2(e1.y, -e1.x) * sign; var n2 = new Vector2(e2.y, -e2.x) * sign;
                var nrm = (n1 + n2);
                nrm = nrm.sqrMagnitude < 1e-6f ? n1 : nrm.normalized;
                Vert(cur, c);
                Vert(cur + nrm * Feather, Clear(c));
            }
            for (int i = 0; i < n; i++)
            {
                int a = first + i * 2, b = first + ((i + 1) % n) * 2;
                vh.AddTriangle(ci, a, b);
                vh.AddTriangle(a, a + 1, b + 1);
                vh.AddTriangle(a, b + 1, b);
            }
        }

        public static List<Vector2> EllipsePoints(Vector2 c, float rx, float ry, float a0 = 0, float a1 = Mathf.PI * 2, int seg = 48)
        {
            var pts = new List<Vector2>(seg + 1);
            EllipsePoints(pts, c, rx, ry, a0, a1, seg);
            return pts;
        }

        /// <summary>Same points as the list-returning overload, written into <paramref name="pts"/> (cleared first).</summary>
        public static void EllipsePoints(List<Vector2> pts, Vector2 c, float rx, float ry, float a0, float a1, int seg)
        {
            pts.Clear();
            bool full = Mathf.Approximately(a1 - a0, Mathf.PI * 2);
            int count = full ? seg : seg + 1;
            for (int k = 0; k < count; k++)
            {
                float a = Mathf.Lerp(a0, a1, (float)k / seg);
                pts.Add(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry));
            }
        }

        public void Ellipse(Vector2 c, float rx, float ry, Color col)
        {
            EllipsePoints(ellipseBuf, c, rx, ry, 0, Mathf.PI * 2, Mathf.Clamp((int)(Mathf.Max(rx, ry) * 0.6f), 16, 72));
            Polygon(ellipseBuf, col, c);
        }

        public void Circle(Vector2 c, float r, Color col) => Ellipse(c, r, r, col);

        public void Rect(Rect r, Color col)
        {
            var pts = quadBuf;
            pts.Clear();
            pts.Add(new Vector2(r.xMin, r.yMin)); pts.Add(new Vector2(r.xMax, r.yMin));
            pts.Add(new Vector2(r.xMax, r.yMax)); pts.Add(new Vector2(r.xMin, r.yMax));
            Polygon(pts, col, r.center);
        }

        public void RoundedRect(Rect r, float radius, Color col)
        {
            radius = Mathf.Clamp(radius, 0, Mathf.Min(r.width, r.height) / 2f);
            if (radius < 0.5f) { Rect(r, col); return; }
            var pts = roundBuf;
            pts.Clear();
            int seg = Mathf.Clamp((int)(radius * 0.4f), 4, 16);
            Corner(pts, new Vector2(r.xMax - radius, r.yMin + radius), -Mathf.PI / 2, radius, seg);
            Corner(pts, new Vector2(r.xMax - radius, r.yMax - radius), 0, radius, seg);
            Corner(pts, new Vector2(r.xMin + radius, r.yMax - radius), Mathf.PI / 2, radius, seg);
            Corner(pts, new Vector2(r.xMin + radius, r.yMin + radius), Mathf.PI, radius, seg);
            Polygon(pts, col, r.center);
        }

        static void Corner(List<Vector2> pts, Vector2 c, float a0, float radius, int seg)
        {
            for (int k = 0; k <= seg; k++)
            {
                float a = a0 + Mathf.PI / 2 * k / seg;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }

        /// <summary>Thick anti-aliased line segment.</summary>
        public void Line(Vector2 a, Vector2 b, float width, Color c)
        {
            var d = (b - a).normalized;
            var n = new Vector2(-d.y, d.x);
            float h = width / 2f;
            var cc = Clear(c);
            int i0 = Vert(a + n * h, c), i1 = Vert(b + n * h, c), i2 = Vert(b - n * h, c), i3 = Vert(a - n * h, c);
            int o0 = Vert(a + n * (h + Feather), cc), o1 = Vert(b + n * (h + Feather), cc);
            int o2 = Vert(b - n * (h + Feather), cc), o3 = Vert(a - n * (h + Feather), cc);
            vh.AddTriangle(i0, i1, i2); vh.AddTriangle(i0, i2, i3);
            vh.AddTriangle(o0, o1, i1); vh.AddTriangle(o0, i1, i0);
            vh.AddTriangle(i3, i2, o2); vh.AddTriangle(i3, o2, o3);
        }

        /// <summary>Thick polyline with round joints.</summary>
        public void Polyline(IList<Vector2> pts, float width, Color c, bool closed = false)
        {
            int n = pts.Count;
            int segs = closed ? n : n - 1;
            for (int i = 0; i < segs; i++) Line(pts[i], pts[(i + 1) % n], width, c);
            for (int i = 0; i < n; i++) Circle(pts[i], width / 2f, c);
        }

        public void Ring(Vector2 c, float r, float width, Color col)
        {
            var pts = EllipsePoints(c, r, r, seg: Mathf.Clamp((int)(r * 0.6f), 24, 72));
            Polyline(pts, width, col, closed: true);
        }

        public void Star(Vector2 c, float outer, float inner, Color col, int points = 8, float rotation = 0)
        {
            var pts = starBuf;
            pts.Clear();
            for (int k = 0; k < points * 2; k++)
            {
                float a = Mathf.PI * 2 * k / (points * 2) + Mathf.PI / 2 + rotation;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (k % 2 == 0 ? outer : inner));
            }
            Polygon(pts, col, c);
        }

        /// <summary>Axis-aligned rect with a vertical gradient (no edge feathering; meant for backdrops).</summary>
        public void GradientRect(Rect r, Color bottom, Color top)
        {
            int a = Vert(new Vector2(r.xMin, r.yMin), bottom), b = Vert(new Vector2(r.xMax, r.yMin), bottom);
            int c = Vert(new Vector2(r.xMax, r.yMax), top), d = Vert(new Vector2(r.xMin, r.yMax), top);
            vh.AddTriangle(a, b, c);
            vh.AddTriangle(a, c, d);
        }

        /// <summary>A pie slice from <paramref name="c"/>, used for sunburst rays.</summary>
        public void Wedge(Vector2 c, float r, float a0, float a1, Color col)
        {
            int i0 = Vert(c, col);
            int i1 = Vert(c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * r, col);
            int i2 = Vert(c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * r, col);
            vh.AddTriangle(i0, i1, i2);
        }

        /// <summary>Rectangle rotated about its centre; <paramref name="flip"/> squashes it on its own Y axis (confetti flutter).</summary>
        public void RotRect(Vector2 c, Vector2 size, float angle, Color col, float flip = 1f)
        {
            float cs = Mathf.Cos(angle), sn = Mathf.Sin(angle);
            Vector2 R(float x, float y) => c + new Vector2(x * cs - y * sn, x * sn + y * cs);
            float hx = size.x / 2, hy = size.y / 2 * flip;
            var pts = quadBuf;
            pts.Clear();
            pts.Add(R(-hx, -hy)); pts.Add(R(hx, -hy)); pts.Add(R(hx, hy)); pts.Add(R(-hx, hy));
            Polygon(pts, col, c);
        }

        /// <summary>Ring drawn as one strip of quads with feathered edges (cheaper than Ring for effects).</summary>
        public void Annulus(Vector2 c, float r, float width, Color col, int seg = 40)
        {
            float r0 = Mathf.Max(0, r - width / 2), r1 = r + width / 2;
            var cc = Clear(col);
            int start = vh.currentVertCount;
            for (int k = 0; k <= seg; k++)
            {
                float a = Mathf.PI * 2 * k / seg;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                Vert(c + d * Mathf.Max(0, r0 - Feather), cc);
                Vert(c + d * r0, col);
                Vert(c + d * r1, col);
                Vert(c + d * (r1 + Feather), cc);
            }
            for (int k = 0; k < seg; k++)
            {
                int a = start + k * 4, b = a + 4;
                for (int j = 0; j < 3; j++)
                {
                    vh.AddTriangle(a + j, b + j, b + j + 1);
                    vh.AddTriangle(a + j, b + j + 1, a + j + 1);
                }
            }
        }

        /// <summary>A shape with a thick ink outline: draws <paramref name="draw"/> grown by
        /// <paramref name="outline"/> in ink, then at normal size in its own colour.</summary>
        public void OutlinedCircle(Vector2 c, float r, Color fill, float outline, Color? ink = null)
        {
            if (outline * Palette.LineScale > 0) Circle(c, r + outline, ink ?? Palette.Ink);
            Circle(c, r, fill);
        }

        public void OutlinedEllipse(Vector2 c, float rx, float ry, Color fill, float outline, Color? ink = null)
        {
            if (outline * Palette.LineScale > 0) Ellipse(c, rx + outline, ry + outline, ink ?? Palette.Ink);
            Ellipse(c, rx, ry, fill);
        }

        public void OutlinedRoundedRect(Rect r, float radius, Color fill, float outline, Color? ink = null)
        {
            var o = new Rect(r.x - outline, r.y - outline, r.width + outline * 2, r.height + outline * 2);
            if (outline * Palette.LineScale > 0) RoundedRect(o, radius + outline, ink ?? Palette.Ink);
            RoundedRect(r, radius, fill);
        }
    }

    /// <summary>Rounded rectangle panel with an optional darker bottom edge.</summary>
    public class RoundedBox : ShapeGraphic
    {
        public Color Fill = Color.white;
        public float Radius = 16;
        public float BottomEdge;
        public Color EdgeColor = Color.black;

        public void SetFill(Color c) { Fill = c; Redraw(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var p = new Painter(vh, color);
            var r = rectTransform.rect;
            if (BottomEdge > 0)
            {
                p.RoundedRect(r, Radius, EdgeColor);
                r.yMin += BottomEdge;
            }
            p.RoundedRect(r, Radius, Fill);
        }
    }
}
