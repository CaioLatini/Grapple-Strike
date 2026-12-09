using System.Collections.Generic;
using UnityEngine;
using P = GrappleStrike.MeshKit.Paint;

namespace GrappleStrike
{
    /// <summary>
    /// Look of one level: colors of the playable face and of the rock, and the decorations built on the face.
    /// Decorations are drawn in face space (face at y = 0, its "up" = +Y), so they follow the island when it is upside down.
    /// </summary>
    public abstract class LapsoTheme
    {
        public abstract P Face(Vector3 c, bool topFace, System.Random r);
        public abstract P Rock(Vector3 c, float depth, System.Random r);
        protected abstract void DecorateG(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second);
        protected abstract void DecorateP(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second);

        protected bool flip; // drawing on the bottom face of a rectangular island (mirrored in Z)

        /// <summary>
        /// Decorations of one face. 'second' = the bottom face of an n0 island. 'reserved' = spots to keep free
        /// (x, z, radius), such as the spawn spots. Solid pieces go to k (they collide), the rest to k.Soft.
        /// </summary>
        public void Decorate(MeshKit k, IslandSpec s, IslandMesh.Outline o, System.Random r, bool second, List<Vector3> reserved = null)
        {
            flip = second;
            var used = reserved != null ? new List<Vector3>(reserved) : new List<Vector3>();
            if (s.size == IslandSize.G) DecorateG(k, o, r, used, second);
            else DecorateP(k, o, r, used, second);
            flip = false;
        }

        /// <summary>Face point (x, z of the contour) to face space.</summary>
        protected Vector3 At(Vector2 p, float y = 0f) => new Vector3(p.x, y, flip ? -p.y : p.y);

        protected static float Rf(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
        protected static Quaternion Yaw(float deg) => Quaternion.Euler(0f, deg, 0f);
        protected static Quaternion Yaw(System.Random r) => Quaternion.Euler(0f, Rf(r, 0f, 360f), 0f);

        protected static P Jitter(P p, System.Random r, float amount = 0.08f) => p.Shade(1f + Rf(r, -amount, amount));

        protected static bool Near(List<Vector3> used, Vector2 p, float gap)
        {
            foreach (var u in used) if ((new Vector2(u.x, u.y) - p).magnitude < gap + u.z) return true;
            return false;
        }
    }

    // =====================================================================================================
    /// <summary>n1 — selva / egípcio: arenito, pirâmide em degraus, obeliscos, colunas, palmeiras e cipós.</summary>
    public class ThemeJungle : LapsoTheme
    {
        static readonly P Sand = new P(new Color(0.84f, 0.71f, 0.48f));
        static readonly P Grass = new P(new Color(0.36f, 0.56f, 0.22f));
        static readonly P Stone = new P(new Color(0.80f, 0.64f, 0.40f));
        static readonly P StoneDark = new P(new Color(0.60f, 0.45f, 0.27f));
        static readonly P Moss = new P(new Color(0.30f, 0.46f, 0.19f));
        static readonly P Gold = new P(new Color(1f, 0.78f, 0.25f), 0.7f, 0.9f);
        static readonly P Trunk = new P(new Color(0.46f, 0.32f, 0.18f));
        static readonly P Leaf = new P(new Color(0.20f, 0.55f, 0.20f));
        static readonly P LeafDark = new P(new Color(0.14f, 0.42f, 0.16f));
        static readonly P Vine = new P(new Color(0.18f, 0.40f, 0.14f));
        static readonly P Door = new P(new Color(0.12f, 0.09f, 0.06f));

        public override P Face(Vector3 c, bool top, System.Random r)
        {
            float g = IslandMesh.Fbm(c * 0.07f, 11);
            return Jitter(g > 0.56f ? Grass : g > 0.5f ? Sand.Shade(0.86f) : Sand, r, 0.06f);
        }

        public override P Rock(Vector3 c, float depth, System.Random r)
        {
            if (depth < 0.12f && IslandMesh.Noise(c * 0.3f, 3) > 0.45f) return Jitter(Moss, r);
            float band = Mathf.Sin(c.y * 1.6f + IslandMesh.Noise(c * 0.15f, 9) * 3f);
            var p = band > 0.2f ? Stone : StoneDark;
            return Jitter(p.Shade(1f - 0.35f * depth), r, 0.1f);
        }

        protected override void DecorateG(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second)
        {
            used.Add(new Vector3(0f, 0f, 12f));
            // stepped pyramid with a golden capstone and a dark door
            for (int i = 0; i < 5; i++)
            {
                float size = 20f - i * 3.6f;
                k.With(At(Vector2.zero, i * 2.2f), Yaw(0f), () => k.Box(new Vector3(size, 2.2f, size), Jitter(Stone, r, 0.04f), Stone.Shade(1.1f)));
            }
            k.With(At(Vector2.zero, 11f), Yaw(45f), () => k.Pyramid(3.6f, 2.6f, Gold));
            k.With(At(new Vector2(0f, 9.6f)), Yaw(0f), () => k.Box(new Vector3(2.4f, 3f, 1f), Door));

            for (int i = 0; i < 4; i++)
            {
                float a = (22.5f + i * 90f) * Mathf.Deg2Rad; // beside the pyramid's faces, clear of its corners
                Obelisk(k, new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 16f, r, 1f);
                used.Add(new Vector3(Mathf.Cos(a) * 16f, Mathf.Sin(a) * 16f, 2.5f));
            }
            for (int i = 0; i < 9; i++)
            {
                float a = (i / 9f) * Mathf.PI * 2f + 0.2f;
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (o.RadiusAt(a) * 0.62f);
                if (Near(used, p, 1.8f)) continue; // keep spawn spots free
                Column(k, p, r, i % 3 == 1 ? Rf(r, 1.5f, 3.5f) : Rf(r, 5f, 7f));
                used.Add(new Vector3(p.x, p.y, 1.5f));
            }
            for (int i = 0; i < 12; i++) if (IslandMesh.Spot(o, r, 0.7f, 0.9f, 4f, used, out var p)) Palm(k, p, r, Rf(r, 6f, 9f));
            for (int i = 0; i < 26; i++) if (IslandMesh.Spot(o, r, 0.3f, 0.95f, 1.5f, used, out var p)) Bush(k.Soft, p, r);
            Vines(k.Soft, o, r, 14);
        }

        protected override void DecorateP(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second)
        {
            int n = r.Next(1, 4);
            for (int i = 0; i < n; i++)
            {
                if (!IslandMesh.Spot(o, r, 0f, 0.55f, 3.5f, used, out var p)) continue;
                switch (r.Next(5))
                {
                    case 0: Palm(k, p, r, Rf(r, 4f, 6f)); break;
                    case 1:
                        for (int t = 0; t < 3; t++) { float s = 4.5f - t * 1.3f; k.With(At(p, t * 1.1f), Yaw(0f), () => k.Box(new Vector3(s, 1.1f, s), Jitter(Stone, r, 0.05f))); }
                        k.With(At(p, 3.3f), Yaw(45f), () => k.Pyramid(1.4f, 1f, Gold));
                        break;
                    case 2: Obelisk(k, p, r, 0.6f); break;
                    case 3: Column(k, p, r, Rf(r, 2f, 4.5f)); Column(k, p + new Vector2(2.2f, 0.6f), r, Rf(r, 1f, 4.5f)); break;
                    default: // sphinx-like statue: body and head blocks
                        k.With(At(p), Yaw(r), () =>
                        {
                            k.Box(new Vector3(1.6f, 1.2f, 3.4f), Jitter(Stone, r, 0.04f));
                            k.With(new Vector3(0f, 1.2f, 1.1f), Quaternion.identity, () => k.Box(new Vector3(1.1f, 1.3f, 1.1f), Stone.Shade(1.05f)));
                            k.With(new Vector3(0f, 2.5f, 1.1f), Quaternion.identity, () => k.Box(new Vector3(1.3f, 0.3f, 1.2f), Gold));
                        });
                        break;
                }
            }
            for (int i = 0; i < 4; i++) if (IslandMesh.Spot(o, r, 0.2f, 0.85f, 1f, used, out var p)) Bush(k.Soft, p, r);
            Vines(k.Soft, o, r, 4);
        }

        void Obelisk(MeshKit k, Vector2 p, System.Random r, float s)
        {
            k.With(At(p), Yaw(r), new Vector3(s, s, s), () =>
            {
                k.Box(new Vector3(2.2f, 0.8f, 2.2f), StoneDark);
                k.With(new Vector3(0f, 0.8f, 0f), Quaternion.Euler(0f, 45f, 0f), () => k.Prism(0.95f, 0.6f, 8f, 4, Jitter(Stone, r, 0.04f)));
                k.With(new Vector3(0f, 8.8f, 0f), Quaternion.identity, () => k.Pyramid(0.85f, 1.1f, Gold));
            });
        }

        void Column(MeshKit k, Vector2 p, System.Random r, float h)
        {
            k.With(At(p), Yaw(r), () =>
            {
                k.Box(new Vector3(1.8f, 0.4f, 1.8f), StoneDark);
                k.With(new Vector3(0f, 0.4f, 0f), Quaternion.identity, () => k.Prism(0.62f, 0.55f, h, 8, Jitter(Stone, r, 0.05f)));
                if (h > 4f) k.With(new Vector3(0f, 0.4f + h, 0f), Quaternion.identity, () => k.Box(new Vector3(1.7f, 0.5f, 1.7f), Stone.Shade(1.05f)));
            });
        }

        void Palm(MeshKit k, Vector2 p, System.Random r, float h)
        {
            k.With(At(p), Yaw(r), () =>
            {
                Vector3 pos = Vector3.zero;
                Quaternion rot = Quaternion.identity;
                float lean = Rf(r, 4f, 9f);
                for (int s = 0; s < 5; s++)
                {
                    float seg = h / 5f, rad = Mathf.Lerp(0.38f, 0.22f, s / 4f);
                    var pp = pos; var rr = rot;
                    k.With(pp, rr, () => k.Prism(rad, rad * 0.9f, seg, 6, Jitter(Trunk, r, 0.08f)));
                    pos += rot * (Vector3.up * seg);
                    rot *= Quaternion.Euler(lean, 0f, 0f);
                }
                var top = pos;
                for (int l = 0; l < 7; l++)
                {
                    var a = l * (360f / 7f) + Rf(r, -10f, 10f);
                    k.With(top, Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(-12f, 0f, 0f), () => k.Soft.Leaf(Rf(r, 3.5f, 4.6f), 1.3f, Rf(r, 1.2f, 2f), l % 2 == 0 ? Leaf : LeafDark));
                }
                k.With(top + Vector3.down * 0.2f, Quaternion.identity, () => k.Sphere(0.45f, Trunk.Shade(0.8f), 3, 6));
            });
        }

        void Bush(MeshKit k, Vector2 p, System.Random r)
        {
            float s = Rf(r, 0.6f, 1.4f);
            k.With(At(p), Yaw(r), new Vector3(s, s, s), () =>
            {
                k.Prism(0.9f, 0f, 1.6f, 5, Jitter(Leaf, r, 0.12f));
                k.With(new Vector3(0.7f, 0f, 0.3f), Quaternion.identity, () => k.Prism(0.6f, 0f, 1.1f, 5, LeafDark));
            });
        }

        /// <summary>Vines hanging from the edge down the cliff.</summary>
        void Vines(MeshKit k, IslandMesh.Outline o, System.Random r, int count)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f;
                Vector2 e = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (o.RadiusAt(a) * 1.01f);
                Vector3 pos = At(e, 0.05f), outDir = new Vector3(Mathf.Cos(a), 0f, flip ? -Mathf.Sin(a) : Mathf.Sin(a));
                int segs = r.Next(3, 7);
                for (int s = 0; s < segs; s++)
                {
                    float len = Rf(r, 0.9f, 1.6f);
                    Vector3 dir = (Vector3.down + outDir * (s == 0 ? 0.6f : Rf(r, -0.15f, 0.2f))).normalized;
                    var pp = pos;
                    k.With(pp, Quaternion.FromToRotation(Vector3.up, dir), () => k.Box(new Vector3(0.22f, len, 0.22f), Jitter(Vine, r, 0.12f)));
                    if (r.NextDouble() < 0.5) k.With(pp + dir * len * 0.5f, Yaw(r), () => k.Leaf(0.8f, 0.5f, 0.3f, Leaf));
                    pos += dir * len;
                }
            }
        }
    }

    // =====================================================================================================
    /// <summary>n0 — espacial: placas de metal nas duas faces, domo, radar, antenas, painéis solares e propulsores.</summary>
    public class ThemeSpace : LapsoTheme
    {
        static readonly P Seam = new P(new Color(0.24f, 0.26f, 0.31f), 0.45f, 0.6f);
        static readonly P Hull = new P(new Color(0.66f, 0.70f, 0.76f), 0.55f, 0.75f);
        static readonly P HullB = new P(new Color(0.55f, 0.59f, 0.66f), 0.5f, 0.75f);
        static readonly P DarkMetal = new P(new Color(0.22f, 0.24f, 0.29f), 0.5f, 0.7f);
        static readonly P White = new P(new Color(0.9f, 0.92f, 0.95f), 0.4f, 0.1f);
        static readonly P Solar = new P(new Color(0.12f, 0.22f, 0.52f), 0.85f, 0.4f);
        static readonly P Hazard = new P(new Color(0.95f, 0.75f, 0.12f), 0.3f, 0.1f);
        static readonly P Rock0 = new P(new Color(0.37f, 0.39f, 0.45f), 0.2f, 0.15f);
        static readonly P Glass = new P(new Color(0.45f, 0.75f, 1f), 0.95f, 0.1f, true);
        static readonly P Red = new P(new Color(1f, 0.16f, 0.12f), 0.5f, 0f, true);
        static readonly P Cyan = new P(new Color(0.2f, 0.9f, 1f), 0.5f, 0f, true);
        static readonly P Flame = new P(new Color(1f, 0.55f, 0.15f), 0.5f, 0f, true);

        public override P Face(Vector3 c, bool top, System.Random r) => Jitter(Seam, r, 0.05f);

        public override P Rock(Vector3 c, float depth, System.Random r)
        {
            float n = IslandMesh.Noise(c * 0.25f, 21);
            var p = n > 0.7f ? Rock0.Shade(0.6f) : Rock0;
            if (IslandMesh.Noise(c * 0.9f, 23) > 0.86f) p = Hull.Shade(0.8f);
            return Jitter(p.Shade(1f - 0.3f * depth), r, 0.1f);
        }

        void Panels(MeshKit k, IslandMesh.Outline o, System.Random r, float cell)
        {
            int n = Mathf.CeilToInt(o.MinRadius * 1.6f / cell) + 2;
            for (int i = -n; i <= n; i++)
                for (int j = -n; j <= n; j++)
                {
                    var p = new Vector2(i * cell, j * cell);
                    if (!o.Inside(p + new Vector2(cell, cell) * 0.5f, 0.92f) || !o.Inside(p - new Vector2(cell, cell) * 0.5f, 0.92f)) continue;
                    var paint = ((i + j) & 1) == 0 ? Hull : HullB;
                    if (r.NextDouble() < 0.04) paint = Hazard;
                    k.With(At(p), Quaternion.identity, () => k.Box(new Vector3(cell - 0.25f, 0.16f, cell - 0.25f), Jitter(paint, r, 0.04f)));
                }
        }

        protected override void DecorateG(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second)
        {
            Panels(k, o, r, 4f);
            if (!second)
            {
                // habitat dome with a lit ring
                var dome = new Vector2(8f, -6f);
                k.With(At(dome, 0.15f), Quaternion.identity, () =>
                {
                    k.Prism(8.2f, 8.2f, 0.8f, 16, DarkMetal);
                    k.With(new Vector3(0f, 0.8f, 0f), Quaternion.identity, () => k.Sphere(7.2f, Glass, 6, 14));
                });
                used.Add(new Vector3(dome.x, dome.y, 9f));
                Dish(k, new Vector2(-12f, -9f), r, 1.4f); used.Add(new Vector3(-12f, -9f, 5f));
                // landing pad: ring of cyan lights around an H
                var pad = new Vector2(-9f, 11f);
                for (int i = 0; i < 16; i++)
                {
                    float a = i / 16f * Mathf.PI * 2f;
                    k.With(At(pad + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 7f, 0.16f), Yaw(-a * Mathf.Rad2Deg), () => k.Soft.Box(new Vector3(0.5f, 0.12f, 1.4f), Cyan));
                }
                k.With(At(pad + new Vector2(-1.6f, 0f), 0.16f), Quaternion.identity, () => k.Soft.Box(new Vector3(0.7f, 0.1f, 4.4f), White));
                k.With(At(pad + new Vector2(1.6f, 0f), 0.16f), Quaternion.identity, () => k.Soft.Box(new Vector3(0.7f, 0.1f, 4.4f), White));
                k.With(At(pad, 0.16f), Quaternion.identity, () => k.Soft.Box(new Vector3(2.6f, 0.1f, 0.7f), White));
                used.Add(new Vector3(pad.x, pad.y, 8f));
                for (int i = 0; i < 2; i++) SolarRow(k, new Vector2(14f, 10f + i * 5f), r);
                used.Add(new Vector3(14f, 12.5f, 8f));
                for (int i = 0; i < 4; i++) if (IslandMesh.Spot(o, r, 0.4f, 0.85f, 4f, used, out var p)) Antenna(k, p, r, Rf(r, 7f, 12f));
                for (int i = 0; i < 6; i++) if (IslandMesh.Spot(o, r, 0.2f, 0.85f, 3f, used, out var p)) Crates(k, p, r);
            }
            else
            {
                // underside: engines, antenna arrays and panels hanging toward the void
                for (int i = 0; i < 3; i++)
                {
                    float a = (i / 3f) * Mathf.PI * 2f + 0.5f;
                    var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 12f;
                    Thruster(k, p, 2.6f); used.Add(new Vector3(p.x, p.y, 4f));
                }
                for (int i = 0; i < 5; i++) if (IslandMesh.Spot(o, r, 0.3f, 0.85f, 4f, used, out var p)) Antenna(k, p, r, Rf(r, 5f, 9f));
                for (int i = 0; i < 2; i++) if (IslandMesh.Spot(o, r, 0.3f, 0.7f, 8f, used, out var p)) SolarRow(k, p, r);
                Dish(k, Vector2.zero, r, 1f);
            }
        }

        protected override void DecorateP(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second)
        {
            Panels(k, o, r, 2.5f);
            int n = r.Next(1, 3);
            for (int i = 0; i < n; i++)
            {
                if (!IslandMesh.Spot(o, r, 0f, 0.55f, 3f, used, out var p)) continue;
                switch (r.Next(second ? 3 : 4))
                {
                    case 0: Antenna(k, p, r, Rf(r, 3f, 6f)); break;
                    case 1: if (second) Thruster(k, p, 1.3f); else Dish(k, p, r, 0.6f); break;
                    case 2: Crates(k, p, r); break;
                    default: SolarRow(k, p, r, 2); break;
                }
            }
        }

        void Antenna(MeshKit k, Vector2 p, System.Random r, float h)
        {
            k.With(At(p, 0.16f), Yaw(r), () =>
            {
                k.Box(new Vector3(1.2f, 0.5f, 1.2f), DarkMetal);
                k.Prism(0.14f, 0.1f, h, 5, Hull);
                k.With(new Vector3(0f, h * 0.6f, 0f), Quaternion.identity, () => k.Box(new Vector3(1.6f, 0.1f, 0.1f), Hull));
                k.With(new Vector3(0f, h, 0f), Quaternion.identity, () => k.Sphere(0.3f, Red, 3, 6));
            });
        }

        void Dish(MeshKit k, Vector2 p, System.Random r, float s)
        {
            k.With(At(p, 0.16f), Yaw(r), new Vector3(s, s, s), () =>
            {
                k.Prism(0.9f, 0.6f, 3.5f, 6, DarkMetal);
                k.With(new Vector3(0f, 3.5f, 0f), Quaternion.Euler(35f, 0f, 0f), () =>
                {
                    k.With(new Vector3(0f, 1.6f, 0f), Quaternion.Euler(180f, 0f, 0f), () => k.Prism(3.2f, 0.3f, 1.6f, 12, White, true));
                    k.With(new Vector3(0f, 0.05f, 0f), Quaternion.identity, () => k.Prism(0.3f, 3.1f, 1.5f, 12, White.Shade(1.1f), false)); // inside of the dish
                    k.Prism(0.08f, 0.05f, 2.6f, 4, Hull);
                    k.With(new Vector3(0f, 2.6f, 0f), Quaternion.identity, () => k.Sphere(0.2f, Cyan, 2, 5));
                });
            });
        }

        void SolarRow(MeshKit k, Vector2 p, System.Random r, int panels = 4)
        {
            k.With(At(p, 0.16f), Yaw(flip ? 180f : 0f), () =>
            {
                for (int i = 0; i < panels; i++)
                {
                    var x = (i - (panels - 1) * 0.5f) * 2.7f;
                    k.With(new Vector3(x, 0f, 0f), Quaternion.identity, () =>
                    {
                        k.Prism(0.1f, 0.1f, 1.4f, 4, DarkMetal);
                        k.With(new Vector3(0f, 1.4f, 0f), Quaternion.Euler(28f, 0f, 0f), () => k.Box(new Vector3(2.5f, 0.1f, 2.1f), Solar));
                    });
                }
            });
        }

        void Crates(MeshKit k, Vector2 p, System.Random r)
        {
            int n = r.Next(2, 5);
            for (int i = 0; i < n; i++)
            {
                var off = new Vector2(Rf(r, -1.3f, 1.3f), Rf(r, -1.3f, 1.3f));
                float s = Rf(r, 0.9f, 1.4f);
                var paint = r.NextDouble() < 0.3 ? Hazard : r.NextDouble() < 0.5 ? White : HullB;
                k.With(At(p + off, 0.16f + (i >= 3 ? 1.4f : 0f)), Yaw(r), () => k.Box(new Vector3(s, s, s), paint));
            }
        }

        void Thruster(MeshKit k, Vector2 p, float rad)
        {
            k.With(At(p, 0.16f), Quaternion.identity, () =>
            {
                k.Prism(rad * 0.7f, rad, rad * 1.4f, 10, DarkMetal, false);
                k.With(new Vector3(0f, rad * 1.4f, 0f), Quaternion.identity, () => k.Prism(rad * 0.82f, rad * 0.82f, 0.05f, 10, Flame));
                k.Prism(rad * 0.75f, rad * 0.75f, 0.1f, 10, DarkMetal);
            });
        }
    }

    // =====================================================================================================
    /// <summary>n-1 — hyperpop / hi-tech: piso preto brilhante, grade e bordas em neon, arcos, torres cromadas e cristais.</summary>
    public class ThemeHyperpop : LapsoTheme
    {
        static readonly P Floor0 = new P(new Color(0.07f, 0.06f, 0.10f), 0.9f, 0.2f);
        static readonly P Floor1 = new P(new Color(0.22f, 0.11f, 0.32f), 0.9f, 0.2f);
        static readonly P Rock0 = new P(new Color(0.23f, 0.13f, 0.33f), 0.35f, 0.1f);
        static readonly P Chrome = new P(new Color(0.85f, 0.86f, 0.95f), 0.95f, 1f);
        static readonly P Black = new P(new Color(0.05f, 0.05f, 0.07f), 0.95f, 0.5f);
        static readonly P Lilac = new P(new Color(0.78f, 0.62f, 1f), 0.6f, 0f, true);
        static readonly P Pink = new P(new Color(1f, 0.22f, 0.78f), 0.5f, 0f, true);
        static readonly P Cyan = new P(new Color(0.12f, 0.95f, 1f), 0.5f, 0f, true);
        static readonly P Acid = new P(new Color(0.9f, 1f, 0.2f), 0.5f, 0f, true);

        static P Neon(int i) => i % 3 == 0 ? Pink : i % 3 == 1 ? Cyan : Acid;

        public override P Face(Vector3 c, bool top, System.Random r)
        {
            bool odd = ((Mathf.FloorToInt(c.x / 4f) + Mathf.FloorToInt(c.z / 4f)) & 1) == 1;
            return odd && c.magnitude < 14f ? Floor1 : Floor0;
        }

        public override P Rock(Vector3 c, float depth, System.Random r)
        {
            float v = IslandMesh.Noise(c * 0.35f, 41);
            if (v > 0.74f) return v > 0.8f ? Cyan : Pink; // glowing veins in the rock
            return Jitter(Rock0.Shade(1f - 0.45f * depth), r, 0.1f);
        }

        void Grid(MeshKit k, IslandMesh.Outline o, float step)
        {
            int n = Mathf.CeilToInt(o.MinRadius * 1.6f / step) + 2;
            for (int axis = 0; axis < 2; axis++)
                for (int i = -n; i <= n; i++)
                    for (int s = -n * 3; s < n * 3; s++)
                    {
                        float seg = step / 3f;
                        var a = axis == 0 ? new Vector2(i * step, s * seg) : new Vector2(s * seg, i * step);
                        var b = a + (axis == 0 ? new Vector2(0f, seg) : new Vector2(seg, 0f));
                        if (!o.Inside(a, 0.93f) || !o.Inside(b, 0.93f)) continue;
                        var mid = (a + b) * 0.5f;
                        k.With(At(mid, 0f), Yaw(axis == 0 ? 0f : 90f), () => k.Box(new Vector3(0.14f, 0.05f, seg), (i & 1) == 0 ? Cyan : Pink));
                    }
        }

        void Rim(MeshKit k, IslandMesh.Outline o, P paint, float h)
        {
            var pts = o.pts;
            for (int i = 0; i < pts.Length; i++)
            {
                Vector2 a = pts[i] * 0.975f, b = pts[(i + 1) % pts.Length] * 0.975f;
                Vector3 A = At(a), B = At(b);
                k.With((A + B) * 0.5f, Quaternion.LookRotation(B - A), () => k.Box(new Vector3(0.3f, h, (B - A).magnitude), paint));
            }
        }

        protected override void DecorateG(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second)
        {
            Grid(k.Soft, o, 6f);
            Rim(k.Soft, o, Pink, 0.35f);
            // central monolith with neon bands
            k.With(At(Vector2.zero), Yaw(20f), () =>
            {
                k.Box(new Vector3(4f, 18f, 4f), Black);
                for (int i = 0; i < 5; i++) k.With(new Vector3(0f, 2.5f + i * 3.2f, 0f), Quaternion.identity, () => k.Box(new Vector3(4.12f, 0.3f, 4.12f), Neon(i)));
            });
            used.Add(new Vector3(0f, 0f, 5f));
            for (int i = 0; i < 3; i++)
            {
                float a = (i / 3f) * Mathf.PI * 2f + 0.4f;
                var p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 13f;
                var pi = Neon(i);
                k.With(At(p), Yaw(-a * Mathf.Rad2Deg), () => k.Arch(6f, 0.45f, pi, 14, 6));
                used.Add(new Vector3(p.x, p.y, 6f));
            }
            for (int i = 0; i < 5; i++) if (IslandMesh.Spot(o, r, 0.45f, 0.85f, 5f, used, out var p)) Spire(k, p, r, Rf(r, 9f, 16f));
            for (int i = 0; i < 5; i++) if (IslandMesh.Spot(o, r, 0.3f, 0.85f, 4f, used, out var p)) Cubes(k, p, r, r.Next(2, 5));
            for (int i = 0; i < 3; i++) if (IslandMesh.Spot(o, r, 0.3f, 0.8f, 4f, used, out var p)) Holo(k, p, r);
            for (int i = 0; i < 2; i++) if (IslandMesh.Spot(o, r, 0.4f, 0.85f, 4f, used, out var p)) Speaker(k, p, r);
        }

        protected override void DecorateP(MeshKit k, IslandMesh.Outline o, System.Random r, List<Vector3> used, bool second)
        {
            Rim(k.Soft, o, Neon(r.Next(3)), 0.25f);
            int n = r.Next(1, 3);
            for (int i = 0; i < n; i++)
            {
                if (!IslandMesh.Spot(o, r, 0f, 0.5f, 3f, used, out var p)) continue;
                switch (r.Next(5))
                {
                    case 0: Crystals(k, p, r); break;
                    case 1: Cubes(k, p, r, r.Next(1, 4)); break;
                    case 2: Spire(k, p, r, Rf(r, 5f, 9f)); break;
                    case 3: { var pi = Neon(r.Next(3)); k.With(At(p), Yaw(r), () => k.Arch(3f, 0.3f, pi, 10, 5)); break; }
                    default: Holo(k, p, r); break;
                }
            }
        }

        void Spire(MeshKit k, Vector2 p, System.Random r, float h)
        {
            k.With(At(p), Yaw(r), () =>
            {
                k.Prism(1.3f, 0f, h, 6, Chrome);
                for (int i = 1; i <= 3; i++)
                {
                    float y = h * i * 0.22f, rad = 1.3f * (1f - y / h) + 0.12f;
                    k.With(new Vector3(0f, y, 0f), Quaternion.identity, () => k.Prism(rad, rad, 0.25f, 6, Neon(i)));
                }
            });
        }

        void Cubes(MeshKit k, Vector2 p, System.Random r, int n)
        {
            float y = 0f;
            for (int i = 0; i < n; i++)
            {
                float s = Rf(r, 1.1f, 2.2f) * (1f - i * 0.15f);
                var paint = r.NextDouble() < 0.5 ? Neon(r.Next(3)) : Chrome;
                float yy = y;
                k.With(At(p, yy), Yaw(r), () => k.Box(new Vector3(s, s, s), paint));
                y += s;
            }
        }

        void Holo(MeshKit k, Vector2 p, System.Random r)
        {
            k.With(At(p), Quaternion.identity, () =>
            {
                k.Prism(0.9f, 0.6f, 1.2f, 8, Black);
                k.With(new Vector3(0f, 1.2f, 0f), Quaternion.identity, () => k.Prism(0.62f, 0.62f, 0.1f, 8, Cyan));
                k.With(new Vector3(0f, 3.4f, 0f), Quaternion.identity, () => k.Sphere(1.7f, Lilac, 4, 8));
            });
        }

        void Speaker(MeshKit k, Vector2 p, System.Random r)
        {
            k.With(At(p), Yaw(r), () =>
            {
                k.Box(new Vector3(2.6f, 5f, 2f), Black);
                for (int i = 0; i < 2; i++)
                    k.With(new Vector3(0f, 1.4f + i * 2.2f, 1.01f), Quaternion.Euler(90f, 0f, 0f), () => k.Prism(0.85f, 0.85f, 0.06f, 12, i == 0 ? Pink : Cyan));
            });
        }

        void Crystals(MeshKit k, Vector2 p, System.Random r)
        {
            int n = r.Next(3, 7);
            for (int i = 0; i < n; i++)
            {
                float h = Rf(r, 1.5f, 4.5f), rad = Rf(r, 0.3f, 0.7f);
                var tilt = Quaternion.Euler(Rf(r, -25f, 25f), Rf(r, 0f, 360f), Rf(r, -25f, 25f));
                var paint = Neon(r.Next(3));
                k.With(At(p + new Vector2(Rf(r, -0.8f, 0.8f), Rf(r, -0.8f, 0.8f))), tilt, () =>
                {
                    k.Prism(rad, rad, h * 0.75f, 6, paint, false);
                    k.With(new Vector3(0f, h * 0.75f, 0f), Quaternion.identity, () => k.Prism(rad, 0f, h * 0.25f, 6, paint, false));
                });
            }
        }
    }
}
