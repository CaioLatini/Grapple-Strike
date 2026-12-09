using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Porto Ferrugem — sunset harbor on a 230 x 108 m dock over the sea. Each team starts in a closed spawn warehouse
    /// at the end of the dock (doors behind baffle walls). Three lanes run between them: the quay (north) with two
    /// ship-to-shore cranes and gangways up to a moored cargo ship, the container yard (middle) and the warehouse row
    /// (south) with a gatehouse in the center. A knee-high concrete curb runs along the dock edges, so the sea only
    /// takes those who leave on purpose (a hop or a grapple swing). No invisible walls anywhere. Mirrored across x = 0.
    /// </summary>
    public static class MapPorto
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(16f, -50f, 0f),
            sunColor = new Color(1f, 0.72f, 0.5f),
            sunIntensity = 1.15f,
            ambSky = new Color(0.55f, 0.47f, 0.55f),
            ambEquator = new Color(0.5f, 0.38f, 0.33f),
            ambGround = new Color(0.2f, 0.17f, 0.16f),
            fog = new Color(0.86f, 0.62f, 0.47f),
            fogDensity = 0.0045f,
            skyTint = new Color(0.9f, 0.55f, 0.45f),
            skyGround = new Color(0.35f, 0.3f, 0.3f),
            clouds = 0.5f,
            killY = -10f, // 10 m below the dock (7 m under the sea surface): falling into the sea kills
            hasWater = true,
            waterLevel = Sea,
            underwater = new Color(0.04f, 0.15f, 0.19f),
            camPos = new Vector3(-150f, 55f, -120f),
            camLook = new Vector3(0f, 4f, -6f),
        };

        /// <summary>Sea surface height (m): 3 m below the deck.</summary>
        public const float Sea = -3f;
        /// <summary>How deep the dock columns go (m): far past what the murky water lets you see.</summary>
        public const float ColumnBottom = -400f;
        /// <summary>Dock: x from -HX to HX, z from ZS (south edge) to ZN (the quay).</summary>
        public const float HX = 115f, ZN = 46f, ZS = -62f;
        /// <summary>Height of the concrete curb along the dock edges (m): you have to hop it, you can't walk over it.</summary>
        public const float Curb = 0.6f;
        const float ZC = (ZN + ZS) * 0.5f, DZ = ZN - ZS;
        // cargo ship (z ShipZ0..ShipZ1, x ±ShipX, deck height), spawn warehouse, cranes, gangways
        const float ShipZ0 = 50f, ShipZ1 = 64f, ShipX = 48f, ShipDeck = 7f;
        const float SpawnX0 = -HX, SpawnX1 = -95f, SpawnZ = 16f;
        /// <summary>Underside of the spawn warehouse roof (m).</summary>
        public const float SpawnRoof = 9f;
        const float CraneX = 22f, BoomY = 36f, GangX = 44f;

        // ---------------- places the automated tests use (side 0) ----------------
        /// <summary>Open ground with nothing overhead (falls, air control, landings).</summary>
        public static readonly Vector3 TestOpen = new Vector3(-70f, 0.05f, -24f);
        /// <summary>A crash run: 5.8 m in front of the north wall of the warehouse, facing it (yaw 180).</summary>
        public static readonly Vector3 TestCrashFrom = new Vector3(-52f, 1.5f, -30f);
        public const float TestCrashYaw = 180f;
        /// <summary>Foot of the metal ramp up the warehouse (walk toward yaw -90).</summary>
        public static readonly Vector3 TestRampFoot = new Vector3(-41f, 0.05f, -55.4f);
        public const float TestRampYaw = -90f;
        /// <summary>On the deck by the south edge (the sea is toward yaw 180).</summary>
        public static readonly Vector3 TestEdge = new Vector3(-70f, 0.05f, ZS + 1.5f);
        /// <summary>Under the crane boom: start of the pull test (moving +z) and the point it hooks.</summary>
        public static readonly Vector3 TestCraneFrom = new Vector3(-CraneX, 21.5f, 0f), TestCraneAim = new Vector3(-CraneX, BoomY - 0.85f, 10f);

        public static void Build(MapBuilder b)
        {
            // the dock is surrounded by sea you can fall into (no invisible walls)
            b.Box("concrete", new Vector3(0f, -0.5f, ZC), new Vector3(HX * 2f, 1f, DZ));
            var water = b.Box("water", new Vector3(0f, Sea - 0.5f, 0f), new Vector3(3000f, 1f, 3000f)); // to the horizon
            Object.DestroyImmediate(water.GetComponent<Collider>()); // you sink into it (and die 10 m below the dock)
            Pier(b);

            // edges: a solid concrete curb (the gangways pass over it)
            b.Box("concrete_dark", new Vector3(0f, Curb * 0.5f, ZN - 0.3f), new Vector3(HX * 2f, Curb, 0.6f));
            b.Box("concrete_dark", new Vector3(0f, Curb * 0.5f, ZS + 0.3f), new Vector3(HX * 2f, Curb, 0.6f));
            b.Box("concrete_dark", new Vector3(HX - 0.3f, Curb * 0.5f, ZC), new Vector3(0.6f, Curb, DZ));
            b.Box("concrete_dark", new Vector3(-HX + 0.3f, Curb * 0.5f, ZC), new Vector3(0.6f, Curb, DZ));

            // painted lines: the center line, the lane borders and the crane rails
            Trim(b, "paint", new Vector3(0f, 0.01f, ZC), new Vector3(0.3f, 0.02f, DZ - 4f));
            Trim(b, "paint", new Vector3(0f, 0.01f, 25f), new Vector3(HX * 2f - 50f, 0.02f, 0.3f));
            Trim(b, "paint", new Vector3(0f, 0.01f, -23f), new Vector3(HX * 2f - 50f, 0.02f, 0.3f));
            foreach (float z in new[] { 30f, 44f }) Trim(b, "rail", new Vector3(0f, 0.03f, z), new Vector3(HX * 2f - 44f, 0.06f, 0.25f));
            Trim(b, "rail", new Vector3(0f, 0.03f, ZS + 4f), new Vector3(HX * 2f - 44f, 0.06f, 0.2f)); // railway on the south quay
            Trim(b, "rail", new Vector3(0f, 0.03f, ZS + 5.5f), new Vector3(HX * 2f - 44f, 0.06f, 0.2f));

            Ship(b);

            // center: container stack in the yard, a container on the quay, the gatehouse in the south
            b.Container("cont_white", new Vector3(0f, 0f, -4f), 0f);
            b.Container("cont_yellow", new Vector3(0f, 2.6f, -4f), 0f);
            b.Box("concrete_dark", new Vector3(0f, 0.6f, 14f), new Vector3(4f, 1.2f, 1f));
            b.Container("cont_red", new Vector3(0f, 0f, 36f), 0f);
            Gatehouse(b);

            b.Spawn(2, new Vector3(0f, 0.05f, 8f), 0f, "yard");
            b.Spawn(2, new Vector3(0f, ShipDeck + 0.05f, 51f), 90f, "ship");
            b.Mirror(Side);
        }

        /// <summary>
        /// What holds the deck up: a grid of beams right under the slab and concrete columns that go down into the sea
        /// until the murky water hides them. The outer row is flush with the dock edge, so it shows from above.
        /// </summary>
        static void Pier(MapBuilder b)
        {
            const int nx = 17, nz = 9;
            const float col = 1.2f, beamY = -1.4f;
            float ex = HX - col * 0.5f, z0 = ZS + col * 0.5f, z1 = ZN - col * 0.5f;
            float top = beamY - 0.4f, h = top - ColumnBottom;
            for (int i = 0; i < nz; i++)
            {
                float z = Mathf.Lerp(z0, z1, i / (nz - 1f));
                b.Box("concrete_dark", new Vector3(0f, beamY, z), new Vector3(HX * 2f, 0.8f, 1f));
            }
            for (int i = 0; i < nx; i++)
            {
                float x = Mathf.Lerp(-ex, ex, i / (nx - 1f));
                b.Box("concrete_dark", new Vector3(x, beamY, ZC), new Vector3(1f, 0.8f, DZ));
                for (int j = 0; j < nz; j++)
                {
                    float z = Mathf.Lerp(z0, z1, j / (nz - 1f));
                    b.Box("concrete", new Vector3(x, top - h * 0.5f, z), new Vector3(col, h, col));
                }
            }
        }

        /// <summary>The cargo ship moored along the quay: deck at 7 m, the bridge tower in the middle, railings all round.</summary>
        static void Ship(MapBuilder b)
        {
            float zc = (ShipZ0 + ShipZ1) * 0.5f, len = ShipX * 2f, wid = ShipZ1 - ShipZ0;
            b.Box("hull", new Vector3(0f, (ShipDeck - 6f) * 0.5f, zc), new Vector3(len, ShipDeck + 6f, wid));
            Trim(b, "hull_red", new Vector3(0f, ShipDeck - 0.15f, zc), new Vector3(len + 0.2f, 0.3f, wid + 0.2f));
            Trim(b, "hull_red", new Vector3(0f, Sea + 0.4f, zc), new Vector3(len + 0.1f, 0.8f, wid + 0.1f)); // waterline
            // bridge tower (z 52..62): walkways of 2 m pass it on both sides
            b.Span("ship_white", new Vector3(-6f, ShipDeck, 52f), new Vector3(6f, ShipDeck + 10f, 62f));
            Trim(b, "glass", new Vector3(0f, ShipDeck + 8f, 51.95f), new Vector3(10f, 1.6f, 0.1f));
            Trim(b, "glass", new Vector3(0f, ShipDeck + 8f, 62.05f), new Vector3(10f, 1.6f, 0.1f));
            b.Span("metal", new Vector3(-6.5f, ShipDeck + 10f, 51.5f), new Vector3(6.5f, ShipDeck + 10.4f, 62.5f));
            b.Cyl("hull_red", new Vector3(0f, ShipDeck + 14f, 59f), 1.4f, 7f);
            Trim(b, "metal", new Vector3(0f, ShipDeck + 15f, 54f), new Vector3(0.3f, 9f, 0.3f));

            // railings (solid bars at 0.5 and 1 m): the only ways on and off are the gangways, a jump and the grapple
            float gap = 1.4f; // half width of the opening for each gangway
            foreach (float y in new[] { 0.5f, 1f })
            {
                b.Box("rail", new Vector3(0f, ShipDeck + y, ShipZ1 - 0.1f), new Vector3(len, 0.1f, 0.1f));
                for (int s = -1; s <= 1; s += 2)
                    b.Box("rail", new Vector3(s * (ShipX - 0.1f), ShipDeck + y, zc), new Vector3(0.1f, 0.1f, wid));
                b.Box("rail", new Vector3(0f, ShipDeck + y, ShipZ0 + 0.1f), new Vector3((GangX - gap) * 2f, 0.1f, 0.1f));
                for (int s = -1; s <= 1; s += 2)
                {
                    float a = GangX + gap, c = ShipX;
                    b.Box("rail", new Vector3(s * (a + c) * 0.5f, ShipDeck + y, ShipZ0 + 0.1f), new Vector3(c - a, 0.1f, 0.1f));
                }
            }
            for (float x = -ShipX + 1f; x <= ShipX - 1f; x += 3f)
            {
                Trim(b, "rail", new Vector3(x, ShipDeck + 0.5f, ShipZ1 - 0.1f), new Vector3(0.08f, 1f, 0.08f));
                if (Mathf.Abs(Mathf.Abs(x) - GangX) > gap) Trim(b, "rail", new Vector3(x, ShipDeck + 0.5f, ShipZ0 + 0.1f), new Vector3(0.08f, 1f, 0.08f));
            }
        }

        /// <summary>The gatehouse in the middle of the south lane: doors on all sides, a flat roof at 6 m.</summary>
        static void Gatehouse(MapBuilder b)
        {
            const float x = 8f, z0 = -52f, z1 = -40f, h = 6f;
            WallX(b, "brick", -x, z0, z1, 0f, h, 0.4f, Door(-46f, 3f, 3.2f));
            WallX(b, "brick", x, z0, z1, 0f, h, 0.4f, Door(-46f, 3f, 3.2f));
            WallZ(b, "brick", z1, -x, x, 0f, h, 0.4f, Door(0f, 3f, 3.2f), Window(-5f, 2f, 1.2f, 2.4f), Window(5f, 2f, 1.2f, 2.4f));
            WallZ(b, "brick", z0, -x, x, 0f, h, 0.4f, Window(0f, 4f, 1.2f, 2.4f));
            b.Span("roof", new Vector3(-x - 0.3f, h, z0 - 0.3f), new Vector3(x + 0.3f, h + 0.4f, z1 + 0.3f));
            b.Box("steel_dark", new Vector3(0f, 0.55f, -47f), new Vector3(5f, 1.1f, 1.2f)); // counter
            b.PointLight(new Vector3(0f, h - 0.8f, -46f), new Color(1f, 0.85f, 0.65f), 10f, 0.9f);
            b.Spawn(2, new Vector3(0f, 0.05f, -44f), 0f, "gate");
        }

        /// <summary>A ship-to-shore crane straddling the quay (legs on the rails at z 30 and 44), its boom along z at 36 m.</summary>
        static void Crane(MapBuilder b, float x)
        {
            const float z0 = 30f, z1 = 44f, top = 30f, zm = (z0 + z1) * 0.5f;
            for (int sx = -1; sx <= 1; sx += 2)
            {
                float lx = x + sx * 6f;
                foreach (float z in new[] { z0, z1 }) b.Box("crane", new Vector3(lx, top * 0.5f, z), new Vector3(1.4f, top, 1.4f));
                b.Box("crane", new Vector3(lx, top, zm), new Vector3(1.2f, 1.2f, z1 - z0 + 1.4f));
                b.Box("crane", new Vector3(lx, 12f, zm), new Vector3(0.6f, 0.6f, z1 - z0));
            }
            foreach (float z in new[] { z0, z1 }) b.Box("crane", new Vector3(x, top, z), new Vector3(13.4f, 1.2f, 1.2f));
            b.Box("crane", new Vector3(x, (top + 0.6f + BoomY - 0.8f) * 0.5f, 37f), new Vector3(8f, BoomY - 0.8f - top - 0.6f, 10f)); // machinery house
            b.Box("crane", new Vector3(x, BoomY, 40f), new Vector3(2.4f, 1.6f, 64f)); // boom: z 8..72
            b.Box("crane", new Vector3(x, BoomY + 6f, 37f), new Vector3(1f, 12f, 1f)); // A-frame mast
            b.Box("crane_cab", new Vector3(x, BoomY - 2.4f, 52f), new Vector3(3f, 2.8f, 3f));
            Trim(b, "glass", new Vector3(x, BoomY - 2.2f, 50.45f), new Vector3(2.4f, 1.2f, 0.1f));
            Trim(b, "metal", new Vector3(x, (BoomY - 0.8f + 16.6f) * 0.5f, 16f), new Vector3(0.15f, BoomY - 0.8f - 16.6f, 0.15f));
            b.Container("cont_yellow", new Vector3(x, 14f, 16f), 0f); // hanging over the yard: a perch for the grapple
            Trim(b, "lamp_hazard", new Vector3(x, BoomY + 12.2f, 37f), new Vector3(0.6f, 0.4f, 0.6f));
        }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            string accent = side == 0 ? "canopy" : "canopy_red";

            // ---------------- spawn warehouse: x -115..-95, z -16..16, closed, roof at 9 ----------------
            const float t = 0.6f;
            WallX(b, "brick", SpawnX1, -SpawnZ, SpawnZ, 0f, SpawnRoof, t, Door(-10f, 4f, 4f), Door(10f, 4f, 4f));
            WallX(b, "brick", SpawnX0 + t * 0.5f, -SpawnZ, SpawnZ, 0f, SpawnRoof, t);
            for (int sz = -1; sz <= 1; sz += 2)
                WallZ(b, "brick", sz * SpawnZ, SpawnX0, SpawnX1 + t * 0.5f, 0f, SpawnRoof, t, Door(-103f, 4f, 4f));
            b.Span("roof_metal", new Vector3(SpawnX0 - 0.3f, SpawnRoof, -SpawnZ - 0.3f), new Vector3(SpawnX1 + 0.6f, SpawnRoof + 0.5f, SpawnZ + 0.3f));
            Trim(b, accent, new Vector3(SpawnX1 + 0.32f, 6.5f, 0f), new Vector3(0.05f, 1.2f, 12f)); // team stripe
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box("steel", new Vector3(SpawnX0 + 1.2f, 1.1f, k * 12f), new Vector3(1.2f, 2.2f, 5f)); // lockers
                b.Crate(new Vector3(-99f, 0f, k * 4f), 1.4f, 10f * k);
                b.PointLight(new Vector3(-105f, SpawnRoof - 1.2f, k * 8f), new Color(1f, 0.85f, 0.65f), 14f, 1.1f);
            }
            Trim(b, accent, new Vector3(-108f, 0.01f, 0f), new Vector3(6f, 0.02f, 24f));
            for (int i = 0; i < 5; i++)
                b.Spawn(side, new Vector3(-108f, 0.05f, -10f + i * 5f), 90f, ((char)('a' + i)).ToString());
            b.Spawn(2, new Vector3(-112f, 0.05f, 13f), 90f, "dock");

            // baffle walls: no straight look into the warehouse from the lanes
            foreach (float z in new[] { -10f, 10f })
            {
                b.Span("concrete_dark", new Vector3(SpawnX1 + 5f, 0f, z - 4.5f), new Vector3(SpawnX1 + 6f, 4.2f, z + 4.5f));
                Trim(b, accent, new Vector3(SpawnX1 + 6.06f, 3.4f, z), new Vector3(0.05f, 0.3f, 9f));
            }
            for (int sz = -1; sz <= 1; sz += 2)
                b.Span("concrete_dark", new Vector3(-107.5f, 0f, sz * (SpawnZ + 5f) - 0.5f), new Vector3(-98.5f, 4.2f, sz * (SpawnZ + 5f) + 0.5f));

            // ---------------- north lane: the quay, a crane and the gangway to the ship ----------------
            Crane(b, -CraneX);
            b.Ramp("metal", new Vector3(-GangX, 0f, 38f), new Vector3(-GangX, ShipDeck, ShipZ0 + 0.3f), 2.6f);
            for (int k = -1; k <= 1; k += 2)
            {
                // handrails (solid): nobody falls off over the water
                float rx = -GangX + k * 1.35f;
                foreach (float y in new[] { 0.5f, 1f })
                    b.Ramp("rail", new Vector3(rx, y, 38f), new Vector3(rx, ShipDeck + y, ShipZ0 + 0.3f), 0.1f, 0.1f);
            }
            b.Container("cont_green", new Vector3(-62f, 0f, 36f), 0f);
            b.Container("cont_blue", new Vector3(-62f, 2.6f, 36f), 0f);
            b.Container("cont_white", new Vector3(-84f, 0f, 38f), 90f);
            b.Crate(new Vector3(-34f, 0f, 38f), 1.4f, 10f);
            b.Crate(new Vector3(-35.4f, 0f, 38.4f), 1.2f, -15f);
            b.Crate(new Vector3(-34.6f, 1.4f, 38.1f), 1.1f, 30f);
            b.Box("concrete_dark", new Vector3(-8f, 0.6f, 40f), new Vector3(1f, 1.2f, 4f));
            for (float x = -106f; x <= -6f; x += 8f)
                if (Mathf.Abs(x + GangX) > 3f) b.Cyl("metal", new Vector3(x, 0.4f, ZN - 0.9f), 0.25f, 0.8f);
            // on the ship: containers and hatch covers
            b.Container("cont_green", new Vector3(-24f, ShipDeck, 59f), 0f);
            b.Container("cont_blue", new Vector3(-24f, ShipDeck + 2.6f, 59f), 0f);
            b.Container("cont_red", new Vector3(-37f, ShipDeck, 55f), 0f);
            b.Box("metal_dark", new Vector3(-12f, ShipDeck + 0.6f, 57f), new Vector3(6f, 1.2f, 7f));
            b.Box("metal_dark", new Vector3(-44f, ShipDeck + 0.6f, 60f), new Vector3(5f, 1.2f, 5f));
            b.Spawn(2, new Vector3(-30f, ShipDeck + 0.05f, 52f), 90f, "deck");
            b.Spawn(2, new Vector3(-76f, 0.05f, 32f), 90f, "quay");

            // ---------------- middle lane: the container yard ----------------
            b.Container("cont_red", new Vector3(-78f, 0f, 16f), 0f);
            b.Container("cont_blue", new Vector3(-78f, 2.6f, 16f), 0f);
            b.Container("cont_green", new Vector3(-78f, 0f, -12f), 0f);
            b.Container("cont_yellow", new Vector3(-64f, 0f, 2f), 90f);
            b.Container("cont_white", new Vector3(-64f, 2.6f, 2f), 90f);
            b.Ramp("metal", new Vector3(-64f, 0f, -11f), new Vector3(-64f, 5.2f, -4.1f), 2f); // up to the stack
            b.Container("cont_blue", new Vector3(-50f, 0f, 18f), 0f);
            b.Container("cont_red", new Vector3(-50f, 2.6f, 18f), 0f);
            b.Container("cont_white", new Vector3(-50f, 0f, -14f), 0f);
            b.Container("cont_green", new Vector3(-38f, 0f, 4f), 90f);
            b.Container("cont_yellow", new Vector3(-26f, 0f, 18f), 0f);
            b.Container("cont_red", new Vector3(-26f, 0f, -10f), 0f);
            b.Container("cont_green", new Vector3(-26f, 2.6f, -10f), 0f);
            b.Container("cont_blue", new Vector3(-12f, 0f, 6f), 90f);
            b.Crate(new Vector3(-5f, 0f, 8f), 1.2f);
            b.Crate(new Vector3(-5f, 0f, 9.3f), 1.2f, 15f);
            b.Crate(new Vector3(-5f, 1.2f, 8.6f), 1.1f, 30f);
            b.Crate(new Vector3(-44f, 0f, 9f), 1.4f, 20f);
            b.Crate(new Vector3(-58f, 0f, -4f), 1.4f, -10f);
            b.Crate(new Vector3(-58.2f, 1.4f, -4.3f), 1.1f, 25f);
            b.Box("concrete_dark", new Vector3(-86f, 0.6f, 2f), new Vector3(1f, 1.2f, 4f));
            b.Spawn(2, new Vector3(-70f, 0.05f, 8f), 90f, "yard_w");
            b.Spawn(2, new Vector3(-44f, 0.05f, -4f), 90f, "yard_m");
            b.Spawn(2, new Vector3(-18f, 0.05f, 20f), 120f, "yard_e");

            // ---------------- south lane: warehouse, office, truck ----------------
            // warehouse x -64..-40, z -54..-36, walls 8 m, a ramp up the south wall to the roof
            const float wx0 = -64f, wx1 = -40f, wz0 = -54f, wz1 = -36f, wh = 8f;
            WallX(b, "brick", wx0, wz0, wz1, 0f, wh, 0.4f, Door(-45f, 4f, 4f));
            WallX(b, "brick", wx1, wz0, wz1, 0f, wh, 0.4f, Door(-45f, 4f, 4f));
            WallZ(b, "brick", wz1, wx0, wx1, 0f, wh, 0.4f, Door(-60f, 3.2f, 3.4f), Door(-44f, 3.2f, 3.4f), Window(-52f, 4f, 2.4f, 4f));
            WallZ(b, "brick", wz0, wx0, wx1, 0f, wh, 0.4f, Window(-52f, 4f, 2.4f, 4f));
            b.Span("roof", new Vector3(wx0 - 0.3f, wh, wz0 - 0.6f), new Vector3(wx1 + 0.3f, wh + 0.4f, wz1 + 0.3f));
            b.Ramp("metal", new Vector3(-42f, 0f, -55.4f), new Vector3(-56f, wh + 0.4f, -55.4f), 2f);
            for (float x = -60f; x <= -44f; x += 8f) b.Box("steel_dark", new Vector3(x, 1.6f, -50f), new Vector3(4f, 3.2f, 1.2f)); // racks
            b.Crate(new Vector3(-56f, 0f, -41f), 1.4f, 10f);
            b.Crate(new Vector3(-48f, 0f, -42f), 1.2f, -20f);
            b.Crate(new Vector3(-48.2f, 1.2f, -42.2f), 1.1f, 15f);
            b.PointLight(new Vector3(-52f, wh - 1f, -45f), new Color(1f, 0.85f, 0.65f), 16f, 1f);
            b.Spawn(2, new Vector3(-52f, 0.05f, -45f), 90f, "warehouse");
            b.Spawn(2, new Vector3(-50f, wh + 0.45f, -45f), 90f, "warehouse_roof");

            // office x -36..-26, z -30..-20, roof at 6.4 with a ramp along its north wall
            b.Shed("concrete_dark", "roof", new Vector3(-31f, 0f, -25f), new Vector3(10f, 6f, 10f));
            b.Ramp("metal", new Vector3(-24.6f, 0f, -18.8f), new Vector3(-35f, 6.4f, -18.8f), 2f);
            b.Spawn(2, new Vector3(-31f, 0.05f, -25f), 90f, "office");

            // truck with a trailer, south of the office
            b.Box("steel_dark", new Vector3(-24f, 1.8f, -47f), new Vector3(10f, 2.8f, 2.6f)); // trailer
            b.Box(accent, new Vector3(-17.4f, 1.4f, -47f), new Vector3(2.6f, 2.8f, 2.6f)); // cab
            Trim(b, "glass", new Vector3(-16.08f, 2f, -47f), new Vector3(0.05f, 0.9f, 2.2f));
            b.Box("concrete_dark", new Vector3(-30f, 0.6f, -58f), new Vector3(4f, 1.2f, 1f));
            b.Box("concrete_dark", new Vector3(-80f, 0.6f, -40f), new Vector3(1f, 1.2f, 4f));
            b.Crate(new Vector3(-86f, 0f, -52f), 1.4f, 5f);
            b.Crate(new Vector3(-86f, 1.4f, -52.2f), 1.1f, 25f);
            b.Spawn(2, new Vector3(-90f, 0.05f, -46f), 90f, "south");
            for (float x = -106f; x <= -10f; x += 8f) b.Cyl("metal", new Vector3(x, 0.4f, ZS + 0.9f), 0.25f, 0.8f);

            // lamp posts
            foreach (var p in new[] { new Vector3(-88f, 0f, 26f), new Vector3(-40f, 0f, 26f), new Vector3(-88f, 0f, -24f), new Vector3(-20f, 0f, -34f) })
            {
                b.Box("metal", p + new Vector3(0f, 6f, 0f), new Vector3(0.3f, 12f, 0.3f));
                Trim(b, "lamp", p + new Vector3(0.7f, 12f, 0f), new Vector3(1.4f, 0.3f, 0.5f));
            }
        }
    }
}
