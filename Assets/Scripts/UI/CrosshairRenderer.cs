using System;
using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Draws a crosshair with IMGUI. Works in real screen pixels (not in the 1080p canvas), so lines are always whole
    /// pixels and symmetric. Must be called outside GUI groups / layout areas.
    /// </summary>
    public static class CrosshairRenderer
    {
        struct ArcKey : IEquatable<ArcKey>
        {
            public float radius, half, outline, gap;
            public bool Equals(ArcKey o) => radius == o.radius && half == o.half && outline == o.outline && gap == o.gap;
            public override bool Equals(object o) => o is ArcKey k && Equals(k);
            public override int GetHashCode() => (radius, half, outline, gap).GetHashCode();
        }

        class ArcMasks
        {
            public int ext; // half of the texture, in pixels
            public Texture2D fill, outline;
        }

        static readonly Dictionary<ArcKey, ArcMasks> arcs = new Dictionary<ArcKey, ArcMasks>();

        static int Px(float v, float scale, int min) => Mathf.Max(min, Mathf.FloorToInt(v * scale + 0.5f));

        /// <summary>Distance from the center to the outermost pixel, at zoom 1 and without spread.</summary>
        public static float Extent(CrosshairConfig c, float scale)
        {
            float o = c.outline > 0f ? Px(c.outline, scale, 1) : 0;
            switch (c.style)
            {
                case CrosshairStyle.Circulo: return (c.size + c.thickness * 0.5f + c.outline) * scale + 2f;
                case CrosshairStyle.Ponto: return Px(c.size, scale, 1) * 0.5f + o;
                default: return Px(c.thickness, scale, 1) * 0.5f + Px(c.gap, scale, 0) + Px(c.size, scale, 1) + o;
            }
        }

        /// <param name="center">Screen pixels, y down.</param>
        /// <param name="scale">Screen height / 1080.</param>
        /// <param name="spread">How much the dynamic crosshair opens, in screen pixels.</param>
        /// <param name="zoom">Whole-number magnification for the menu (an exact enlargement of what is seen in game).</param>
        public static void Draw(Vector2 center, CrosshairConfig c, float scale, float spread = 0f, int zoom = 1)
        {
            if (Event.current.type != EventType.Repaint) return;
            var matrix = GUI.matrix;
            var color = GUI.color;
            GUI.matrix = Matrix4x4.identity;

            int o = c.outline > 0f ? Px(c.outline, scale, 1) * zoom : 0;
            int open = c.dynamic && c.CanOpen ? Mathf.RoundToInt(spread) * zoom : 0;
            switch (c.style)
            {
                case CrosshairStyle.Circulo: Arcs(center, c, scale * zoom, open, o); break;
                case CrosshairStyle.Ponto: Dot(center, Px(c.size, scale, 1) * zoom, o, c); break;
                default: Cross(center, c, scale, open, o, zoom); break;
            }

            GUI.color = color;
            GUI.matrix = matrix;
        }

        // ======================= shapes =======================

        /// <summary>Top-left corner of a t-pixel square centered on v.</summary>
        static int Corner(float v, int t) => Mathf.FloorToInt(v - t * 0.5f + 0.5f);

        static void Dot(Vector2 center, int t, int o, CrosshairConfig c)
        {
            int x = Corner(center.x, t), y = Corner(center.y, t);
            Frame(x, y, t, t, o, c.opacity);
            Rect(x, y, t, t, c.Color);
        }

        static void Cross(Vector2 center, CrosshairConfig c, float scale, int open, int o, int zoom)
        {
            int t = Px(c.thickness, scale, 1) * zoom, len = Px(c.size, scale, 1) * zoom;
            int gap = Px(c.gap, scale, 0) * zoom + open;
            int x = Corner(center.x, t), y = Corner(center.y, t);
            // every outline first, so it never covers the color of a neighbor line
            for (int pass = 0; pass < 2; pass++)
            {
                Piece(pass, x, y - gap - len, t, len, o, c);
                Piece(pass, x, y + t + gap, t, len, o, c);
                Piece(pass, x - gap - len, y, len, t, o, c);
                Piece(pass, x + t + gap, y, len, t, o, c);
                if (c.centerDot) Piece(pass, x, y, t, t, o, c);
            }
        }

        static void Arcs(Vector2 center, CrosshairConfig c, float scale, int open, int o)
        {
            var key = new ArcKey { radius = c.size * scale, half = Mathf.Max(0.5f, c.thickness * scale * 0.5f), outline = o, gap = c.gap };
            var m = GetArcs(key);
            int cx = Mathf.RoundToInt(center.x), cy = Mathf.RoundToInt(center.y), e = m.ext;
            int shift = Mathf.RoundToInt(open * 0.7071f); // each arc moves away along its diagonal
            for (int pass = 0; pass < 2; pass++)
            {
                var tex = pass == 0 ? m.outline : m.fill;
                if (tex == null) continue;
                GUI.color = pass == 0 ? new Color(0f, 0f, 0f, c.opacity) : c.Color;
                for (int q = 0; q < 4; q++)
                {
                    bool right = (q & 1) == 1, bottom = (q & 2) == 2;
                    var r = new Rect(right ? cx + shift : cx - e - shift, bottom ? cy + shift : cy - e - shift, e, e);
                    GUI.DrawTextureWithTexCoords(r, tex, new Rect(right ? 0.5f : 0f, bottom ? 0f : 0.5f, 0.5f, 0.5f));
                }
            }
            if (c.centerDot)
            {
                int t = Mathf.Max(2, Mathf.RoundToInt(c.thickness * scale));
                Dot(new Vector2(cx, cy), t + (t & 1), o, c); // even size: the circle's center is between two pixels
            }
        }

        // ======================= primitives =======================

        static void Piece(int pass, int x, int y, int w, int h, int o, CrosshairConfig c)
        {
            if (pass == 0) Frame(x, y, w, h, o, c.opacity);
            else Rect(x, y, w, h, c.Color);
        }

        static void Rect(int x, int y, int w, int h, Color c)
        {
            GUI.color = c;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
        }

        /// <summary>Outline around a rectangle, hollow so a translucent color isn't darkened by it.</summary>
        static void Frame(int x, int y, int w, int h, int o, float alpha)
        {
            if (o <= 0) return;
            var c = new Color(0f, 0f, 0f, alpha);
            Rect(x - o, y - o, w + 2 * o, o, c);
            Rect(x - o, y + h, w + 2 * o, o, c);
            Rect(x - o, y, o, h, c);
            Rect(x + w, y, o, h, c);
        }

        // ======================= arc masks =======================

        static ArcMasks GetArcs(ArcKey k)
        {
            if (arcs.TryGetValue(k, out var m) && m.fill != null) return m;
            if (arcs.Count >= 24) // dragging a slider makes a new shape every frame
            {
                foreach (var old in arcs.Values)
                {
                    if (old.fill != null) UnityEngine.Object.Destroy(old.fill);
                    if (old.outline != null) UnityEngine.Object.Destroy(old.outline);
                }
                arcs.Clear();
            }

            int e = Mathf.CeilToInt(k.radius + k.half + k.outline) + 2, n = e * 2;
            float lo = k.gap * 0.5f;
            Vector2 end = new Vector2(Mathf.Cos(lo * Mathf.Deg2Rad), Mathf.Sin(lo * Mathf.Deg2Rad)) * k.radius;
            var fill = new Color32[n * n];
            var line = k.outline > 0f ? new Color32[n * n] : null;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    // all four arcs are mirror images: work in one quadrant, and in half of it
                    float px = Mathf.Abs(x + 0.5f - e), py = Mathf.Abs(y + 0.5f - e);
                    if (py > px) { float s = px; px = py; py = s; }
                    float d = Mathf.Atan2(py, px) * Mathf.Rad2Deg >= lo
                        ? Mathf.Abs(Mathf.Sqrt(px * px + py * py) - k.radius)
                        : Vector2.Distance(new Vector2(px, py), end);
                    float inside = Mathf.Clamp01(0.5f + k.half - d);
                    fill[y * n + x] = new Color32(255, 255, 255, (byte)(inside * 255f));
                    if (line == null) continue;
                    float outer = Mathf.Clamp01(0.5f + k.half + k.outline - d);
                    line[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(outer - inside) * 255f));
                }

            m = new ArcMasks { ext = e, fill = MakeTex(n, fill), outline = line != null ? MakeTex(n, line) : null };
            arcs[k] = m;
            return m;
        }

        static Texture2D MakeTex(int n, Color32[] px)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point
            };
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
