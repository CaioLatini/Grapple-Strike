using System.Collections.Generic;
using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Vilarejo Muralha — a town of narrow alleys inside an immense round wall (40 m). Houses of 2 to 4 floors (solid:
    /// they cannot be entered, but every roof can be reached with the hook), a main avenue from gate to gate, a cross
    /// street in each half, a lane along the wall and, in the middle, the clock tower: a keep you can enter, with ramps
    /// up five floors to the clock room and the belfry. Conquest: A and C are the squares by the gates, B is the
    /// tower hall. Mirrored across x = 0 (the houses are generated from a fixed seed, the same on both halves).
    /// </summary>
    public static class MapVilarejo
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(34f, -48f, 0f),
            sunColor = new Color(1f, 0.9f, 0.76f),
            sunIntensity = 1.15f,
            ambSky = new Color(0.58f, 0.64f, 0.76f),
            ambEquator = new Color(0.56f, 0.54f, 0.5f),
            ambGround = new Color(0.32f, 0.29f, 0.25f),
            fog = new Color(0.72f, 0.74f, 0.78f),
            fogDensity = 0.004f,
            skyTint = new Color(0.5f, 0.56f, 0.72f),
            skyGround = new Color(0.45f, 0.42f, 0.4f),
            clouds = 0.6f,
            killY = -10f,
            camPos = new Vector3(-70f, 46f, -62f),
            camLook = new Vector3(0f, 12f, 0f),
            flyCenter = new Vector3(0f, 10f, 0f), flyRX = 58f, flyRZ = 58f, flyHeight = 36f,  // inside the wall, over the roofs
            thumbPos = new Vector3(-30f, 21f, -24f), thumbLook = new Vector3(0f, 25f, 0f),    // the clock tower
        };

        public const float WallR = 88f, WallT = 7f, WallH = 40f;
        /// <summary>Houses stay between these radii: the plaza around the tower and the lane along the wall are open.</summary>
        const float PlazaR = 27f, LaneR = 73.5f;

        public static void Build(MapBuilder b)
        {
            // the town stands on a rock outcrop: the ground ends a few meters outside the wall, then a cliff down to the
            // fields far below (falling off kills 10 m below the town). No invisible walls.
            b.Cyl("cobble", new Vector3(0f, -0.5f, 0f), WallR + 8f, 1f);
            b.Cyl("rock_grey", new Vector3(0f, -15.5f, 0f), WallR + 7.6f, 29f);
            Decor(b.Box("grass", new Vector3(0f, -30.5f, 0f), new Vector3(900f, 1f, 900f)));
            Wall(b);

            // paving: plaza, avenue and the north-south street
            b.Cyl("stone", new Vector3(0f, 0.02f, 0f), PlazaR, 0.04f);
            Trim(b, "cobble_dark", new Vector3(0f, 0.03f, 0f), new Vector3(2f * (WallR - WallT * 0.5f), 0.04f, 8f));
            Trim(b, "cobble_dark", new Vector3(0f, 0.03f, 0f), new Vector3(8f, 0.04f, 2f * (WallR - WallT * 0.5f)));

            ClockTower(b);
            Zone(b, 1, new Vector3(0f, 0.05f, 0f), 5.4f, 5f);
            b.Mirror(Side);
        }

        // ======================= the wall =======================

        static void Wall(MapBuilder b)
        {
            const int N = 32;
            float len = 2f * WallR * Mathf.Tan(Mathf.PI / N) + 0.8f;
            for (int i = 0; i < N; i++)
            {
                float a = (i + 0.5f) * 360f / N;
                Vector3 dir = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad), 0f, Mathf.Cos(a * Mathf.Deg2Rad));
                b.Box("wall_stone", dir * WallR + Vector3.up * (WallH * 0.5f), new Vector3(len, WallH, WallT), a);
                // a steep slate roof over the wall walk: too steep to stand on, you slide off (inward or outward)
                for (int k = -1; k <= 1; k += 2)
                    b.BoxR("roof_slate", dir * (WallR + k * WallT * 0.25f) + Vector3.up * (WallH + WallT * 0.25f * 1.43f),
                        new Vector3(len, 0.4f, WallT * 0.5f / Mathf.Cos(55f * Mathf.Deg2Rad) + 0.3f), Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(k * 55f, 0f, 0f));
                Trim(b, "stone_dark", dir * (WallR - WallT * 0.5f - 0.1f) + Vector3.up * 1.2f, new Vector3(len, 2.4f, 0.4f), a); // plinth

                // arrow slits high on the inside
                Trim(b, "window_dark", dir * (WallR - WallT * 0.5f - 0.06f) + Vector3.up * 30f, new Vector3(0.7f, 3f, 0.12f), a);
            }
            // round towers in the wall
            for (int i = 0; i < 8; i++)
            {
                float a = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * WallR;
                b.Cyl("wall_stone", p + Vector3.up * 23f, 7.5f, 46f);
                b.Cyl("stone_dark", p + Vector3.up * 46.6f, 8.2f, 1.2f);
                b.Cyl("roof_slate", p + Vector3.up * 49f, 6.5f, 3.6f);
                b.Cyl("roof_slate", p + Vector3.up * 52.5f, 4f, 3.4f);
                b.Cyl("roof_slate", p + Vector3.up * 55.5f, 1.8f, 2.6f);

            }
            // the two gates (closed): huge wooden doors under a stone arch
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * (WallR - WallT * 0.5f - 0.3f);
                b.Box("wood_dark", new Vector3(x, 8f, 0f), new Vector3(0.6f, 16f, 11f));
                for (int k = -2; k <= 2; k++) Trim(b, "metal", new Vector3(x - s * 0.34f, 8f, k * 2.2f), new Vector3(0.1f, 16f, 0.25f));
                b.Box("stone_dark", new Vector3(x - s * 0.4f, 17f, 0f), new Vector3(1.4f, 2f, 14f));
                b.Box("stone_dark", new Vector3(x - s * 0.4f, 8.5f, 6.4f), new Vector3(1.4f, 17f, 1.8f));
                b.Box("stone_dark", new Vector3(x - s * 0.4f, 8.5f, -6.4f), new Vector3(1.4f, 17f, 1.8f));
            }
        }

        // ======================= clock tower =======================

        const float TH = 6f; // floor height inside the tower

        static void ClockTower(MapBuilder b)
        {
            const float h = 8f, t = 1f;
            float top = TH * 5f; // 30: belfry floor
            for (int f = 0; f < 5; f++)
            {
                float y0 = f * TH, y1 = y0 + TH;
                bool ground = f == 0, clock = f == 4;
                var holesZ = new List<Hole>();
                var holesX = new List<Hole>();
                if (ground)
                {
                    holesZ.Add(Door(0f, 3.4f, 4.4f));
                    holesX.Add(Door(0f, 3.4f, 4.4f));
                }
                else if (!clock)
                {
                    holesZ.Add(Window(-4f, 1.4f, y0 + 1.5f, y0 + 4f)); holesZ.Add(Window(4f, 1.4f, y0 + 1.5f, y0 + 4f));
                    holesX.Add(Window(-4f, 1.4f, y0 + 1.5f, y0 + 4f)); holesX.Add(Window(4f, 1.4f, y0 + 1.5f, y0 + 4f));
                }
                else
                {
                    holesZ.Add(Window(-5.6f, 0.9f, y0 + 1.5f, y0 + 3.4f)); holesZ.Add(Window(5.6f, 0.9f, y0 + 1.5f, y0 + 3.4f));
                    holesX.Add(Window(-5.6f, 0.9f, y0 + 1.5f, y0 + 3.4f)); holesX.Add(Window(5.6f, 0.9f, y0 + 1.5f, y0 + 3.4f));
                }
                WallZ(b, "wall_stone", h - t * 0.5f, -h, h, y0, y1, t, holesZ.ToArray());
                WallZ(b, "wall_stone", -h + t * 0.5f, -h, h, y0, y1, t, holesZ.ToArray());
                WallX(b, "wall_stone", h - t * 0.5f, -h + t, h - t, y0, y1, t, holesX.ToArray());
                WallX(b, "wall_stone", -h + t * 0.5f, -h + t, h - t, y0, y1, t, holesX.ToArray());
                // stone band around the outside at each floor (a ring: a full slab here used to hide the stair holes)
                for (int k = 0; k < 4; k++)
                {
                    Quaternion qb = Quaternion.Euler(0f, k * 90f, 0f);
                    Trim(b, "stone_dark", qb * new Vector3(0f, y0 + 0.2f, h), new Vector3(2f * h + 0.3f, 0.4f, 0.3f), k * 90f);
                }

                // floor above, with the hole of the ramp that climbs to it
                float fy = y1;
                bool odd = f % 2 == 0; // ramps alternate between the south and the north wall
                float rz = odd ? -5.8f : 5.8f;
                Vector4 hole = odd ? new Vector4(-6.8f, -7f, 5f, -4.6f) : new Vector4(-5f, 4.6f, 6.8f, 7f);
                Floor(b, "wood_floor", -h + t, -h + t, h - t, h - t, fy, 0.4f, hole);
                Vector3 from = new Vector3(odd ? -6f : 6f, y0 + (ground ? 0.06f : 0f), rz);
                Vector3 to = new Vector3(odd ? 5f : -5f, fy, rz);
                b.Ramp("wood", from, to, 2.1f);
                // railing between the hole and the room
                b.Box("wood_dark", new Vector3(odd ? -0.9f : 0.9f, fy + 0.5f, odd ? -4.45f : 4.45f), new Vector3(11.8f, 1f, 0.15f));
                b.PointLight(new Vector3(0f, y0 + TH - 1f, 0f), new Color(1f, 0.82f, 0.6f), 13f, 1.1f);
            }
            // pillars of the hall (B is fought around them)
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box("stone_dark", new Vector3(sx * 3.6f, TH * 0.5f, sz * 3.6f), new Vector3(1.1f, TH, 1.1f));
            b.Span("stone", new Vector3(-h + t, 0f, -h + t), new Vector3(h - t, 0.06f, h - t));

            // clock faces on the four sides of the clock room
            float cy = TH * 4f + 3.1f;
            for (int k = 0; k < 4; k++)
            {
                float yaw = k * 90f;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f);
                Vector3 n = q * Vector3.forward;
                CylR(b, "clock_face", n * (h + 0.15f) + Vector3.up * cy, 2.6f, 0.3f, q * Quaternion.Euler(90f, 0f, 0f));
                Decor(CylR(b, "gold", n * (h + 0.1f) + Vector3.up * cy, 2.85f, 0.2f, q * Quaternion.Euler(90f, 0f, 0f)));
                for (int m = 0; m < 12; m++)
                {
                    float a = m * 30f * Mathf.Deg2Rad;
                    Vector3 tick = n * (h + 0.32f) + Vector3.up * (cy + Mathf.Cos(a) * 2.2f) + (q * Vector3.right) * (Mathf.Sin(a) * 2.2f);
                    Trim(b, "clock_hand", tick, new Vector3(0.18f, 0.4f, 0.05f), yaw);
                }
                // hands at ten past ten
                Vector3 c = n * (h + 0.34f) + Vector3.up * cy;
                Decor(b.BoxR("clock_hand", c + (q * Quaternion.Euler(0f, 0f, 60f)) * new Vector3(0f, 0.75f, 0f), new Vector3(0.18f, 1.5f, 0.05f), q * Quaternion.Euler(0f, 0f, 60f)));
                Decor(b.BoxR("clock_hand", c + (q * Quaternion.Euler(0f, 0f, -60f)) * new Vector3(0f, 1.05f, 0f), new Vector3(0.12f, 2.1f, 0.05f), q * Quaternion.Euler(0f, 0f, -60f)));
            }

            // belfry: open floor with corner pillars, a parapet and the bell, then the spire
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box("wall_stone", new Vector3(sx * 6.9f, top + 3.5f, sz * 6.9f), new Vector3(2.2f, 7f, 2.2f));
            for (int k = 0; k < 4; k++)
            {
                Quaternion q = Quaternion.Euler(0f, k * 90f, 0f);
                b.BoxR("wall_stone", q * new Vector3(0f, top + 0.55f, 7.6f), new Vector3(11.6f, 1.1f, 0.8f), q);
                Trim(b, "stone_dark", q * new Vector3(0f, top + 7.3f, 7.9f), new Vector3(16f, 0.6f, 0.6f), k * 90f);
            }
            b.Box("stone_dark", new Vector3(0f, top + 7.3f, 0f), new Vector3(16f, 0.6f, 16f));
            Decor(b.Cyl("bronze", new Vector3(0f, top + 4.6f, 0f), 1.5f, 2.2f));
            Decor(b.Cyl("bronze", new Vector3(0f, top + 3.4f, 0f), 1.9f, 0.4f));
            Trim(b, "wood_dark", new Vector3(0f, top + 6.2f, 0f), new Vector3(9f, 0.5f, 0.5f));
            b.PointLight(new Vector3(0f, top + 5f, 0f), new Color(1f, 0.85f, 0.65f), 12f, 0.8f);
            float sy = top + 7.6f;
            float[] sizes = { 15f, 12.5f, 10.5f, 8.5f, 6.8f, 5.2f, 3.8f, 2.6f, 1.6f };
            for (int i = 0; i < sizes.Length; i++)
            {
                float hh = 1.7f;
                b.Box("roof_slate", new Vector3(0f, sy + hh * 0.5f, 0f), new Vector3(sizes[i], hh, sizes[i]), i % 2 == 0 ? 0f : 45f);
                sy += hh;
            }
            b.Box("gold", new Vector3(0f, sy + 1.2f, 0f), new Vector3(0.25f, 2.4f, 0.25f));
            Decor(b.BoxR("gold", new Vector3(0f, sy + 0.6f, 0f), new Vector3(0.9f, 0.9f, 0.9f), Quaternion.Euler(45f, 45f, 0f)));

            // four turrets on the corners of the keep
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 p = new Vector3(sx * 8.4f, 0f, sz * 8.4f);
                    b.Cyl("wall_stone", p + Vector3.up * 10f, 2.2f, 20f);
                    b.Cyl("stone_dark", p + Vector3.up * 20.4f, 2.6f, 0.8f);
                    b.Cyl("roof_slate", p + Vector3.up * 21.6f, 2f, 1.6f);
                    b.Cyl("roof_slate", p + Vector3.up * 23.2f, 1.2f, 1.6f);
                    b.Cyl("roof_slate", p + Vector3.up * 24.6f, 0.5f, 1.2f);
                }
        }

        // ======================= the west half (mirrored) =======================

        static readonly string[] Walls = { "plaster_white", "plaster_cream", "plaster_ochre", "plaster_rose", "plaster_grey", "plaster_cream", "plaster_white" };
        static readonly string[] Roofs = { "roof_tile", "roof_tile", "roof_slate", "roof_brown" };

        struct Block { public float x0, x1, z0, z1; public Block(float a, float b2, float c, float d) { x0 = a; x1 = b2; z0 = c; z1 = d; } }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            var rng = new System.Random(4242); // same houses on both halves
            Vector2 squareA = new Vector2(-62f, 0f);

            // square by the gate (conquest A / C) with a well
            b.Cyl("stone", new Vector3(squareA.x, 0.03f, squareA.y), 11f, 0.06f);
            b.Cyl("wall_stone", new Vector3(squareA.x, 0.5f, squareA.y), 1.7f, 1f);
            Decor(b.Cyl("water", new Vector3(squareA.x, 0.95f, squareA.y), 1.3f, 0.1f));
            for (int k = -1; k <= 1; k += 2) b.Box("wood_dark", new Vector3(squareA.x + k * 1.5f, 1.8f, squareA.y), new Vector3(0.25f, 2.6f, 0.25f));
            b.Box("roof_tile", new Vector3(squareA.x, 3.2f, squareA.y), new Vector3(3.8f, 0.3f, 2.4f));
            Zone(b, side == 0 ? 0 : 2, new Vector3(squareA.x, 0.05f, squareA.y), 7.5f, 5f);
            // market stalls on the square (cover)
            Stall(b, new Vector3(-55f, 0f, 8.5f), 0f, "cloth");
            Stall(b, new Vector3(-69f, 0f, -8.5f), 180f, "canopy_red");
            b.Crate(new Vector3(-57f, 0f, -7f), 1.2f, 20f);
            b.Crate(new Vector3(-57.2f, 1.2f, -7.2f), 0.9f, 50f);
            b.Box("wood", new Vector3(-68f, 0.5f, 7f), new Vector3(2.6f, 1f, 1.4f), -15f); // cart
            CylR(b, "wood_dark", new Vector3(-68.4f, 0.55f, 7.9f), 0.55f, 0.15f, Quaternion.Euler(90f, -15f, 0f));

            // blocks of houses (north of the avenue; the south is built the same way with the same generator)
            var blocks = new[]
            {
                new Block(-43.5f, -5f, 5.5f, 74f),
                new Block(-74f, -50.5f, 13f, 74f),
            };
            for (int sz = -1; sz <= 1; sz += 2)
                foreach (var bl in blocks)
                    FillBlock(b, rng, bl, sz);

            // the cross street gets a few barrels and a cart
            b.Cyl("wood", new Vector3(-46f, 0.6f, 24f), 0.55f, 1.2f);
            b.Cyl("wood", new Vector3(-45.2f, 0.6f, 25.1f), 0.55f, 1.2f);
            b.Box("wood", new Vector3(-48.5f, 0.6f, -38f), new Vector3(1.6f, 1.2f, 2.8f), 8f);
            b.Cyl("wood", new Vector3(-2f, 0.6f, 52f), 0.55f, 1.2f);
            b.Crate(new Vector3(-2.6f, 0f, -48f), 1.2f, 10f);

            // carts and crates along the lane by the wall
            foreach (float deg in new[] { 205f, 232f, 262f, 300f, 322f, 345f })
            {
                float a = deg * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * 79f;
                if (p.x > -3f) continue;
                b.Box("wood", p + Vector3.up * 0.6f, new Vector3(2.8f, 1.2f, 1.5f), deg + 90f);
            }
            b.Crate(new Vector3(-77f, 0f, 22f), 1.3f, 30f);
            b.Crate(new Vector3(-76f, 0f, -24f), 1.3f, -20f);

            // lanterns along the avenue
            for (float x = -40f; x >= -66f; x -= 12f) // stops short of the spawns
                for (int s = -1; s <= 1; s += 2)
                {
                    b.Box("metal", new Vector3(x, 1.8f, s * 4.6f), new Vector3(0.2f, 3.6f, 0.2f));
                    Trim(b, "lamp", new Vector3(x, 3.75f, s * 4.6f), new Vector3(0.45f, 0.5f, 0.45f));
                }

            // ---------------- spawns ----------------
            b.Spawn(side, new Vector3(-79f, 0f, 5f), 90f, "a");
            b.Spawn(side, new Vector3(-79f, 0f, -5f), 90f, "b");
            b.Spawn(side, new Vector3(-76.5f, 0f, 12f), 80f, "c");
            b.Spawn(side, new Vector3(-76.5f, 0f, -12f), 100f, "d");
            b.Spawn(2, new Vector3(-47f, 0f, 30f), 180f, "cross_n");
            b.Spawn(2, new Vector3(-47f, 0f, -30f), 0f, "cross_s");
            b.Spawn(2, new Vector3(-47f, 0f, 62f), 180f, "cross_nn");
            b.Spawn(2, new Vector3(-2f, 0f, 45f), 180f, "ns_n");
            b.Spawn(2, new Vector3(-2f, 0f, -45f), 0f, "ns_s");
            b.Spawn(2, new Vector3(-30f, 0f, 2f), 90f, "avenue");
            b.Spawn(2, new Vector3(-56f, 0f, 55f), 135f, "lane_n");
            b.Spawn(2, new Vector3(-56f, 0f, -55f), 45f, "lane_s");
        }

        static void Stall(MapBuilder b, Vector3 p, float yaw, string cloth)
        {
            Quaternion q = Quaternion.Euler(0f, yaw, 0f);
            b.Box("wood", p + q * new Vector3(0f, 0.5f, 0f), new Vector3(3.2f, 1f, 1.3f), yaw);
            for (int sx = -1; sx <= 1; sx += 2)
                b.Box("wood_dark", p + q * new Vector3(sx * 1.5f, 1.25f, -0.55f), new Vector3(0.15f, 2.5f, 0.15f), yaw);
            b.BoxR(cloth, p + q * new Vector3(0f, 2.55f, 0f), new Vector3(3.6f, 0.12f, 2f), q * Quaternion.Euler(-12f, 0f, 0f));
        }

        static bool Inside(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            if (r < PlazaR + 2.5f || r > LaneR) return false;
            if (Mathf.Abs(z) < 4.5f) return false;                          // avenue
            if (x > -4.5f) return false;                                   // north-south street (mirrored)
            if (x > -50.5f && x < -43.5f) return false;                    // cross street
            if (x < -49.5f && x > -75f && Mathf.Abs(z) < 12.5f) return false; // square by the gate
            return true;
        }

        /// <summary>Fills a block with rows of houses along x, separated by 3 m alleys, some touching, some with a gap.</summary>
        static void FillBlock(MapBuilder b, System.Random rng, Block bl, int sz)
        {
            float z = bl.z0;
            while (z < bl.z1 - 5f)
            {
                float depth = 7f + (float)rng.NextDouble() * 3f;
                float x = bl.x0;
                while (x < bl.x1 - 4f)
                {
                    float w = 6f + (float)rng.NextDouble() * 4f;
                    if (x + w > bl.x1) w = bl.x1 - x;
                    float cx = x + w * 0.5f, cz = z + depth * 0.5f;
                    bool ok = w >= 4.5f && Inside(x, z * sz) && Inside(x + w, z * sz) && Inside(x, (z + depth) * sz) && Inside(x + w, (z + depth) * sz) && Inside(cx, cz * sz)
                        && Inside(cx, z * sz) && Inside(cx, (z + depth) * sz) && Inside(x, cz * sz) && Inside(x + w, cz * sz);
                    if (ok)
                    {
                        int floors = 2 + rng.Next(3);
                        // taller toward the plaza
                        if (Mathf.Sqrt(cx * cx + cz * cz) < 45f && rng.NextDouble() < 0.5) floors = Mathf.Min(4, floors + 1);
                        HouseAt(b, rng, new Vector3(cx, 0f, cz * sz), w - 0.02f, depth, floors, sz);
                    }
                    else rng.NextDouble(); // keep the sequence length independent of the result
                    double gapRoll = rng.NextDouble();
                    x += w + (gapRoll < 0.55 ? 0f : 2.6f + (float)rng.NextDouble() * 0.9f);
                }
                z += depth + 2.8f + (float)rng.NextDouble() * 0.8f;
            }
        }

        static void HouseAt(MapBuilder b, System.Random rng, Vector3 c, float w, float d, int floors, int sz)
        {
            const float FloorH = 3.1f;
            string wall = Walls[rng.Next(Walls.Length)];
            string roof = Roofs[rng.Next(Roofs.Length)];
            float wallH = floors * FloorH + 0.5f;
            bool alongX = w >= d || rng.NextDouble() < 0.3;
            House(b, wall, roof, c, w, d, wallH, alongX);
            // stone plinth, timber bands and windows on the long faces
            Trim(b, "stone_dark", c + Vector3.up * 0.5f, new Vector3(w + 0.12f, 1f, d + 0.12f));
            bool timber = rng.NextDouble() < 0.4;
            int per = Mathf.Max(1, Mathf.RoundToInt(w / 3.2f));
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 face = c + new Vector3(0f, 0f, s * d * 0.5f);
                FacadeWindows(b, "window_dark", face, new Vector3(0f, 0f, s), w, floors, FloorH, 1.1f, per);
                if (timber)
                    for (int f = 1; f < floors; f++)
                        Trim(b, "timber", face + Vector3.up * (f * FloorH + 0.15f) + new Vector3(0f, 0f, s * 0.05f), new Vector3(w + 0.05f, 0.25f, 0.12f));
            }
            // doors on the street side
            Trim(b, "wood_dark", c + new Vector3((float)(rng.NextDouble() - 0.5) * w * 0.5f, 1.15f, -sz * (d * 0.5f + 0.05f)), new Vector3(1.2f, 2.3f, 0.12f));
            if (rng.NextDouble() < 0.5)
            {
                float ridge = alongX ? d * 0.5f : w * 0.5f;
                b.Box("brick", c + new Vector3((float)(rng.NextDouble() - 0.5) * w * 0.4f, wallH + ridge * 0.7f, (float)(rng.NextDouble() - 0.5) * d * 0.3f), new Vector3(0.8f, ridge * 0.9f + 1f, 0.8f));
            }
        }
    }
}
