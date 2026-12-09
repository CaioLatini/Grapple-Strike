using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GrappleStrike
{
    /// <summary>
    /// Builds flat-shaded low-poly meshes out of triangles and simple solids. Every triangle has its own vertices, so it
    /// gets one color and a sharp facet. Vertex data read by the LapsoSurface shader: color = albedo, color.a = glow,
    /// uv.x = smoothness, uv.y = metallic.
    /// </summary>
    public class MeshKit
    {
        public struct Paint
        {
            public Color32 color;
            public float smooth, metal;

            public Paint(Color c, float smooth = 0.15f, float metal = 0f, bool glow = false)
            {
                Color32 k = c;
                k.a = glow ? (byte)255 : (byte)0;
                color = k;
                this.smooth = smooth;
                this.metal = metal;
            }

            public Paint Shade(float k)
            {
                var p = this;
                p.color = new Color32((byte)Mathf.Clamp(color.r * k, 0, 255), (byte)Mathf.Clamp(color.g * k, 0, 255), (byte)Mathf.Clamp(color.b * k, 0, 255), color.a);
                return p;
            }
        }

        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Color32> c = new List<Color32>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        /// <summary>Applied to every point added (local space of the solid -> mesh space).</summary>
        public Matrix4x4 M = Matrix4x4.identity;

        /// <summary>Second kit for decorations you can walk through (leaves, vines, grass, lights). Shares the matrix.</summary>
        public MeshKit Soft;

        public MeshKit(bool withSoft = false)
        {
            if (withSoft) Soft = new MeshKit();
        }

        public int Triangles => t.Count / 3;

        public void Tri(Vector3 a, Vector3 b, Vector3 d, Paint p)
        {
            int i = v.Count;
            v.Add(M.MultiplyPoint3x4(a));
            v.Add(M.MultiplyPoint3x4(b));
            v.Add(M.MultiplyPoint3x4(d));
            var g = new Vector2(p.smooth, p.metal);
            for (int k = 0; k < 3; k++) { c.Add(p.color); uv.Add(g); }
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        /// <summary>a, b, c, d counter-clockwise seen from outside... in Unity (left-handed) that means clockwise winding.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Paint p)
        {
            Tri(a, b, d, p);
            Tri(a, d, e, p);
        }

        public Mesh ToMesh(string name)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // ======================= solids (centered on the local origin unless noted) =======================

        /// <summary>Box resting on y = 0.</summary>
        public void Box(Vector3 size, Paint p, Paint? top = null)
        {
            float x = size.x * 0.5f, z = size.z * 0.5f, h = size.y;
            Vector3 a = new Vector3(-x, 0, -z), b = new Vector3(x, 0, -z), d = new Vector3(x, 0, z), e = new Vector3(-x, 0, z);
            Vector3 A = a + Vector3.up * h, B = b + Vector3.up * h, D = d + Vector3.up * h, E = e + Vector3.up * h;
            Quad(A, E, D, B, top ?? p.Shade(1.08f));
            Quad(a, b, d, e, p.Shade(0.7f));
            Quad(a, A, B, b, p.Shade(0.92f));
            Quad(b, B, D, d, p);
            Quad(d, D, E, e, p.Shade(0.88f));
            Quad(e, E, A, a, p.Shade(0.96f));
        }

        /// <summary>Prism / cylinder / cone from y = 0 to y = h. Radius 0 on top = cone.</summary>
        public void Prism(float r0, float r1, float h, int sides, Paint p, bool caps = true, float spin = 0f)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = (i / (float)sides) * Mathf.PI * 2f + spin, a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f + spin;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                Vector3 b0 = d0 * r0, b1 = d1 * r0, t0 = d0 * r1 + Vector3.up * h, t1 = d1 * r1 + Vector3.up * h;
                var side = p.Shade(0.86f + 0.14f * Mathf.Cos(a0 * 1.3f));
                if (r1 > 0.0001f) Quad(b0, t0, t1, b1, side);
                else Tri(b0, t0, b1, side);
                if (caps)
                {
                    Tri(Vector3.zero, b0, b1, p.Shade(0.7f));
                    if (r1 > 0.0001f) Tri(Vector3.up * h, t1, t0, p.Shade(1.08f));
                }
            }
        }

        /// <summary>Square pyramid resting on y = 0.</summary>
        public void Pyramid(float baseSize, float h, Paint p) => Prism(baseSize * 0.7071f, 0f, h, 4, p, true, Mathf.PI * 0.25f);

        /// <summary>Low-poly sphere centered on the origin.</summary>
        public void Sphere(float r, Paint p, int rings = 5, int segs = 8)
        {
            for (int i = 0; i < rings; i++)
            {
                float a0 = Mathf.PI * i / rings - Mathf.PI * 0.5f, a1 = Mathf.PI * (i + 1) / rings - Mathf.PI * 0.5f;
                for (int j = 0; j < segs; j++)
                {
                    float b0 = Mathf.PI * 2f * j / segs, b1 = Mathf.PI * 2f * (j + 1) / segs;
                    Vector3 P(float a, float b) => new Vector3(Mathf.Cos(a) * Mathf.Cos(b), Mathf.Sin(a), Mathf.Cos(a) * Mathf.Sin(b)) * r;
                    var pp = p.Shade(0.8f + 0.25f * (i / (float)rings));
                    if (i == 0) Tri(P(a0, b0), P(a1, b0), P(a1, b1), pp);
                    else if (i == rings - 1) Tri(P(a0, b0), P(a1, b0), P(a0, b1), pp);
                    else Quad(P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1), pp);
                }
            }
        }

        /// <summary>Arch: half torus standing on y = 0 across the X axis.</summary>
        public void Arch(float radius, float tube, Paint p, int segs = 12, int sides = 6)
        {
            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.PI * i / segs, a1 = Mathf.PI * (i + 1) / segs;
                for (int j = 0; j < sides; j++)
                {
                    float b0 = Mathf.PI * 2f * j / sides, b1 = Mathf.PI * 2f * (j + 1) / sides;
                    Vector3 P(float a, float b)
                    {
                        Vector3 c0 = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
                        Vector3 n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                        return c0 + (n * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b)) * tube;
                    }
                    Quad(P(a0, b0), P(a1, b0), P(a1, b1), P(a0, b1), p.Shade(0.85f + 0.15f * Mathf.Cos(b0)));
                }
            }
        }

        /// <summary>Flat double-sided leaf from the origin along +Z, drooping by 'droop' at the tip.</summary>
        public void Leaf(float length, float width, float droop, Paint p)
        {
            Vector3 a = Vector3.zero, b = new Vector3(width * 0.5f, length * 0.15f * 0f - droop * 0.2f, length * 0.45f), d = new Vector3(0, -droop, length), e = new Vector3(-width * 0.5f, -droop * 0.2f, length * 0.45f);
            b.y = -droop * 0.25f;
            Quad(a, e, d, b, p);
            Quad(a, b, d, e, p.Shade(0.8f));
        }

        /// <summary>Runs 'draw' with the matrix moved/rotated/scaled, then restores it.</summary>
        public void With(Vector3 pos, Quaternion rot, Vector3 scale, System.Action draw)
        {
            var old = M;
            var oldSoft = Soft != null ? Soft.M : Matrix4x4.identity;
            M = old * Matrix4x4.TRS(pos, rot, scale);
            if (Soft != null) Soft.M = M;
            draw();
            M = old;
            if (Soft != null) Soft.M = oldSoft;
        }

        public void With(Vector3 pos, Quaternion rot, System.Action draw) => With(pos, rot, Vector3.one, draw);
    }
}
