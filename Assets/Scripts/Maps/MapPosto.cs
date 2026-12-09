using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Posto Miragem — a roadside stop on a desert mesa, laid out for competitive play: three lanes and a contested
    /// middle, mirrored across x = 0.
    ///   North: each team's open garage faces a cargo trailer lying across the road with both ends open, a close-range
    ///          tunnel from one side to the other.
    ///   Middle: the fuel canopy, with pump islands as low cover and a cashier kiosk in the center that cuts the long
    ///          look down the axis. The canopy roof is high ground for whoever hooks up to it (and stands exposed).
    ///   South: a dry wash 2 m deep crosses the whole map; under the road it goes through a culvert you can only cross
    ///          crouched. Boulders break the long look along it.
    /// Each team's two-storey shop faces the road 30 m from the other; its windows are offset so the two shops never
    /// lock into a straight window-to-window stare. The spawns sit behind the shops, out of sight from the middle.
    /// Hook points: shop roofs, the canopy, the trailer, the billboard and the water towers.
    /// </summary>
    public static class MapPosto
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(24f, 62f, 0f),
            sunColor = new Color(1f, 0.82f, 0.6f),
            sunIntensity = 1.2f,
            ambSky = new Color(0.56f, 0.6f, 0.76f),
            ambEquator = new Color(0.66f, 0.52f, 0.4f),
            ambGround = new Color(0.36f, 0.27f, 0.19f),
            fog = new Color(0.93f, 0.74f, 0.56f),
            fogDensity = 0.005f,
            skyTint = new Color(0.62f, 0.55f, 0.75f),
            skyGround = new Color(0.62f, 0.46f, 0.32f),
            clouds = 0.35f,
            killY = -10f,
            camPos = new Vector3(-40f, 20f, -34f),
            camLook = new Vector3(0f, 2f, 0f),
            flyCenter = new Vector3(0f, 2f, 0f), flyRX = 46f, flyRZ = 38f, flyHeight = 18f,
        };

        /// <summary>The stop sits on top of a mesa: its edge is a cliff (falling off kills 10 m below). No invisible walls.</summary>
        const float MesaX = 50f, MesaZ = 36f, Desert = -30f;
        /// <summary>The dry wash (south lane): z range, depth of its floor, x where it ends in ramps.</summary>
        const float WashZ0 = -21f, WashZ1 = -15f, WashY = -1.9f, WashX = 35f;

        public static void Build(MapBuilder b)
        {
            // ground: 2 m of sand over the rock, cut by the wash; rock cliffs down to the desert floor
            b.Span("sand", new Vector3(-MesaX, -2f, WashZ1), new Vector3(MesaX, 0f, MesaZ));
            b.Span("sand", new Vector3(-MesaX, -2f, -MesaZ), new Vector3(MesaX, 0f, WashZ0));
            b.Span("sand", new Vector3(-MesaX, -2f, WashZ0), new Vector3(-WashX, 0f, WashZ1));
            b.Span("sand", new Vector3(WashX, -2f, WashZ0), new Vector3(MesaX, 0f, WashZ1));
            b.Span("sand", new Vector3(-WashX, -2.5f, WashZ0), new Vector3(WashX, WashY, WashZ1)); // floor of the wash
            b.Span("rock", new Vector3(-MesaX + 0.4f, Desert, -MesaZ + 0.4f), new Vector3(MesaX - 0.4f, -2f, MesaZ - 0.4f));
            Decor(b.Box("sand", new Vector3(0f, Desert - 0.5f, 0f), new Vector3(900f, 1f, 900f)));

            // the road, north to south; over the wash it is a bridge with the culvert below (1.5 m: crouch to pass)
            b.Box("asphalt", new Vector3(0f, 0.02f, 0f), new Vector3(10f, 0.04f, MesaZ * 2f));
            b.Span("concrete", new Vector3(-5.6f, -0.4f, WashZ0 - 0.3f), new Vector3(5.6f, 0f, WashZ1 + 0.3f));
            for (float z = -MesaZ + 2f; z <= MesaZ - 2f; z += 5f) Trim(b, "paint", new Vector3(0f, 0.05f, z), new Vector3(0.22f, 0.02f, 2.4f));
            for (int s = -1; s <= 1; s += 2)
            {
                Trim(b, "concrete", new Vector3(s * 5.2f, 0.06f, 0f), new Vector3(0.35f, 0.08f, MesaZ * 2f));
                b.Box("metal", new Vector3(s * 5.4f, 0.55f, (WashZ0 + WashZ1) * 0.5f), new Vector3(0.12f, 1.1f, WashZ1 - WashZ0 + 0.6f)); // bridge rails
            }

            Canopy(b);
            Trailer(b);

            // south, past the wash: the billboard over the road (hook point) and a low wall of sandbags
            for (int sx = -1; sx <= 1; sx += 2) b.Box("metal", new Vector3(sx * 3.4f, 3.8f, -27f), new Vector3(0.4f, 7.6f, 0.4f));
            b.Box("billboard", new Vector3(0f, 6.6f, -27f), new Vector3(9.5f, 3.6f, 0.35f));
            Trim(b, "neon_yellow", new Vector3(0f, 6.6f, -26.8f), new Vector3(8.2f, 0.25f, 0.05f));
            b.Box("sand", new Vector3(0f, 0.5f, -31f), new Vector3(5f, 1f, 1.1f));

            // far mesas on the horizon
            var rng = new System.Random(66);
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.3f;
                float r = 120f + (float)rng.NextDouble() * 60f;
                float h = 12f + (float)rng.NextDouble() * 22f - Desert;
                Decor(b.Box(i % 2 == 0 ? "rock" : "rock_dark", new Vector3(Mathf.Cos(a) * r, Desert + h * 0.5f - 1f, Mathf.Sin(a) * r), new Vector3(20f + (float)rng.NextDouble() * 30f, h, 18f + (float)rng.NextDouble() * 20f), (float)rng.NextDouble() * 90f));
            }

            b.Spawn(2, new Vector3(0f, 0.05f, -23.5f), 0f, "south");
            b.Spawn(2, new Vector3(0f, 0.05f, 24f), 180f, "north");
            b.Mirror(Side);
        }

        /// <summary>The middle: canopy on four pillars, pump islands, the kiosk in the center.</summary>
        static void Canopy(MapBuilder b)
        {
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2) b.Box("metal", new Vector3(sx * 4.6f, 2.75f, sz * 6f), new Vector3(0.45f, 5.5f, 0.45f));
                b.Box("concrete", new Vector3(sx * 3.2f, 0.13f, 0f), new Vector3(1.5f, 0.26f, 9f));
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    b.Box("pump", new Vector3(sx * 3.2f, 1.05f, sz * 2.6f), new Vector3(0.95f, 1.6f, 0.7f));
                    Trim(b, "lamp", new Vector3(sx * 3.2f, 1.55f, sz * 2.6f + 0.36f), new Vector3(0.6f, 0.3f, 0.02f));
                }
            }
            // kiosk: solid at the bottom, glass all round up top (you see someone in it, you cannot shoot through the base)
            b.Box("cont_white", new Vector3(0f, 0.6f, 0f), new Vector3(2.2f, 1.2f, 3.2f));
            b.Box("glass", new Vector3(0f, 1.8f, 0f), new Vector3(2.1f, 1.2f, 3.1f));
            b.Box("cont_white", new Vector3(0f, 2.55f, 0f), new Vector3(2.4f, 0.3f, 3.4f));
            b.Box("canopy", new Vector3(0f, 5.8f, 0f), new Vector3(13f, 0.6f, 16f));
            Trim(b, "canopy_red", new Vector3(0f, 5.8f, 8.03f), new Vector3(13.05f, 0.62f, 0.06f));
            Trim(b, "canopy_red", new Vector3(0f, 5.8f, -8.03f), new Vector3(13.05f, 0.62f, 0.06f));
            Trim(b, "canopy_red", new Vector3(6.53f, 5.8f, 0f), new Vector3(0.06f, 0.62f, 16.05f));
            Trim(b, "canopy_red", new Vector3(-6.53f, 5.8f, 0f), new Vector3(0.06f, 0.62f, 16.05f));
            b.PointLight(new Vector3(0f, 5.1f, 0f), new Color(1f, 0.92f, 0.78f), 15f, 1.2f);
        }

        /// <summary>The north lane: a cargo trailer across the road, open at both ends (a tunnel), roof reachable.</summary>
        static void Trailer(MapBuilder b)
        {
            const float z = 17f, half = 4.8f, w = 2.6f, floor = 0.4f, top = 3.5f;
            b.Span("metal", new Vector3(-half, 0.25f, z - w * 0.5f), new Vector3(half, floor, z + w * 0.5f));
            for (int s = -1; s <= 1; s += 2)
            {
                var side = b.Box("cont_white", new Vector3(0f, (floor + top) * 0.5f, z + s * (w * 0.5f - 0.1f)), new Vector3(half * 2f, top - floor, 0.2f));
                b.Deco(side, "canopy_red", new Vector3(0f, -0.4f, s * 0.11f), new Vector3(half * 2f, 0.45f, 0.02f));
                foreach (float x in new[] { -3.4f, -2.7f, 2.7f, 3.4f })
                    Decor(CylR(b, "rubber", new Vector3(x, 0.2f, z + s * (w * 0.5f - 0.2f)), 0.2f, 0.25f, Quaternion.Euler(90f, 0f, 0f)));
            }
            b.Span("cont_white", new Vector3(-half, top, z - w * 0.5f), new Vector3(half, top + 0.2f, z + w * 0.5f));
            // step plates at the open ends
            for (int s = -1; s <= 1; s += 2) b.Span("metal", new Vector3(s > 0 ? half : -half - 0.6f, 0f, z - 1f), new Vector3(s > 0 ? half + 0.6f : -half, 0.2f, z + 1f));
        }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            string wall = side == 0 ? "plaster_teal" : "plaster_orange";
            const float t = 0.4f, F1 = 3.8f, Top = 7.6f;
            const float X0 = -29f, X1 = -15f, Z0 = -8f, Z1 = 8f;

            // ---------------- the shop (two floors) ----------------
            b.Span("tile", new Vector3(X0, 0f, Z0), new Vector3(X1, 0.06f, Z1));
            // front (road): door in the middle, two low shop windows; upstairs the windows sit off-center (offset from
            // the other shop's, which is the same building mirrored: no straight window-to-window line)
            WallX(b, wall, X1 - t * 0.5f, Z0, Z1, 0f, F1, t, Door(0f, 2.6f, 2.9f), Window(-5.2f, 2.4f, 1.1f, 2.5f), Window(5.2f, 2.4f, 1.1f, 2.5f));
            WallX(b, wall, X1 - t * 0.5f, Z0, Z1, F1, Top, t, Window(-2.6f, 1.8f, F1 + 1.1f, F1 + 2.6f), Window(5.6f, 1.6f, F1 + 1.1f, F1 + 2.6f));
            // back (spawn side): two doors so the team never funnels through one
            WallX(b, wall, X0 + t * 0.5f, Z0, Z1, 0f, F1, t, Door(-4.5f, 2.4f, 2.9f), Door(3.5f, 2.4f, 2.9f));
            WallX(b, wall, X0 + t * 0.5f, Z0, Z1, F1, Top, t, Window(0f, 2.2f, F1 + 1.1f, F1 + 2.7f));
            // south wall (toward the wash) and north wall (toward the garage alley)
            WallZ(b, wall, Z0 + t * 0.5f, X0, X1, 0f, F1, t, Door(-19f, 2.4f, 2.9f), Window(-25f, 2.2f, 1.1f, 2.5f));
            WallZ(b, wall, Z0 + t * 0.5f, X0, X1, F1, Top, t, Window(-18f, 2f, F1 + 1.1f, F1 + 2.7f), Window(-25.5f, 2f, F1 + 1.1f, F1 + 2.7f));
            WallZ(b, wall, Z1 - t * 0.5f, X0, X1, 0f, F1, t, Door(-25.5f, 2.4f, 2.9f));
            WallZ(b, wall, Z1 - t * 0.5f, X0, X1, F1, Top, t, Window(-18f, 2f, F1 + 1.1f, F1 + 2.7f));
            Trim(b, "concrete", new Vector3((X0 + X1) * 0.5f, F1, Z0 - 0.05f), new Vector3(X1 - X0 + 0.2f, 0.25f, 0.12f));
            Trim(b, "concrete", new Vector3((X0 + X1) * 0.5f, F1, Z1 + 0.05f), new Vector3(X1 - X0 + 0.2f, 0.25f, 0.12f));
            Trim(b, "concrete", new Vector3(X1 + 0.05f, F1, 0f), new Vector3(0.12f, 0.25f, Z1 - Z0 + 0.2f));

            // upper floor; the stairs run along the north wall, rising toward the back
            Floor(b, "wood_floor", X0 + t, Z0 + t, X1 - t, Z1 - t, F1, 0.3f, new Vector4(-25.6f, 5.4f, -16f, 7.6f));
            b.Ramp("wood", new Vector3(-16.4f, 0.06f, 6.5f), new Vector3(-25.2f, F1, 6.5f), 1.9f);
            b.Box("wood", new Vector3(-20.8f, F1 + 0.5f, 5.25f), new Vector3(9.4f, 1f, 0.12f)); // railing along the stairwell

            // roof with a parapet (hook up to it)
            Floor(b, "roof", X0 - 0.2f, Z0 - 0.2f, X1 + 0.2f, Z1 + 0.2f, Top + 0.3f, 0.3f);
            b.Box(wall, new Vector3((X0 + X1) * 0.5f, Top + 0.75f, Z0), new Vector3(X1 - X0 + 0.4f, 0.9f, 0.3f));
            b.Box(wall, new Vector3((X0 + X1) * 0.5f, Top + 0.75f, Z1), new Vector3(X1 - X0 + 0.4f, 0.9f, 0.3f));
            b.Box(wall, new Vector3(X0, Top + 0.75f, 0f), new Vector3(0.3f, 0.9f, Z1 - Z0 + 0.4f));
            b.Box(wall, new Vector3(X1, Top + 0.75f, 0f), new Vector3(0.3f, 0.9f, Z1 - Z0 + 0.4f));
            b.Box("metal", new Vector3(-24f, Top + 1.1f, -3f), new Vector3(2.4f, 1.6f, 1.6f)); // AC unit: cover on the roof
            b.Box("billboard", new Vector3(X1 + 0.25f, Top + 1.6f, 0f), new Vector3(0.3f, 1.4f, 7f));
            Trim(b, side == 0 ? "neon_cyan" : "neon_pink", new Vector3(X1 + 0.42f, Top + 1.6f, 0f), new Vector3(0.05f, 0.35f, 6f));

            // inside: counter and shelves (ground), tables and a sofa upstairs
            b.Box("wood", new Vector3(-17.2f, 0.6f, -3.5f), new Vector3(1f, 1.1f, 4f));
            b.Box("metal", new Vector3(-22.5f, 0.95f, -1f), new Vector3(4f, 1.8f, 0.6f));
            b.Box("metal", new Vector3(-22.5f, 0.95f, 2.6f), new Vector3(4f, 1.8f, 0.6f));
            b.Box("cont_white", new Vector3(-28.1f, 1f, -0.4f), new Vector3(1.2f, 2f, 2.4f)); // fridges
            b.Box("wood", new Vector3(-17.5f, F1 + 0.45f, -3.5f), new Vector3(2f, 0.9f, 3.2f));
            b.Box("cloth", new Vector3(-27.3f, F1 + 0.45f, -2.5f), new Vector3(1.4f, 0.9f, 4f));
            b.PointLight(new Vector3(-22f, 3.2f, 0f), new Color(1f, 0.9f, 0.75f), 12f, 1f);
            b.PointLight(new Vector3(-22f, Top - 0.6f, 0f), new Color(1f, 0.9f, 0.75f), 12f, 0.9f);

            // ---------------- north lane: the garage, open to the road and to the back ----------------
            const float G0 = 11f, G1 = 19.5f, GX0 = -28f, GX1 = -15.5f, GH = 4.4f;
            WallZ(b, "brick", G1 - t * 0.5f, GX0, GX1, 0f, GH, t, Window(-21.5f, 3f, 1.3f, 2.7f));
            WallZ(b, "brick", G0 + t * 0.5f, GX0, GX1, 0f, GH, t, Window(-19f, 2.2f, 1.2f, 2.6f));
            Floor(b, "roof", GX0 - 0.2f, G0 - 0.2f, GX1 + 0.2f, G1 + 0.2f, GH + 0.3f, 0.3f);
            for (int k = 0; k < 2; k++) b.Box("concrete", new Vector3(k == 0 ? GX1 : GX0, GH * 0.5f, (G0 + G1) * 0.5f), new Vector3(0.5f, GH, 0.5f));
            b.Span("concrete_dark", new Vector3(GX0, 0f, G0 + t), new Vector3(GX1, 0.05f, G1 - t));
            b.Box("cont_red", new Vector3(-22f, 0.75f, 15.6f), new Vector3(4.3f, 1.05f, 1.95f), 6f); // car on the lift
            b.Box("cont_red", new Vector3(-22.3f, 1.6f, 15.6f), new Vector3(2.3f, 0.7f, 1.75f), 6f);
            b.Box("metal", new Vector3(-27.2f, 0.9f, 12.6f), new Vector3(1.2f, 1.8f, 2f)); // toolbox
            // outside the garage, toward the road: oil drums
            b.Cyl("cont_blue", new Vector3(-11.5f, 0.6f, 13f), 0.45f, 1.2f);
            b.Cyl("cont_blue", new Vector3(-11.4f, 0.6f, 14.1f), 0.45f, 1.2f);
            b.Crate(new Vector3(-10.5f, 0f, 22.5f), 1.3f, 15f);
            b.Crate(new Vector3(-16f, 0f, 25.5f), 1.4f, -10f);
            b.Crate(new Vector3(-15.8f, 1.4f, 25.3f), 1f, 30f);

            // ---------------- the road side: an abandoned car per side and a low concrete barrier ----------------
            b.Box("cont_blue", new Vector3(-3f, 0.7f, -9.5f), new Vector3(1.9f, 1.0f, 4.3f), 8f);
            b.Box("cont_blue", new Vector3(-3.05f, 1.5f, -9.7f), new Vector3(1.7f, 0.7f, 2.2f), 8f);
            b.Box("concrete", new Vector3(-8.5f, 0.55f, 4.5f), new Vector3(0.6f, 1.1f, 3.2f));

            // ---------------- south: the yard between the shop and the wash ----------------
            for (int k = 0; k < 4; k++)
                b.Box("metal", new Vector3(-24f + (k % 2 == 0 ? -1.3f : 1.3f), 3.1f, -11.6f + (k < 2 ? -1.3f : 1.3f)), new Vector3(0.3f, 6.2f, 0.3f));
            b.Box("metal", new Vector3(-24f, 6.3f, -11.6f), new Vector3(3.4f, 0.3f, 3.4f));
            b.Cyl("tank", new Vector3(-24f, 8f, -11.6f), 2.1f, 3.2f);                 // water tower: hook point over the wash
            b.Box("cont_green", new Vector3(-17f, 0.8f, -12.2f), new Vector3(3.2f, 1.6f, 1.7f));
            b.Crate(new Vector3(-10.5f, 0f, -13f), 1.3f, 20f);

            // the wash: a ramp out at the far end, a side ramp up to the yard, boulders against the long look
            b.Ramp("sand", new Vector3(-WashX + 4.5f, WashY, -18f), new Vector3(-WashX, 0f, -18f), 6f, 0.6f);
            b.Ramp("sand", new Vector3(-14f, WashY, -15.9f), new Vector3(-21f, 0f, -15.9f), 1.8f, 0.6f);
            b.Box("rock_dark", new Vector3(-12f, WashY + 0.6f, -19.3f), new Vector3(2.2f, 1.2f, 2.4f), 15f);
            b.Box("rock", new Vector3(-26f, WashY + 0.7f, -17.4f), new Vector3(1.8f, 1.4f, 2f), -10f);
            b.Box("rock_dark", new Vector3(-29f, WashY + 0.5f, -19.6f), new Vector3(1.6f, 1f, 1.6f), 30f);

            // ---------------- behind the shop: the spawn yard ----------------
            b.Box("concrete", new Vector3(-33.5f, 0.6f, -13f), new Vector3(0.5f, 1.2f, 4f));   // barriers: no look from the wash
            b.Box("concrete", new Vector3(-33.5f, 0.6f, 12.5f), new Vector3(0.5f, 1.2f, 3f));  // nor from the north lane
            for (int i = 0; i < 3; i++) b.Cyl("rubber", new Vector3(-36f, 0.35f + i * 0.7f, 22f), 0.65f, 0.7f);
            b.Cyl("rubber", new Vector3(-34.8f, 0.35f, 22.9f), 0.65f, 0.7f);
            b.Box("metal", new Vector3(-31.5f, 1.1f, 27f), new Vector3(5f, 2.2f, 0.6f));      // generator
            Trim(b, "red_light", new Vector3(-31.5f, 1.9f, 27.32f), new Vector3(0.2f, 0.2f, 0.05f));
            b.Crate(new Vector3(-40f, 0f, -26f), 1.4f, 15f);
            b.Crate(new Vector3(-39.7f, 1.4f, -26.2f), 1.1f, 40f);
            b.Crate(new Vector3(-24f, 0f, 30f), 1.3f, -15f);

            // ---------------- spawns ----------------
            b.Spawn(side, new Vector3(-40f, 0f, 4f), 90f, "a");
            b.Spawn(side, new Vector3(-40f, 0f, -4f), 90f, "b");
            b.Spawn(side, new Vector3(-37.5f, 0f, 9f), 90f, "c");
            b.Spawn(side, new Vector3(-37.5f, 0f, -9f), 90f, "d");
            b.Spawn(2, new Vector3(-22f, F1 + 0.05f, -2f), 90f, "up");
            b.Spawn(2, new Vector3(-20f, 0.06f, 14f), 90f, "garage");
            b.Spawn(2, new Vector3(-28f, WashY + 0.05f, -19.5f), 90f, "wash");
            b.Spawn(2, new Vector3(-36f, 0f, 28f), 120f, "nw");
            b.Spawn(2, new Vector3(-36f, 0f, -24f), 60f, "sw");
            b.Spawn(2, new Vector3(-21f, 0.06f, 1f), 90f, "shop");
            b.Spawn(2, new Vector3(-9f, 0f, 28f), 180f, "n");
        }
    }
}
