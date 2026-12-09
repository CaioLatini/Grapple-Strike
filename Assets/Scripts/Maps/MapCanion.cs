using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Cânion Sagrado — temple ruins in a desert canyon of 260 x 140 m between two cliff walls. Each team starts in a
    /// shrine cut into the end cliff (its mouth is screened by a stone block and two wing walls). In the center stands a
    /// stepped pyramid with a sanctum on top and a tunnel through its base (a pillar in the middle chamber breaks the
    /// long look). North: a raised rock shelf with ruined columns. Middle: colonnades, obelisks and a small chapel with
    /// roof access. South: a slot canyon of rock fins and a fallen colonnade. A natural rock arch crosses the whole canyon
    /// at 27 m on each side, reached by a ledge ramp along the south cliff (invisible railings keep people on it).
    /// Mirrored across x = 0.
    /// </summary>
    public static class MapCanion
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(50f, -35f, 0f),
            sunColor = new Color(1f, 0.92f, 0.78f),
            sunIntensity = 1.3f,
            ambSky = new Color(0.62f, 0.67f, 0.78f),
            ambEquator = new Color(0.62f, 0.52f, 0.42f),
            ambGround = new Color(0.38f, 0.28f, 0.2f),
            fog = new Color(0.9f, 0.78f, 0.62f),
            fogDensity = 0.003f,
            skyTint = new Color(0.5f, 0.6f, 0.85f),
            skyGround = new Color(0.6f, 0.5f, 0.4f),
            clouds = 0.3f,
            killY = -5f, // 5 m below the sand
            camPos = new Vector3(-150f, 60f, -105f),
            camLook = new Vector3(0f, 6f, 0f),
            flyCenter = new Vector3(0f, 8f, 0f), flyRX = 95f, flyRZ = 48f, flyHeight = 32f,   // between the cliffs, over the arches
            thumbPos = new Vector3(-36f, 22f, -30f), thumbLook = new Vector3(0f, 9f, 0f),     // the pyramid
        };

        // canyon half sizes, shelf height, the arch (x, slab top), pyramid tier heights
        const float HX = 130f, HZ = 70f, Shelf = 6f, ArchX = 48f, ArchTop = 27f, T1 = 4f, T2 = 7.5f, T3 = 11f, Top = 12f;
        const float Rail = 1f;

        public static void Build(MapBuilder b)
        {
            b.Box("sand", new Vector3(0f, -0.5f, 0f), new Vector3(HX * 2f + 20f, 1f, HZ * 2f + 20f));
            // no invisible walls: the sand ends 10 m behind the cliffs; whoever goes over them falls into the void

            Pyramid(b);
            // z-face ramps onto the first tier
            foreach (int s in new[] { -1, 1 })
                b.Ramp("stone", new Vector3(0f, 0f, s * 27f), new Vector3(0f, T1, s * 20f), 4f);

            // north courtyard between the shelves: obelisk and a broken wall
            b.Box("stone_dark", new Vector3(0f, 9f, 54f), new Vector3(2f, 18f, 2f));
            b.BoxR("gold", new Vector3(0f, 18.6f, 54f), new Vector3(1.3f, 1.3f, 1.3f), Quaternion.Euler(45f, 45f, 0f));
            b.Box("stone", new Vector3(0f, 1.2f, 40f), new Vector3(8f, 2.4f, 1f));
            // south: a fallen colossal head in the middle of the slot canyon
            b.Box("stone_dark", new Vector3(0f, 2.5f, -50f), new Vector3(7f, 5f, 7f), 12f);
            b.Box("stone", new Vector3(0f, 0.6f, -42f), new Vector3(4f, 1.2f, 1f));

            b.Spawn(2, new Vector3(0f, Top + 0.05f, 2.5f), 90f, "sanctum");
            b.Spawn(2, new Vector3(0f, 0.05f, 46f), 180f, "obelisk");
            b.Spawn(2, new Vector3(0f, 0.05f, -60f), 0f, "head");
            b.Mirror(Side);
        }

        /// <summary>The stepped pyramid (40 m base, three tiers and the sanctum), with a tunnel through its base.</summary>
        static void Pyramid(MapBuilder b)
        {
            // tier 1, cut by the tunnel (z ±2, 3.2 m tall) and the middle chamber (x ±4, z ±5)
            for (int s = -1; s <= 1; s += 2)
            {
                b.Span("stone", new Vector3(-20f, 0f, s * 5f), new Vector3(20f, T1, s * 20f));
                b.Span("stone", new Vector3(-20f, 0f, s * 2f), new Vector3(-4f, T1, s * 5f));
                b.Span("stone", new Vector3(4f, 0f, s * 2f), new Vector3(20f, T1, s * 5f));
            }
            b.Span("stone", new Vector3(-20f, 3.2f, -5f), new Vector3(20f, T1, 5f)); // tunnel and chamber ceiling
            b.Span("stone_dark", new Vector3(-1f, 0f, -1f), new Vector3(1f, 3.2f, 1f)); // the pillar in the chamber
            Trim(b, "gold", new Vector3(0f, 1.6f, -1.02f), new Vector3(0.8f, 0.8f, 0.05f));
            Trim(b, "gold", new Vector3(0f, 1.6f, 1.02f), new Vector3(0.8f, 0.8f, 0.05f));
            b.PointLight(new Vector3(0f, 2.6f, 3.5f), new Color(1f, 0.7f, 0.4f), 8f, 1.2f);
            b.PointLight(new Vector3(0f, 2.6f, -3.5f), new Color(1f, 0.7f, 0.4f), 8f, 1.2f);

            b.Span("stone_dark", new Vector3(-15f, T1, -15f), new Vector3(15f, T2, 15f));
            b.Span("stone", new Vector3(-10f, T2, -10f), new Vector3(10f, T3, 10f));
            b.Span("stone_dark", new Vector3(-6f, T3, -6f), new Vector3(6f, Top, 6f));
            // sanctum: four columns, a roof and the idol
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box("stone_dark", new Vector3(sx * 4.6f, Top + 3f, sz * 4.6f), new Vector3(1.2f, 6f, 1.2f));
            b.Box("stone", new Vector3(0f, Top + 6.3f, 0f), new Vector3(11f, 0.6f, 11f));
            b.Box("stone_dark", new Vector3(0f, Top + 7.1f, 0f), new Vector3(7f, 1f, 7f));
            b.Box("gold", new Vector3(0f, Top + 8.1f, 0f), new Vector3(3f, 1f, 3f));
            b.BoxR("gold", new Vector3(0f, Top + 9.4f, 0f), new Vector3(1.6f, 1.6f, 1.6f), Quaternion.Euler(45f, 45f, 0f));
            b.Box("stone_dark", new Vector3(0f, Top + 0.4f, 0f), new Vector3(2.4f, 0.8f, 1.2f)); // altar
        }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            string accent = side == 0 ? "canopy" : "canopy_red";
            var rng = new System.Random(11); // same sequence on both halves

            // ---------------- cliffs: north and south walls, the end wall behind the shrine ----------------
            for (int i = 0; i < 10; i++)
            {
                float cx = -126f + i * 13.3f;
                for (int s = -1; s <= 1; s += 2)
                {
                    float h = 34f + (float)rng.NextDouble() * 18f;
                    float d = 10f + (float)rng.NextDouble() * 4f;
                    float yaw = ((float)rng.NextDouble() - 0.5f) * 8f;
                    string m = rng.NextDouble() > 0.5 ? "rock" : "rock_dark";
                    b.Box(m, new Vector3(cx, h * 0.5f, s * (HZ + d * 0.5f + 0.6f)), new Vector3(15f, h, d), yaw);
                }
            }
            b.Box("rock", new Vector3(-HX - 2.5f, 25f, 0f), new Vector3(5f, 50f, HZ * 2f + 10f));
            // grapple perches on the cliffs
            b.Box("rock_dark", new Vector3(-104f, 18f, HZ - 2f), new Vector3(9f, 1.5f, 4f));
            b.Box("rock_dark", new Vector3(-20f, 20f, HZ - 1.5f), new Vector3(8f, 1.5f, 3f));
            b.Box("rock_dark", new Vector3(-110f, 14f, -HZ + 2f), new Vector3(8f, 1.5f, 4f));
            b.Box("rock_dark", new Vector3(-22f, 17f, -HZ + 1.5f), new Vector3(8f, 1.5f, 3f));

            // ---------------- spawn shrine: x -130..-108, z -14..14, rock ceiling at 8 ----------------
            b.Span("rock_dark", new Vector3(-HX, 0f, 14f), new Vector3(-108f, 16f, 30f));
            b.Span("rock_dark", new Vector3(-HX, 0f, -30f), new Vector3(-108f, 16f, -14f));
            b.Span("rock", new Vector3(-HX, 8f, -14f), new Vector3(-108f, 16f, 14f));
            b.Span("stone", new Vector3(-HX, 0f, -14f), new Vector3(-108f, 0.1f, 14f));
            b.Box("stone_dark", new Vector3(-108.6f, 7.4f, 0f), new Vector3(1.2f, 1.2f, 28f)); // lintel
            for (int k = -1; k <= 1; k += 2)
            {
                b.Box("stone", new Vector3(-108.6f, 3.4f, k * 7f), new Vector3(1.2f, 6.8f, 1.2f));
                b.PointLight(new Vector3(-122f, 6f, k * 9f), new Color(1f, 0.7f, 0.4f), 14f, 1.3f);
                Trim(b, accent, new Vector3(-129.9f, 4f, k * 7f), new Vector3(0.05f, 5f, 2f)); // banners
            }
            b.Box("stone_dark", new Vector3(-127f, 1f, 0f), new Vector3(2f, 2f, 4f)); // altar at the back
            Trim(b, "gold", new Vector3(-127f, 2.4f, 0f), new Vector3(0.8f, 0.8f, 0.8f));
            for (int i = 0; i < 5; i++)
                b.Spawn(side, new Vector3(-120f, 0.15f, -8f + i * 4f), 90f, ((char)('a' + i)).ToString());
            b.Spawn(2, new Vector3(-124f, 0.15f, 11f), 90f, "shrine");
            // screen in front of the mouth and two wing walls: no straight look into the shrine
            b.Span("stone_dark", new Vector3(-101f, 0f, -8f), new Vector3(-99f, 5f, 8f));
            Trim(b, accent, new Vector3(-98.97f, 4f, 0f), new Vector3(0.05f, 0.5f, 16f));
            for (int k = -1; k <= 1; k += 2)
                b.Span("stone", new Vector3(-93f, 0f, k * 10f), new Vector3(-92f, 4.5f, k * 22f));

            // ---------------- north: raised shelf at 6 m with ruined columns ----------------
            b.Span("rock_dark", new Vector3(-96f, 0f, 42f), new Vector3(-30f, Shelf, HZ));
            b.Ramp("rock", new Vector3(-86f, 0f, 30f), new Vector3(-86f, Shelf, 42f), 4f, 1f);
            b.Ramp("rock", new Vector3(-36f, 0f, 30f), new Vector3(-36f, Shelf, 42f), 4f, 1f);
            for (float x = -90f; x <= -36f; x += 9f)
            {
                bool broken = rng.NextDouble() < 0.4 && (x < -73f || x > -53f); // the ones under the architrave stand
                float h = broken ? 1.5f + (float)rng.NextDouble() * 2.5f : 8f;
                b.Cyl("stone", new Vector3(x, Shelf + h * 0.5f, 46f), 0.8f, h);
                if (!broken) b.Box("stone_dark", new Vector3(x, Shelf + h + 0.3f, 46f), new Vector3(2f, 0.6f, 2f));
            }
            b.Box("stone_dark", new Vector3(-63f, Shelf + 8.9f, 46f), new Vector3(20f, 1.2f, 2f)); // a surviving architrave
            CylR(b, "stone", new Vector3(-70f, Shelf + 0.8f, 56f), 0.8f, 9f, Quaternion.Euler(0f, 30f, 0f) * Quaternion.Euler(0f, 0f, 90f));
            b.Box("stone", new Vector3(-57f, Shelf + 1f, 60f), new Vector3(6f, 2f, 1f), 15f);
            b.Box("stone", new Vector3(-80f, Shelf + 1f, 62f), new Vector3(1f, 2f, 5f));
            b.Spawn(2, new Vector3(-60f, Shelf + 0.05f, 62f), 90f, "shelf");

            // ---------------- the rock arch across the canyon (x -51..-45, top at 27) ----------------
            float ax0 = -ArchX - 3f, ax1 = -ArchX + 3f, az0 = -66f;
            b.Span("rock", new Vector3(ax0, ArchTop - 3f, az0), new Vector3(ax1, ArchTop, HZ));
            foreach (float z in new[] { -46f, 30f })
                b.Box("rock_dark", new Vector3(-ArchX, (ArchTop - 3f) * 0.5f, z), new Vector3(6f, ArchTop - 3f, 6f));
            b.Box("rock_dark", new Vector3(-ArchX, (ArchTop - 3f + Shelf) * 0.5f, 58f), new Vector3(6f, ArchTop - 3f - Shelf, 6f));
            b.Box("cloth", new Vector3(-ArchX, ArchTop - 7f, 3f), new Vector3(0.1f, 6f, 2f));
            // ledge ramp up the south cliff to the arch
            const float rz = -64f;
            b.Ramp("rock_dark", new Vector3(-92f, 0f, rz), new Vector3(ax0, ArchTop, rz), 3f, 1f);
            // stone parapets (1 m, solid) along the arch and the outer edge of the ramp: nobody slips off by accident
            b.Box("rock_dark", new Vector3(ax1 - 0.2f, ArchTop + Rail * 0.5f, (az0 + HZ) * 0.5f), new Vector3(0.4f, Rail, HZ - az0));
            b.Box("rock_dark", new Vector3(ax0 + 0.2f, ArchTop + Rail * 0.5f, (rz + 1.6f + HZ) * 0.5f), new Vector3(0.4f, Rail, HZ - rz - 1.6f));
            b.Box("rock_dark", new Vector3(-ArchX, ArchTop + Rail * 0.5f, az0 + 0.2f), new Vector3(6f, Rail, 0.4f));
            b.Ramp("rock_dark", new Vector3(-86f, ArchTop * 6f / (ax0 + 92f) + Rail, rz + 1.3f), new Vector3(ax0, ArchTop + Rail, rz + 1.3f), 0.4f, Rail); // the first 6 m stay open to step on
            b.Spawn(2, new Vector3(-ArchX, ArchTop + 0.05f, 0f), 90f, "arch");

            // ---------------- middle: colonnades, obelisks, the chapel ----------------
            for (int i = 0; i < 10; i++)
            {
                float x = -90f + i * 6.5f;
                for (int s = -1; s <= 1; s += 2)
                {
                    bool broken = rng.NextDouble() < 0.35;
                    float h = broken ? 2f + (float)rng.NextDouble() * 3f : 7f;
                    b.Cyl("stone", new Vector3(x, h * 0.5f, s * 16f), 0.7f, h);
                    if (!broken) b.Box("stone_dark", new Vector3(x, h + 0.3f, s * 16f), new Vector3(1.8f, 0.6f, 1.8f));
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box("stone_dark", new Vector3(-28f, 10f, s * 28f), new Vector3(1.6f, 20f, 1.6f));
                b.BoxR("gold", new Vector3(-28f, 20.5f, s * 28f), new Vector3(1.1f, 1.1f, 1.1f), Quaternion.Euler(45f, 45f, 0f));
            }
            // chapel (x -71..-61, z -5..5) with doors on both x faces and a ramp to the roof
            b.Shed("stone", "stone_dark", new Vector3(-66f, 0f, 0f), new Vector3(10f, 5f, 10f));
            b.Ramp("stone", new Vector3(-58f, 0f, 5.9f), new Vector3(-68f, 5.4f, 5.9f), 1.6f);
            b.PointLight(new Vector3(-66f, 4f, 0f), new Color(1f, 0.7f, 0.4f), 8f, 1f);
            b.Spawn(2, new Vector3(-66f, 0.05f, -2f), 90f, "chapel");
            // pyramid ramps on the west face: two onto tier 1 (beside the tunnel), then up the middle
            foreach (float z in new[] { -10f, 10f }) b.Ramp("stone", new Vector3(-27f, 0f, z), new Vector3(-20f, T1, z), 4f);
            b.Ramp("stone", new Vector3(-19.6f, T1, 0f), new Vector3(-15f, T2, 0f), 3.5f);
            b.Ramp("stone", new Vector3(-14.6f, T2, 0f), new Vector3(-10f, T3, 0f), 3f);
            b.Ramp("stone", new Vector3(-9.6f, T3, 0f), new Vector3(-6f, Top, 0f), 3f);
            b.PointLight(new Vector3(-14f, 2.5f, 0f), new Color(1f, 0.7f, 0.4f), 9f, 1f);
            // ruins and dunes for cover
            b.Box("stone", new Vector3(-82f, 1f, 6f), new Vector3(5f, 2f, 0.8f), 20f);
            b.Box("stone", new Vector3(-80f, 1f, -9f), new Vector3(4f, 2f, 0.8f), -15f);
            b.Box("stone_dark", new Vector3(-48f, 0.75f, 0f), new Vector3(3f, 1.5f, 3f), 12f);
            b.Box("stone", new Vector3(-40f, 1.25f, -8f), new Vector3(0.8f, 2.5f, 6f));
            b.Box("stone", new Vector3(-40f, 1.25f, 8f), new Vector3(0.8f, 2.5f, 6f));
            b.Box("stone_dark", new Vector3(-30f, 0.6f, -20f), new Vector3(2.5f, 1.2f, 2.5f), 30f);
            b.Box("stone_dark", new Vector3(-30f, 0.6f, 20f), new Vector3(2.5f, 1.2f, 2.5f), -30f);
            b.Box("sand", new Vector3(-100f, 0.3f, 34f), new Vector3(12f, 1f, 7f), 15f);
            b.Box("sand", new Vector3(-56f, 0.3f, 26f), new Vector3(10f, 1f, 6f), -20f);
            b.Box("sand", new Vector3(-56f, 0.3f, -24f), new Vector3(10f, 1f, 6f), 25f);
            b.Spawn(2, new Vector3(-50f, 0.05f, 24f), 90f, "dune");
            b.Spawn(2, new Vector3(-17.5f, T1 + 0.05f, -14f), 90f, "tier");

            // ---------------- south: the slot canyon of rock fins and a fallen colonnade ----------------
            b.Box("rock", new Vector3(-84f, 7f, -42f), new Vector3(16f, 14f, 3f), 18f);
            b.Box("rock_dark", new Vector3(-66f, 7f, -56f), new Vector3(16f, 14f, 3f), -18f);
            b.Box("rock", new Vector3(-30f, 7f, -50f), new Vector3(18f, 14f, 3f), 15f);
            b.Box("rock_dark", new Vector3(-14f, 6f, -38f), new Vector3(10f, 12f, 3f), -10f);
            b.Box("rock", new Vector3(-104f, 5f, -50f), new Vector3(3f, 10f, 12f), 10f);
            for (float x = -88f; x <= -34f; x += 9f)
            {
                bool broken = rng.NextDouble() < 0.5;
                float h = broken ? 1.5f + (float)rng.NextDouble() * 2f : 6f;
                b.Cyl("stone", new Vector3(x, h * 0.5f, -28f), 0.7f, h);
            }
            CylR(b, "stone", new Vector3(-62f, 0.7f, -31f), 0.7f, 7f, Quaternion.Euler(0f, -20f, 0f) * Quaternion.Euler(0f, 0f, 90f));
            b.Box("stone_dark", new Vector3(-76f, 0.7f, -60f), new Vector3(2.5f, 1.4f, 2.5f), 25f);
            b.Box("stone", new Vector3(-40f, 1f, -40f), new Vector3(4f, 2f, 0.8f), -10f);
            b.Spawn(2, new Vector3(-90f, 0.05f, -56f), 90f, "slot_w");
            b.Spawn(2, new Vector3(-44f, 0.05f, -60f), 60f, "slot_e");
        }
    }
}
