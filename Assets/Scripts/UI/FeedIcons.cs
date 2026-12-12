using System;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Kill feed icons, painted in code (white, tinted when drawn): headshot (crosshair on a head), wallbang (bullet
    /// through a wall) and fall (arrow down onto the ground). Shapes are in a 0..1 square, y up.
    /// </summary>
    public static class FeedIcons
    {
        const int N = 128, SS = 4;
        static Texture2D head, wall, fall;

        public static Texture2D Head => head != null ? head : head = Paint("FeedHead", HeadShape);
        public static Texture2D Wall => wall != null ? wall : wall = Paint("FeedWall", WallShape);
        public static Texture2D Fall => fall != null ? fall : fall = Paint("FeedFall", FallShape);

        // head and shoulders, with crosshair ticks pointing at the head
        static bool HeadShape(Vector2 p)
        {
            if (Circle(p, 0.5f, 0.56f, 0.165f)) return true;
            if (RoundBox(p, 0.5f, 0.12f, 0.29f, 0.2f, 0.14f) && p.y >= 0.06f && p.y <= 0.33f) return true;
            const float w = 0.042f;
            return Seg(p, 0.5f, 0.78f, 0.5f, 0.95f, w) || Seg(p, 0.28f, 0.56f, 0.1f, 0.56f, w) || Seg(p, 0.72f, 0.56f, 0.9f, 0.56f, w);
        }

        // brick wall with a hole, the bullet going through it
        static bool WallShape(Vector2 p)
        {
            bool path = Seg(p, 0.03f, 0.5f, 0.8f, 0.5f, 0.05f) || Tri(p, new Vector2(0.98f, 0.5f), new Vector2(0.75f, 0.66f), new Vector2(0.75f, 0.34f));
            if (path) return true;
            bool brick = Box(p, 0.3f, 0.62f, 0.05f, 0.95f);
            if (!brick) return false;
            if (Mathf.Abs(p.y - 0.5f) < 0.11f) return false;                               // the hole around the bullet
            if (Mathf.Abs(p.y - 0.27f) < 0.02f || Mathf.Abs(p.y - 0.73f) < 0.02f) return false; // mortar lines
            if ((p.y < 0.27f || p.y > 0.73f) && Mathf.Abs(p.x - 0.46f) < 0.02f) return false;  // brick joints
            return true;
        }

        // arrow straight down onto the ground, with impact marks
        static bool FallShape(Vector2 p)
        {
            if (Seg(p, 0.5f, 0.93f, 0.5f, 0.45f, 0.065f)) return true;
            if (Tri(p, new Vector2(0.5f, 0.22f), new Vector2(0.27f, 0.48f), new Vector2(0.73f, 0.48f))) return true;
            if (Box(p, 0.1f, 0.9f, 0.05f, 0.13f)) return true;
            const float w = 0.032f;
            return Seg(p, 0.27f, 0.2f, 0.16f, 0.29f, w) || Seg(p, 0.73f, 0.2f, 0.84f, 0.29f, w);
        }

        static Texture2D Paint(string name, Func<Vector2, bool> inside)
        {
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = name };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int c = 0;
                    for (int sy = 0; sy < SS; sy++)
                        for (int sx = 0; sx < SS; sx++)
                            if (inside(new Vector2((x + (sx + 0.5f) / SS) / N, (y + (sy + 0.5f) / SS) / N))) c++;
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(c * 255 / (SS * SS)));
                }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }

        static bool Circle(Vector2 p, float cx, float cy, float r) => (p - new Vector2(cx, cy)).sqrMagnitude <= r * r;
        static bool Box(Vector2 p, float x0, float x1, float y0, float y1) => p.x >= x0 && p.x <= x1 && p.y >= y0 && p.y <= y1;

        static bool RoundBox(Vector2 p, float cx, float cy, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(p.x - cx) - (hx - r), qy = Mathf.Abs(p.y - cy) - (hy - r);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) <= r;
        }

        static bool Seg(Vector2 p, float ax, float ay, float bx, float by, float w)
        {
            Vector2 a = new Vector2(ax, ay), ab = new Vector2(bx, by) - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).sqrMagnitude <= w * w;
        }

        static bool Tri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Cross(p, a, b), d2 = Cross(p, b, c), d3 = Cross(p, c, a);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f;
            return !(neg && pos);
        }

        static float Cross(Vector2 p, Vector2 a, Vector2 b) => (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y);
    }
}
