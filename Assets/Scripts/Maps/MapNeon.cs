using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Distrito Neon — night skyscraper rooftops, 250 x 130 m. Three routes from each base: a north chain of roofs
    /// ending in a glass skybridge, a south chain ending in an open girder bridge, and the middle (two roofs and the
    /// plaza around the central tower, which blocks the line between the bases). Each base roof hides its spawn
    /// behind a huge neon billboard. Ramps and catwalks join every roof (bots walk them); the gaps between towers are
    /// 70+ m deep and the kill plane is at 10 m, so there is room to swing like a spider before it is too late.
    /// Mirrored across x = 0.
    /// </summary>
    public static class MapNeon
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(38f, 140f, 0f),
            sunColor = new Color(0.5f, 0.55f, 0.85f),
            sunIntensity = 0.5f,
            ambSky = new Color(0.2f, 0.18f, 0.33f),
            ambEquator = new Color(0.16f, 0.12f, 0.22f),
            ambGround = new Color(0.06f, 0.05f, 0.09f),
            fog = new Color(0.1f, 0.07f, 0.17f),
            fogDensity = 0.0062f,
            skyTint = new Color(0.17f, 0.1f, 0.3f),
            skyGround = new Color(0.05f, 0.04f, 0.08f),
            clouds = 0.25f,
            killY = 10f, // the roofs are at 72-84 m: a long drop to swing out of
            camPos = new Vector3(-150f, 140f, -128f),
            camLook = new Vector3(0f, 68f, 0f),
        };

        // no invisible walls: whoever leaves the roofs falls to the street (the kill height is 10 m above it).
        // XB/ZB only place the distant skyline (no colliders) around the playable blocks.
        const float XB = 124f, ZB = 66f;

        public static void Build(MapBuilder b)
        {
            // street far below (no collider: the kill plane is above it)
            Trim(b, "asphalt", new Vector3(0f, -0.5f, 0f), new Vector3(600f, 1f, 600f));
            for (int k = -1; k <= 1; k += 2)
                for (float x = -240f; x <= 240f; x += 24f) Trim(b, "neon_yellow", new Vector3(x, 0.02f, k * 8f), new Vector3(10f, 0.04f, 0.3f));

            // ---------------- center ----------------
            // the tower: too tall to climb on foot, a hook point for everyone, and it splits the middle in two
            Building(b, "building3", new Vector3(0f, 0f, 0f), new Vector3(18f, 112f, 18f));
            b.Cyl("roof", new Vector3(0f, 112.3f, 0f), 6f, 0.4f);
            b.Box("metal", new Vector3(0f, 124f, 0f), new Vector3(0.8f, 24f, 0.8f));
            b.Box("red_light", new Vector3(0f, 136.3f, 0f), new Vector3(1f, 1f, 1f));
            for (int k = -1; k <= 1; k += 2)
            {
                Trim(b, "neon_yellow", new Vector3(k * 9.06f, 96f, 0f), new Vector3(0.1f, 12f, 12f));
                Trim(b, "neon_cyan", new Vector3(0f, 88f, k * 9.06f), new Vector3(12f, 3f, 0.1f));
            }
            b.PointLight(new Vector3(0f, 100f, 0f), new Color(1f, 0.85f, 0.3f), 30f, 1.6f);

            // plaza around the tower (roof of the podium), cover at its corners
            b.Span("roof", new Vector3(-20f, 73.5f, -17f), new Vector3(20f, 74.1f, 17f));
            Trim(b, "neon_pink", new Vector3(0f, 74.12f, 17f), new Vector3(40f, 0.04f, 0.25f));
            Trim(b, "neon_cyan", new Vector3(0f, 74.12f, -17f), new Vector3(40f, 0.04f, 0.25f));
            b.Span("building2", new Vector3(-20f, 60f, -17f), new Vector3(20f, 73.5f, 17f)); // podium
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    b.Box("metal", new Vector3(sx * 14f, 75f, sz * 12.5f), new Vector3(3f, 1.8f, 2f));
                    b.Box("metal", new Vector3(sx * 12f, 75.6f, sz * 3f), new Vector3(1.6f, 3f, 4f));
                }
            // plaza parapet: a low wall all round, open only where the ramps land
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box("metal", new Vector3(0f, 74.6f, k * 16.8f), new Vector3(40f, 1f, 0.4f));
                foreach (var zr in new[] { new Vector2(-17f, -12.5f), new Vector2(-5.5f, 5.5f), new Vector2(12.5f, 17f) })
                    b.Box("metal", new Vector3(k * 19.8f, 74.6f, (zr.x + zr.y) * 0.5f), new Vector3(0.4f, 1f, zr.y - zr.x));
            }
            b.PointLight(new Vector3(0f, 78f, 13f), new Color(1f, 0.3f, 0.8f), 18f, 1.6f);
            b.PointLight(new Vector3(0f, 78f, -13f), new Color(0.3f, 0.9f, 1f), 18f, 1.6f);

            // north: glass skybridge between the two north towers (roofs at 84)
            b.Span("metal", new Vector3(-20f, 83.6f, 37.5f), new Vector3(20f, 84.1f, 42.5f));
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box("glass", new Vector3(0f, 84.8f, 40f + k * 2.45f), new Vector3(40f, 1.4f, 0.1f));
                Trim(b, "metal", new Vector3(0f, 87.6f, 40f + k * 2.45f), new Vector3(40f, 0.2f, 0.2f));
            }
            Trim(b, "metal", new Vector3(0f, 87.7f, 40f), new Vector3(40f, 0.2f, 5f));
            Trim(b, "neon_pink", new Vector3(0f, 83.55f, 40f), new Vector3(40f, 0.1f, 0.3f));
            b.Box("metal", new Vector3(0f, 85f, 40f), new Vector3(2.4f, 1.8f, 1.4f)); // kiosk in the middle
            b.PointLight(new Vector3(0f, 87f, 40f), new Color(1f, 0.3f, 0.8f), 16f, 1.6f);

            // south: open girder bridge (roofs at 76), crates for cover
            b.Span("metal", new Vector3(-20f, 75.6f, -40.5f), new Vector3(20f, 76.1f, -35.5f));
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box("metal", new Vector3(0f, 74.6f, -38f + k * 2.3f), new Vector3(40f, 2f, 0.4f)); // girders under the deck
                b.Box("metal", new Vector3(0f, 77.1f, -38f + k * 2.45f), new Vector3(40f, 0.1f, 0.1f)); // railing: real bars
                b.Box("metal", new Vector3(0f, 76.6f, -38f + k * 2.45f), new Vector3(40f, 0.1f, 0.1f));
                for (float x = -19.5f; x <= 19.5f; x += 3f) Trim(b, "metal", new Vector3(x, 76.6f, -38f + k * 2.45f), new Vector3(0.08f, 1f, 0.08f));
            }
            b.Crate(new Vector3(-3f, 76.1f, -37f), 1.4f, 10f);
            b.Crate(new Vector3(3f, 76.1f, -39f), 1.4f, -10f);
            b.Crate(new Vector3(0f, 76.1f, -38f), 1.1f, 30f);
            b.PointLight(new Vector3(0f, 80f, -38f), new Color(0.3f, 0.9f, 1f), 16f, 1.4f);

            b.Spawn(2, new Vector3(0f, 74.15f, 14f), 180f, "plaza_n");
            b.Spawn(2, new Vector3(0f, 74.15f, -14f), 0f, "plaza_s");

            b.Mirror(Side);
        }

        /// <summary>A tower from the street up to 'size.y' with a roof slab, lit window bands near the top and light
        /// strips below. Windows have no collider.</summary>
        static void Building(MapBuilder b, string m, Vector3 baseCenter, Vector3 size)
        {
            b.Box(m, baseCenter + Vector3.up * size.y * 0.5f, size);
            float top = baseCenter.y + size.y;
            b.Box("roof", baseCenter + Vector3.up * (top + 0.05f), new Vector3(size.x + 0.2f, 0.1f, size.z + 0.2f));
            float hx = size.x * 0.5f, hz = size.z * 0.5f;
            for (float y = top - 4f; y > top - 26f && y > 3f; y -= 4f)
            {
                Trim(b, "window", baseCenter + new Vector3(0f, y, hz + 0.05f), new Vector3(size.x * 0.84f, 1.3f, 0.1f));
                Trim(b, "window", baseCenter + new Vector3(0f, y, -hz - 0.05f), new Vector3(size.x * 0.84f, 1.3f, 0.1f));
                Trim(b, "window", baseCenter + new Vector3(hx + 0.05f, y, 0f), new Vector3(0.1f, 1.3f, size.z * 0.84f));
                Trim(b, "window", baseCenter + new Vector3(-hx - 0.05f, y, 0f), new Vector3(0.1f, 1.3f, size.z * 0.84f));
            }
            float lowTop = top - 28f, lowH = lowTop - 4f;
            if (lowH > 4f)
                for (int i = -1; i <= 1; i++)
                {
                    float y = 4f + lowH * 0.5f;
                    Trim(b, "window", baseCenter + new Vector3(i * size.x * 0.3f, y, hz + 0.05f), new Vector3(0.9f, lowH, 0.1f));
                    Trim(b, "window", baseCenter + new Vector3(i * size.x * 0.3f, y, -hz - 0.05f), new Vector3(0.9f, lowH, 0.1f));
                    Trim(b, "window", baseCenter + new Vector3(hx + 0.05f, y, i * size.z * 0.3f), new Vector3(0.1f, lowH, 0.9f));
                    Trim(b, "window", baseCenter + new Vector3(-hx - 0.05f, y, i * size.z * 0.3f), new Vector3(0.1f, lowH, 0.9f));
                }
        }

        /// <summary>A ramp or catwalk with railings (two solid bars) so nobody slips off by accident. The roof edges
        /// stay open for jumping and swinging.</summary>
        static void Walkway(MapBuilder b, Vector3 from, Vector3 to, float width)
        {
            b.Ramp("metal", from, to, width);
            Vector3 d = to - from;
            var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up;
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 c = (from + to) * 0.5f + right * (k * (width * 0.5f - 0.05f));
                b.BoxR("metal", c + up * 1.05f, new Vector3(0.1f, 0.1f, d.magnitude), rot);
                b.BoxR("metal", c + up * 0.55f, new Vector3(0.1f, 0.1f, d.magnitude), rot);
                Decor(b.BoxR(neonRail, c + up * 0.02f, new Vector3(0.1f, 0.05f, d.magnitude), rot));
            }
        }
        static string neonRail = "neon_pink";

        /// <summary>Roof props: air conditioners and a water tank.</summary>
        static void Ac(MapBuilder b, Vector3 roofPoint, float yaw = 0f) => b.Box("metal", roofPoint + Vector3.up * 0.8f, new Vector3(2.6f, 1.4f, 2f), yaw);

        static void Tank(MapBuilder b, Vector3 roofPoint)
        {
            b.Box("metal", roofPoint + Vector3.up * 0.75f, new Vector3(3.6f, 1.5f, 3.6f));
            b.Cyl("wood", roofPoint + Vector3.up * 4f, 1.7f, 5f);
        }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            string neon = side == 0 ? "neon_pink" : "neon_cyan";
            neonRail = neon;
            Color neonC = side == 0 ? new Color(1f, 0.3f, 0.8f) : new Color(0.3f, 0.9f, 1f);

            // ---------------- base roof (S0): x -112..-88, z -22..22, roof 80 ----------------
            Building(b, "building", new Vector3(-100f, 0f, 0f), new Vector3(24f, 80f, 44f));
            // the billboard: a U of steel and neon at the inner edge hides the spawn from the whole map
            b.Box("metal", new Vector3(-89.6f, 87.1f, 0f), new Vector3(0.8f, 14f, 30f));
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box("metal", new Vector3(-91.6f, 87.1f, k * 15.4f), new Vector3(4.8f, 14f, 0.8f));
                b.Box("metal", new Vector3(-92.5f, 81.6f, k * 9f), new Vector3(5f, 3f, 0.4f)); // braces (also cover)
            }
            Trim(b, neon, new Vector3(-89.15f, 88f, 0f), new Vector3(0.1f, 10f, 27f));
            Trim(b, "neon_yellow", new Vector3(-89.13f, 88f, 0f), new Vector3(0.12f, 1.2f, 22f));
            Trim(b, "neon_yellow", new Vector3(-90.05f, 92.6f, 0f), new Vector3(0.1f, 1f, 26f));
            b.PointLight(new Vector3(-86f, 88f, 0f), neonC, 22f, 2f);
            b.PointLight(new Vector3(-100f, 84f, 0f), new Color(1f, 0.85f, 0.65f), 18f, 1f);
            for (int i = 0; i < 5; i++)
                b.Spawn(side, new Vector3(-104f, 80.15f, -12f + i * 6f), 90f, ((char)('a' + i)).ToString());
            Ac(b, new Vector3(-108f, 80.1f, 16f));
            Ac(b, new Vector3(-108f, 80.1f, -16f));
            Tank(b, new Vector3(-109f, 80.1f, 0f));
            b.Box("metal", new Vector3(-102f, 82f, 19.5f), new Vector3(5f, 3.8f, 3f)); // stair housings
            b.Box("metal", new Vector3(-102f, 82f, -19.5f), new Vector3(5f, 3.8f, 3f));
            b.Spawn(2, new Vector3(-106f, 80.15f, -19f), 60f, "base");

            // ---------------- north chain ----------------
            // N1: x -98..-76, z 34..54, roof 84
            Building(b, "building2", new Vector3(-87f, 0f, 44f), new Vector3(22f, 84f, 20f));
            Walkway(b, new Vector3(-94f, 80.1f, 22f), new Vector3(-94f, 84.1f, 34f), 4f);
            Ac(b, new Vector3(-90f, 84.1f, 50f));
            b.Box("metal", new Vector3(-82f, 85f, 41f), new Vector3(3f, 1.8f, 1.6f));
            Trim(b, neon, new Vector3(-87f, 78f, 54.1f), new Vector3(14f, 4f, 0.1f));
            b.Spawn(2, new Vector3(-88f, 84.15f, 46f), 90f, "n1");
            // N2: x -67..-49, z 34..58, roof 79
            Building(b, "building", new Vector3(-58f, 0f, 46f), new Vector3(18f, 79f, 24f));
            Walkway(b, new Vector3(-76f, 84.1f, 44f), new Vector3(-67f, 79.1f, 44f), 3f);
            Tank(b, new Vector3(-62f, 79.1f, 53f));
            b.Box("metal", new Vector3(-53f, 80f, 40f), new Vector3(2f, 1.8f, 3f));
            b.Spawn(2, new Vector3(-58f, 79.15f, 47f), 90f, "n2");
            // N3: x -40..-20, z 31..49, roof 84 (the skybridge leaves from its east edge)
            Building(b, "building3", new Vector3(-30f, 0f, 40f), new Vector3(20f, 84f, 18f));
            Walkway(b, new Vector3(-49f, 79.1f, 40f), new Vector3(-40f, 84.1f, 40f), 3f);
            b.Box("metal", new Vector3(-26f, 85f, 46f), new Vector3(3f, 1.8f, 2f));
            b.Box("metal", new Vector3(-27f, 85f, 34f), new Vector3(2f, 1.8f, 2.4f));
            Trim(b, "neon_yellow", new Vector3(-20f - 0.06f, 80f, 40f), new Vector3(0.1f, 3f, 12f));
            b.Spawn(2, new Vector3(-33f, 84.15f, 43f), 90f, "n3");

            // ---------------- south chain ----------------
            // Sx1: x -94..-74, z -55..-33, roof 76
            Building(b, "building3", new Vector3(-84f, 0f, -44f), new Vector3(20f, 76f, 22f));
            Walkway(b, new Vector3(-92f, 80.1f, -22f), new Vector3(-92f, 76.1f, -33f), 4f);
            Ac(b, new Vector3(-80f, 76.1f, -50f), 20f);
            b.Box("metal", new Vector3(-86f, 77f, -40f), new Vector3(3f, 1.8f, 1.6f));
            b.Spawn(2, new Vector3(-84f, 76.15f, -47f), 90f, "s1");
            // Sx2: x -68..-44, z -60..-40, roof 72
            Building(b, "building2", new Vector3(-56f, 0f, -50f), new Vector3(24f, 72f, 20f));
            Walkway(b, new Vector3(-74f, 76.1f, -46f), new Vector3(-68f, 72.1f, -46f), 3f);
            Tank(b, new Vector3(-50f, 72.1f, -55f));
            b.Box("metal", new Vector3(-60f, 73f, -50f), new Vector3(1.6f, 1.8f, 4f));
            Trim(b, neon, new Vector3(-56f, 66f, -60.1f), new Vector3(16f, 4f, 0.1f));
            b.Spawn(2, new Vector3(-56f, 72.15f, -46f), 90f, "s2");
            // Sx3: x -36..-20, z -51..-25, roof 76 (the girder bridge leaves from its east edge)
            Building(b, "building", new Vector3(-28f, 0f, -38f), new Vector3(16f, 76f, 26f));
            Walkway(b, new Vector3(-44f, 72.1f, -44f), new Vector3(-36f, 76.1f, -44f), 3f);
            b.Box("metal", new Vector3(-24f, 77f, -30f), new Vector3(2.4f, 1.8f, 2f));
            b.Box("metal", new Vector3(-31f, 77f, -47f), new Vector3(3f, 1.8f, 1.6f));
            b.Spawn(2, new Vector3(-29f, 76.15f, -41f), 90f, "s3");

            // ---------------- middle ----------------
            // M1: x -77..-55, z -15..15, roof 74 (two ramps down from the base, past the billboard)
            Building(b, "building2", new Vector3(-66f, 0f, 0f), new Vector3(22f, 74f, 30f));
            for (int k = -1; k <= 1; k += 2) Walkway(b, new Vector3(-88f, 80.1f, k * 18f), new Vector3(-77f, 74.1f, k * 13f), 3f);
            b.Box("metal", new Vector3(-62f, 75f, 0f), new Vector3(2f, 1.8f, 6f));
            Ac(b, new Vector3(-72f, 74.1f, -9f));
            Ac(b, new Vector3(-72f, 74.1f, 9f));
            Trim(b, neon, new Vector3(-55f + 0.06f, 68f, 0f), new Vector3(0.1f, 6f, 18f));
            b.Spawn(2, new Vector3(-68f, 74.15f, 4f), 90f, "m1");
            // M2: x -48..-32, z -10..10, roof 78 (a step up over the plaza)
            Building(b, "building3", new Vector3(-40f, 0f, 0f), new Vector3(16f, 78f, 20f));
            Walkway(b, new Vector3(-55f, 74.1f, 0f), new Vector3(-48f, 78.1f, 0f), 3f);
            for (int k = -1; k <= 1; k += 2) Walkway(b, new Vector3(-32f, 78.1f, k * 7f), new Vector3(-20f, 74.1f, k * 9f), 3f);
            b.Box("metal", new Vector3(-36f, 79f, 0f), new Vector3(1.6f, 1.8f, 4f));
            b.Spawn(2, new Vector3(-42f, 78.15f, -4f), 90f, "m2");

            // catwalks between the routes (rotations)
            Walkway(b, new Vector3(-60f, 74.1f, 15f), new Vector3(-60f, 79.1f, 34f), 3f);   // M1 -> N2
            Walkway(b, new Vector3(-60f, 74.1f, -15f), new Vector3(-60f, 72.1f, -40f), 3f); // M1 -> Sx2
            Walkway(b, new Vector3(-36f, 78.1f, 10f), new Vector3(-36f, 84.1f, 31f), 3f);   // M2 -> N3
            Walkway(b, new Vector3(-34f, 78.1f, -10f), new Vector3(-34f, 76.1f, -25f), 3f); // M2 -> Sx3
            foreach (var z in new[] { 24.5f, -27.5f })
                Trim(b, neon, new Vector3(-60f, 74f + (z > 0 ? 2.4f : -1.2f), z), new Vector3(0.1f, 0.12f, 1.2f));

            // slim towers in the gaps: hook points and sight blockers (not walkable)
            Building(b, "building", new Vector3(-82f, 0f, 26f), new Vector3(6f, 100f, 6f));
            Building(b, "building2", new Vector3(-82f, 0f, -26f), new Vector3(6f, 96f, 6f));
            Building(b, "building3", new Vector3(-48f, 0f, 22f), new Vector3(6f, 94f, 6f));
            Building(b, "building", new Vector3(-46f, 0f, -24f), new Vector3(6f, 98f, 6f));
            b.Box("red_light", new Vector3(-82f, 100.6f, 26f), new Vector3(0.6f, 0.6f, 0.6f));
            b.Box("red_light", new Vector3(-46f, 98.6f, -24f), new Vector3(0.6f, 0.6f, 0.6f));

            // distant skyline beyond the walls (decoration only, no colliders)
            var rng = new System.Random(7);
            for (int i = 0; i < 18; i++)
            {
                float x = -170f + i * 10f;
                float z = (i % 2 == 0 ? 1f : -1f) * (ZB + 18f + (float)rng.NextDouble() * 50f);
                float h = 50f + (float)rng.NextDouble() * 90f;
                float w = 10f + (float)rng.NextDouble() * 12f;
                Trim(b, "building_far", new Vector3(x, h * 0.5f, z), new Vector3(w, h, w));
                Trim(b, "window", new Vector3(x, h * 0.6f, z - Mathf.Sign(z) * (w * 0.5f + 0.05f)), new Vector3(w * 0.6f, h * 0.5f, 0.1f));
            }
            for (int i = 0; i < 7; i++)
            {
                float z = -66f + i * 22f;
                float h = 60f + (float)rng.NextDouble() * 80f;
                Trim(b, "building_far", new Vector3(-XB - 20f - (float)rng.NextDouble() * 30f, h * 0.5f, z), new Vector3(14f, h, 14f));
            }
        }
    }
}
