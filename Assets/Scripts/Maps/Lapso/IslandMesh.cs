using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Procedural asteroid islands. Local space: the playable face looks up (+Y). Triangular islands have the face at
    /// y = 0 and a rocky cone below; rectangular ones have faces at y = +T/2 and y = -T/2. Islands on n1 are simply
    /// placed upside down.
    /// </summary>
    public static class IslandMesh
    {
        /// <summary>Contour of the playable face, used to keep decorations inside.</summary>
        public class Outline
        {
            public Vector2[] pts;
            internal float[] ang, rad;

            public void Init()
            {
                ang = new float[pts.Length];
                rad = new float[pts.Length];
                for (int i = 0; i < pts.Length; i++)
                {
                    ang[i] = Mathf.Repeat(Mathf.Atan2(pts[i].y, pts[i].x), Mathf.PI * 2f);
                    rad[i] = pts[i].magnitude;
                }
            }

            /// <summary>Distance from the center to the edge in the direction of 'a' (radians).</summary>
            public float RadiusAt(float a)
            {
                a = Mathf.Repeat(a, Mathf.PI * 2f);
                int n = pts.Length;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    float a0 = ang[i], a1 = ang[j];
                    if (a1 < a0) a1 += Mathf.PI * 2f;
                    float aa = a < a0 ? a + Mathf.PI * 2f : a;
                    if (aa >= a0 && aa <= a1) return Mathf.Lerp(rad[i], rad[j], (aa - a0) / Mathf.Max(1e-5f, a1 - a0));
                }
                return rad[0];
            }

            public bool Inside(Vector2 p, float fraction) => p.magnitude <= RadiusAt(Mathf.Atan2(p.y, p.x)) * fraction;

            public float MinRadius
            {
                get { float m = float.MaxValue; foreach (var r in rad) m = Mathf.Min(m, r); return m; }
            }

            /// <summary>Index i and blend f so that direction a lies between contour points i and i+1.</summary>
            public void Bracket(float a, out int i, out float f)
            {
                a = Mathf.Repeat(a, Mathf.PI * 2f);
                int n = ang.Length, lo = 0, hi = n - 1;
                if (a < ang[0] || a >= ang[n - 1])
                {
                    i = n - 1;
                    float span = ang[0] + Mathf.PI * 2f - ang[n - 1];
                    float aa = a < ang[0] ? a + Mathf.PI * 2f : a;
                    f = Mathf.Clamp01((aa - ang[n - 1]) / Mathf.Max(1e-5f, span));
                    return;
                }
                while (hi - lo > 1) { int m = (lo + hi) >> 1; if (ang[m] <= a) lo = m; else hi = m; }
                i = lo;
                f = Mathf.Clamp01((a - ang[lo]) / Mathf.Max(1e-5f, ang[hi] - ang[lo]));
            }
        }

        /// <summary>
        /// Cross-section of the rock in every direction (distance from the axis, height), taken from the real mesh rings.
        /// Gives the nearest point of the island's surface for gravity and for the map limit.
        /// </summary>
        public class Profile
        {
            public Outline outline;
            public Vector2[][] chain; // per contour point: surface chain from the center of the top face around to the axis
            public float bound;       // farthest surface point from the local origin

            /// <summary>Distance from a local point to the surface (0 inside) with the nearest point and its outward normal.</summary>
            public float Distance(Vector3 q, out Vector3 nearest, out Vector3 normal)
            {
                float rq = new Vector2(q.x, q.z).magnitude;
                float a = Mathf.Atan2(q.z, q.x);
                outline.Bracket(a, out int i, out float f);
                var c0 = chain[i];
                var c1 = chain[(i + 1) % chain.Length];
                Vector2 Q = new Vector2(rq, q.y);
                float best = float.MaxValue;
                Vector2 bp = Vector2.zero, bn = Vector2.up;
                bool inside = false;
                int m = c0.Length;
                Vector2 prev = Vector2.Lerp(c0[m - 1], c1[m - 1], f);
                for (int k = 0; k < m; k++)
                {
                    Vector2 p = Vector2.Lerp(c0[k], c1[k], f);
                    // even-odd rule over the closed outline (the last edge runs along the axis)
                    if ((p.y > Q.y) != (prev.y > Q.y) && Q.x < (prev.x - p.x) * (Q.y - p.y) / (prev.y - p.y + 1e-9f) + p.x) inside = !inside;
                    if (k > 0)
                    {
                        Vector2 a2 = prev, b2 = p, ab = b2 - a2;
                        float t = Mathf.Clamp01(Vector2.Dot(Q - a2, ab) / Mathf.Max(1e-8f, ab.sqrMagnitude));
                        Vector2 cp = a2 + ab * t;
                        float d = (Q - cp).sqrMagnitude;
                        if (d < best) { best = d; bp = cp; bn = new Vector2(-ab.y, ab.x).normalized; }
                    }
                    prev = p;
                }
                Vector3 dir = rq > 1e-4f ? new Vector3(q.x / rq, 0f, q.z / rq) : Vector3.right;
                nearest = dir * bp.x + Vector3.up * bp.y;
                normal = (dir * bn.x + Vector3.up * bn.y).normalized;
                return inside ? 0f : Mathf.Sqrt(best);
            }
        }

        /// <summary>The meshes of one island: playable face(s), rock body and its cross-section.</summary>
        public class Rock
        {
            public Mesh face, body;
            public Outline outline;
            public Profile profile;
        }

        // ======================= noise =======================

        static float Hash(int x, int y, int z, int s)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + z * 2147483647 + s * 144665;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777215f;
            }
        }

        /// <summary>3D value noise, 0..1.</summary>
        public static float Noise(Vector3 p, int seed)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            float L(int i, int j, int k) => Hash(x + i, y + j, z + k, seed);
            float a = Mathf.Lerp(Mathf.Lerp(L(0, 0, 0), L(1, 0, 0), fx), Mathf.Lerp(L(0, 1, 0), L(1, 1, 0), fx), fy);
            float b = Mathf.Lerp(Mathf.Lerp(L(0, 0, 1), L(1, 0, 1), fx), Mathf.Lerp(L(0, 1, 1), L(1, 1, 1), fx), fy);
            return Mathf.Lerp(a, b, fz);
        }

        public static float Fbm(Vector3 p, int seed)
        {
            return Noise(p, seed) * 0.55f + Noise(p * 2.03f, seed + 17) * 0.3f + Noise(p * 4.1f, seed + 31) * 0.15f;
        }

        static float R(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);

        // ======================= island =======================

        /// <summary>Builds the rock of one island: the face(s), the body and the cross-section used by gravity.</summary>
        public static Rock Build(IslandSpec s, LapsoTheme theme, System.Random rnd)
        {
            bool big = s.size == IslandSize.G;
            float radius = LapsoLayout.Radius(s.size), th = LapsoLayout.Thickness(s.size);
            var pts = Contour(s);
            int n = pts.Length;
            var outline = new Outline { pts = pts };
            outline.Init();

            var faceKit = new MeshKit();
            var kit = new MeshKit();
            bool rect = s.shape == IslandShape.Retangular;
            float faceY = rect ? th * 0.5f : 0f;
            Face(faceKit, pts, faceY, big, true, theme, rnd);
            if (rect) Face(faceKit, pts, -faceY, big, false, theme, rnd);

            // body rings below the face: (scale of the contour, height, how rough)
            var rings = new List<Vector3>();
            if (rect)
            {
                rings.Add(new Vector3(1f, faceY, 0f));
                rings.Add(new Vector3(1.02f, faceY - th * 0.2f, 0.4f));
                rings.Add(new Vector3(1.03f, 0f, 1f));
                rings.Add(new Vector3(1.02f, -faceY + th * 0.2f, 0.4f));
                rings.Add(new Vector3(1f, -faceY, 0f));
            }
            else
            {
                int steps = big ? 7 : 4;
                rings.Add(new Vector3(1f, 0f, 0f));
                rings.Add(new Vector3(1.035f, -th * 0.07f, 0.25f));
                for (int k = 1; k <= steps; k++)
                {
                    float t = k / (steps + 1f);
                    rings.Add(new Vector3(Mathf.Pow(1f - t, 0.72f), -th * 0.07f - th * 0.9f * Mathf.Pow(t, 1.05f), Mathf.Sin(t * Mathf.PI) + 0.35f));
                }
            }

            float freq = big ? 0.075f : 0.22f, amp = radius * (rect ? 0.03f : 0.2f);
            var ring = new Vector3[rings.Count][];
            for (int k = 0; k < rings.Count; k++)
            {
                ring[k] = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    var p = new Vector3(pts[i].x * rings[k].x, rings[k].y, pts[i].y * rings[k].x);
                    if (rings[k].z > 0f)
                    {
                        Vector3 outDir = new Vector3(p.x, 0f, p.z).normalized;
                        float nz = Fbm(p * freq + Vector3.one * (s.seed % 97), s.seed) - 0.5f;
                        float nzY = Noise(p * freq * 1.7f, s.seed + 5) - 0.5f;
                        p += outDir * (nz * 2f * amp * rings[k].z) + Vector3.up * (nzY * th * 0.18f * rings[k].z);
                    }
                    ring[k][i] = p;
                }
            }

            for (int k = 0; k < rings.Count - 1; k++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Vector3 a = ring[k][i], b = ring[k][j], c = ring[k + 1][j], d = ring[k + 1][i];
                    float dd = rect ? 1f - Mathf.Abs((a.y + c.y) * 0.5f) / (th * 0.5f) : -(a.y + c.y) * 0.5f / th; // 0 at the face, 1 deep inside the rock
                    kit.Tri(a, b, c, theme.Rock((a + b + c) / 3f, dd, rnd));
                    kit.Tri(a, c, d, theme.Rock((a + c + d) / 3f, dd, rnd));
                }

            Vector3 apex = new Vector3(R(rnd, -0.08f, 0.08f) * radius, -th, R(rnd, -0.08f, 0.08f) * radius);
            if (!rect)
            {
                var last = ring[rings.Count - 1];
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    kit.Tri(last[i], last[j], apex, theme.Rock((last[i] + last[j] + apex) / 3f, 1f, rnd));
                }
            }

            // cross-section in each contour direction: top face center -> face edge -> body rings -> apex / bottom face center
            var chain = new Vector2[n][];
            float bound = 0f;
            for (int i = 0; i < n; i++)
            {
                var c = new List<Vector2> { new Vector2(0f, faceY) };
                for (int k = 0; k < rings.Count; k++)
                {
                    var p = ring[k][i];
                    float r = new Vector2(p.x, p.z).magnitude;
                    c.Add(new Vector2(r, p.y));
                    bound = Mathf.Max(bound, p.magnitude);
                }
                c.Add(rect ? new Vector2(0f, -faceY) : new Vector2(0f, apex.y));
                chain[i] = c.ToArray();
            }
            return new Rock
            {
                face = faceKit.ToMesh("face"),
                body = kit.ToMesh("body"),
                outline = outline,
                profile = new Profile { outline = outline, chain = chain, bound = Mathf.Max(bound, th) },
            };
        }

        /// <summary>
        /// Contour of the playable face: G islands are almost round, P islands take any shape (stretched, lobed).
        /// It has its own random numbers, so the layout can measure an island before it is built.
        /// </summary>
        public static Vector2[] Contour(IslandSpec s)
        {
            var rnd = new System.Random(s.seed * 7 + 3);
            bool big = s.size == IslandSize.G;
            float radius = LapsoLayout.Radius(s.size);
            int n = big ? 72 : 32;
            float stretch = big ? 1f : R(rnd, 0.72f, 1.32f);
            int lobes = big ? 3 : rnd.Next(2, 6);
            float lobeAmp = big ? 0.035f : R(rnd, 0.05f, 0.17f);
            float phase = R(rnd, 0f, 6.28f), wobble = big ? 0.06f : 0.12f;
            var pts = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.PI * 2f * i / n;
                float k = 1f + lobeAmp * Mathf.Sin(lobes * a + phase) + wobble * (Fbm(new Vector3(Mathf.Cos(a) * 1.6f, Mathf.Sin(a) * 1.6f, s.seed * 0.01f), s.seed) - 0.5f) * 2f;
                pts[i] = new Vector2(Mathf.Cos(a) * stretch, Mathf.Sin(a) / stretch) * k;
            }
            // the drawn radius is the farthest the face reaches, never more (islands fixed in the sketch sit close together)
            float max = 0f;
            foreach (var p in pts) max = Mathf.Max(max, p.magnitude);
            for (int i = 0; i < n; i++) pts[i] *= radius / max;
            return pts;
        }

        /// <summary>Farthest the rock reaches sideways from the island center (the body bulges a little past the face).</summary>
        public static float Bound(IslandSpec s)
        {
            float m = 0f;
            foreach (var p in Contour(s)) m = Mathf.Max(m, p.magnitude);
            float r = LapsoLayout.Radius(s.size);
            return s.shape == IslandShape.Retangular ? m * 1.03f + r * 0.035f : m * 1.04f + r * 0.12f;
        }

        /// <summary>Flat playable face, split in rings so it can carry color variation.</summary>
        static void Face(MeshKit kit, Vector2[] pts, float y, bool big, bool up, LapsoTheme theme, System.Random rnd)
        {
            float[] fr = big ? new[] { 1f, 0.74f, 0.46f, 0.2f } : new[] { 1f, 0.5f };
            int n = pts.Length;
            Vector3 P(int i, float f) => new Vector3(pts[i % n].x * f, y, pts[i % n].y * f);
            for (int r = 0; r < fr.Length; r++)
            {
                for (int i = 0; i < n; i++)
                {
                    if (r == fr.Length - 1)
                    {
                        Vector3 c = new Vector3(0f, y, 0f), a = P(i, fr[r]), b = P(i + 1, fr[r]);
                        var pc = theme.Face((a + b + c) / 3f, up, rnd);
                        if (up) kit.Tri(c, b, a, pc); else kit.Tri(c, a, b, pc);
                    }
                    else
                    {
                        Vector3 o0 = P(i, fr[r]), o1 = P(i + 1, fr[r]), n0 = P(i, fr[r + 1]), n1 = P(i + 1, fr[r + 1]);
                        var pc = theme.Face((o0 + o1 + n0 + n1) * 0.25f, up, rnd);
                        if (up) kit.Quad(n0, n1, o1, o0, pc); else kit.Quad(n0, o0, o1, n1, pc);
                    }
                }
            }
        }

        /// <summary>Random free spot on the face: inside 'fraction' of the contour and 'gap' meters from the others.</summary>
        public static bool Spot(Outline o, System.Random rnd, float minFrac, float maxFrac, float gap, List<Vector3> used, out Vector2 p)
        {
            for (int tries = 0; tries < 40; tries++)
            {
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f;
                float f = Mathf.Sqrt(Mathf.Lerp(minFrac * minFrac, maxFrac * maxFrac, (float)rnd.NextDouble()));
                p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (o.RadiusAt(a) * f);
                bool ok = true;
                foreach (var u in used) if ((new Vector2(u.x, u.y) - p).magnitude < gap * 0.5f + u.z) { ok = false; break; }
                if (!ok) continue;
                used.Add(new Vector3(p.x, p.y, gap * 0.5f));
                return true;
            }
            p = Vector2.zero;
            return false;
        }
    }
}
