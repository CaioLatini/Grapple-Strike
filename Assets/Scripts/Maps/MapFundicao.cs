using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Fundição Rubra — a foundry complex of 180 x 100 m split down the middle by a channel of molten metal. Each team
    /// starts in its closed loading dock; four doors (each behind a baffle wall) lead into three halls separated by
    /// 14 m brick walls: the furnace hall (north), the casting floor with its kiln, conveyor and catwalks (middle) and
    /// the scrap store with containers (south). Each hall crosses the channel on its own bridge; crane girders at
    /// 18 m run over everything for the hooks. Falling into the channel kills. Mirrored across x = 0.
    /// </summary>
    public static class MapFundicao
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(58f, 30f, 0f),
            sunColor = new Color(1f, 0.86f, 0.7f),
            sunIntensity = 1.1f,
            ambSky = new Color(0.42f, 0.36f, 0.34f),
            ambEquator = new Color(0.4f, 0.28f, 0.22f),
            ambGround = new Color(0.3f, 0.16f, 0.1f),
            fog = new Color(0.36f, 0.22f, 0.16f),
            fogDensity = 0.007f,
            skyTint = new Color(0.6f, 0.5f, 0.45f),
            skyGround = new Color(0.4f, 0.3f, 0.25f),
            clouds = 0.7f,
            killY = -5f,
            camPos = new Vector3(-70f, 22f, -40f),
            camLook = new Vector3(0f, 2f, 6f),
            flyCenter = new Vector3(0f, 3f, 0f), flyRX = 55f, flyRZ = 32f, flyHeight = 13.5f,   // under the roof: over the hall walls (14 m), below the cranes (18 m)
            thumbPos = new Vector3(-40f, 16.5f, -9f), thumbLook = new Vector3(0f, 2f, 4f),         // the casting hall, from inside
        };

        // half sizes of the hall, height, channel half width, catwalk height, dock depth, hall walls (z)
        const float HX = 90f, HZ = 50f, HH = 26f, Chan = 5f, Walk = 7f, DockX = 70f, LaneZ = 20f, LaneH = 14f;

        public static void Build(MapBuilder b)
        {
            // floor on both banks; solid down to the bottom of the pit
            b.Span("concrete_dark", new Vector3(-HX, -9f, -HZ), new Vector3(-Chan, 0f, HZ));
            b.Span("concrete_dark", new Vector3(Chan, -9f, -HZ), new Vector3(HX, 0f, HZ));
            for (int s = -1; s <= 1; s += 2)
            {
                Trim(b, "paint", new Vector3(s * (Chan + 0.4f), 0.01f, 0f), new Vector3(0.3f, 0.02f, HZ * 2f));
                Trim(b, "steel_dark", new Vector3(s * (Chan + 0.06f), -0.15f, 0f), new Vector3(0.14f, 0.3f, HZ * 2f));
            }
            Trim(b, "lava", new Vector3(0f, -3.6f, 0f), new Vector3(Chan * 2f, 0.2f, HZ * 2f));
            for (float z = -42f; z <= 42f; z += 14f) b.PointLight(new Vector3(0f, -1.2f, z), new Color(1f, 0.45f, 0.12f), 16f, 2.2f);

            // shell: outer walls, pillars and a roof of strips with skylight gaps
            b.Span("brick_dark", new Vector3(-HX - 1f, 0f, HZ), new Vector3(HX + 1f, HH, HZ + 1f));
            b.Span("brick_dark", new Vector3(-HX - 1f, 0f, -HZ - 1f), new Vector3(HX + 1f, HH, -HZ));
            b.Span("brick_dark", new Vector3(HX, 0f, -HZ), new Vector3(HX + 1f, HH, HZ));
            b.Span("brick_dark", new Vector3(-HX - 1f, 0f, -HZ), new Vector3(-HX, HH, HZ));
            for (float x = -60f; x <= 60f; x += 15f)
                for (int sz = -1; sz <= 1; sz += 2)
                    b.Box("steel", new Vector3(x, HH * 0.5f, sz * (HZ - 0.5f)), new Vector3(1f, HH, 1f));
            for (float z = -48f; z <= 48f; z += 12f)
                b.Box("roof_metal", new Vector3(0f, HH + 0.3f, z), new Vector3(HX * 2f + 2f, 0.6f, 6f));
            for (float z = -42f; z <= 42f; z += 12f)
                for (float x = -75f; x <= 75f; x += 15f)
                    Trim(b, "steel_dark", new Vector3(x, HH + 0.1f, z), new Vector3(0.4f, 0.4f, 6f)); // skylight mullions
            for (float z = -42f; z <= 42f; z += 12f)
            {
                // skylights: real glass, nobody leaves through them; it lets the sun through (casts no shadow)
                var pane = b.Box("glass", new Vector3(0f, HH + 0.3f, z), new Vector3(HX * 2f + 2f, 0.2f, 6f));
                pane.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // bridges over the channel: one per hall (the middle one is wider)
            float[] bz = { -36f, 0f, 36f };
            foreach (float z in bz)
            {
                float w = z == 0f ? 7f : 4.5f;
                b.Span("steel", new Vector3(-Chan - 0.6f, -0.5f, z - w * 0.5f), new Vector3(Chan + 0.6f, 0f, z + w * 0.5f));
                Trim(b, "paint", new Vector3(0f, 0.01f, z), new Vector3(Chan * 2f, 0.02f, 0.2f));
                for (int k = -1; k <= 1; k += 2)
                {
                    b.Box("rail", new Vector3(0f, 0.55f, z + k * (w * 0.5f - 0.05f)), new Vector3(Chan * 2f + 1.2f, 0.1f, 0.1f));
                    b.Box("rail", new Vector3(0f, 1.05f, z + k * (w * 0.5f - 0.05f)), new Vector3(Chan * 2f + 1.2f, 0.1f, 0.1f));
                    for (float x = -Chan; x <= Chan; x += 2.5f) Trim(b, "rail", new Vector3(x, 0.55f, z + k * (w * 0.5f - 0.05f)), new Vector3(0.08f, 1.1f, 0.08f));

                }
            }

            // railings along both banks of the channel (open only where the bridges land): solid bars, so falling in takes
            // intent (a jump over them or a grapple swing), never a strafe in a firefight
            for (int s = -1; s <= 1; s += 2)
            {
                float from = -HZ;
                for (int i = 0; i <= bz.Length; i++)
                {
                    float to = i < bz.Length ? bz[i] - (bz[i] == 0f ? 3.5f : 2.25f) : HZ;
                    float len = to - from, mid = (from + to) * 0.5f, x = s * (Chan + 0.15f);
                    if (len > 0.5f)
                    {
                        b.Box("rail", new Vector3(x, 1.05f, mid), new Vector3(0.1f, 0.1f, len));
                        b.Box("rail", new Vector3(x, 0.55f, mid), new Vector3(0.1f, 0.1f, len));
                        for (float pz = from + 0.1f; pz <= to; pz += 2.5f) Trim(b, "rail", new Vector3(x, 0.55f, pz), new Vector3(0.08f, 1.1f, 0.08f));

                    }
                    if (i < bz.Length) from = bz[i] + (bz[i] == 0f ? 3.5f : 2.25f);
                }
            }

            // crane girders over the whole length (hooks), trolleys and the hook block over the middle bridge
            foreach (float z in new[] { -35f, -12f, 12f, 35f })
            {
                b.Box("crane", new Vector3(0f, 18f, z), new Vector3(HX * 2f, 1.4f, 0.9f));
                for (int sx = -1; sx <= 1; sx += 2) b.Box("crane", new Vector3(sx * 40f, 18.9f, z), new Vector3(3f, 1.2f, 2.2f));
            }
            b.Box("crane", new Vector3(0f, 18f, 0f), new Vector3(2.4f, 1.2f, 24f));
            Trim(b, "metal_dark", new Vector3(0f, 14.5f, 0f), new Vector3(0.08f, 6f, 0.08f));
            b.Box("steel_dark", new Vector3(0f, 11.2f, 0f), new Vector3(1.4f, 1f, 0.8f));
            b.Box("lamp_hazard", new Vector3(0f, 10.4f, 0f), new Vector3(0.7f, 0.5f, 0.35f));

            b.Spawn(2, new Vector3(0f, 0.02f, 0f), 90f, "bridge");
            b.Mirror(Side);
        }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            string accent = side == 0 ? "canopy" : "canopy_red";

            // ---------------- loading dock (spawn): x -90..-70, closed, ceiling at 10 ----------------
            float dockTop = 10f;
            WallX(b, "brick_dark", -DockX, -HZ, HZ, 0f, HH, 1f,
                Door(36f, 4f, 4f), Door(10f, 4f, 4f), Door(-10f, 4f, 4f), Door(-36f, 4f, 4f));
            b.Span("roof_metal", new Vector3(-HX, dockTop, -HZ), new Vector3(-DockX - 0.5f, dockTop + 0.5f, HZ));
            for (float z = -40f; z <= 40f; z += 20f) b.PointLight(new Vector3(-80f, dockTop - 1.2f, z), new Color(1f, 0.85f, 0.65f), 16f, 1.1f);
            // rolling doors, lockers, a forklift and pallets
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 rd = new Vector3(-HX + 0.06f, 3.5f, k * 24f);
                Trim(b, "roof_metal", rd, new Vector3(0.1f, 7f, 9f));
                for (float y = 0.5f; y < 7f; y += 0.9f) Trim(b, "steel_dark", new Vector3(-HX + 0.12f, y, k * 24f), new Vector3(0.05f, 0.08f, 9f));
                Trim(b, accent, new Vector3(-HX + 0.14f, 7.3f, k * 24f), new Vector3(0.05f, 0.6f, 9.4f));
                b.Box("steel", new Vector3(-HX + 0.6f, 1.1f, k * 42f), new Vector3(1.2f, 2.2f, 5f));
                b.Crate(new Vector3(-76f, 0f, k * 24f), 1.4f, 10f * k);
                b.Crate(new Vector3(-77.4f, 0f, k * 25.6f), 1.2f, -20f * k);
            }
            b.Box(accent, new Vector3(-84f, 0.8f, -30f), new Vector3(2.2f, 1.6f, 3.4f)); // forklift
            b.Box("steel_dark", new Vector3(-84f, 2.2f, -31.4f), new Vector3(1.6f, 1.6f, 0.15f));
            Trim(b, accent, new Vector3(-DockX - 0.56f, 6f, 0f), new Vector3(0.05f, 1.2f, 30f)); // team stripe
            for (int i = 0; i < 5; i++)
                b.Spawn(side, new Vector3(-82f, 0f, -12f + i * 6f), 90f, ((char)('a' + i)).ToString());
            b.Spawn(2, new Vector3(-86f, 0f, 34f), 90f, "dock");

            // baffle walls in front of the dock doors: no straight look into the dock from the halls
            foreach (float z in new[] { 36f, 10f, -10f, -36f })
            {
                b.Span("brick_dark", new Vector3(-DockX + 4.5f, 0f, z - 4.5f), new Vector3(-DockX + 5.5f, 4.2f, z + 4.5f));
                Trim(b, "paint", new Vector3(-DockX + 4.44f, 3.2f, z), new Vector3(0.05f, 0.3f, 9f));
            }

            // ---------------- hall walls (z = ±20, from the dock to the channel) ----------------
            for (int sz = -1; sz <= 1; sz += 2)
            {
                WallZ(b, "brick_dark", sz * LaneZ, -DockX, -Chan, 0f, LaneH, 1f, Door(-52f, 4f, 4f), Door(-22f, 4f, 4f));
                Trim(b, "steel_dark", new Vector3((-DockX - Chan) * 0.5f, LaneH + 0.1f, sz * LaneZ), new Vector3(DockX - Chan, 0.2f, 1.2f));
            }

            // ---------------- north: furnace hall (z 20..50) ----------------
            Vector3[] furnaces = { new Vector3(-50f, 0f, 37f), new Vector3(-26f, 0f, 41f) };
            foreach (var f in furnaces)
            {
                b.Cyl("brick_dark", f + Vector3.up * 6f, 4.5f, 12f);
                b.Cyl("steel_dark", f + Vector3.up * 12.4f, 4.8f, 0.8f);
                b.Cyl("steel", f + Vector3.up * 19f, 1.2f, 12f);
                Trim(b, "lava_glow", f + new Vector3(4.12f, 1.6f, -1.6f), new Vector3(0.9f, 1.6f, 2.2f), -20f);
                b.Box("steel", f + new Vector3(5.4f, 0.4f, -2.6f), new Vector3(1.6f, 0.8f, 3.4f), -20f); // pouring trough
                Trim(b, "lava_glow", f + new Vector3(5.4f, 0.82f, -2.6f), new Vector3(1f, 0.04f, 2.8f), -20f);
                b.PointLight(f + new Vector3(6f, 2f, -3f), new Color(1f, 0.5f, 0.15f), 13f, 2.4f);
            }
            b.Box("ingot", new Vector3(-38f, 0.8f, 30f), new Vector3(2.4f, 1.6f, 1.6f), 12f);
            b.Box("ingot", new Vector3(-62f, 0.55f, 27f), new Vector3(2.4f, 1.1f, 1.6f), -8f);
            b.Box("concrete", new Vector3(-14f, 0.7f, 30f), new Vector3(1.6f, 1.4f, 3.2f));
            b.Box("concrete", new Vector3(-12f, 0.7f, 44f), new Vector3(3.2f, 1.4f, 1.6f));
            b.Crate(new Vector3(-44f, 0f, 26f), 1.4f, 10f);
            b.Crate(new Vector3(-45.3f, 1.4f, 26.3f), 1.1f, 30f);
            // catwalk along the north wall with a ramp, over the furnaces' backs
            b.Span("grate", new Vector3(-52f, Walk - 0.3f, 45.5f), new Vector3(-10f, Walk, 48.5f));
            b.Ramp("grate", new Vector3(-66f, 0.02f, 47f), new Vector3(-52f, Walk, 47f), 3f, 0.3f);
            b.Box("rail", new Vector3(-31f, Walk + 1f, 45.55f), new Vector3(42f, 0.1f, 0.1f));
            for (float x = -50f; x <= -12f; x += 4f) Trim(b, "rail", new Vector3(x, Walk + 0.5f, 45.55f), new Vector3(0.08f, 1f, 0.08f));
            for (float x = -48f; x <= -12f; x += 12f) b.Box("steel", new Vector3(x, Walk * 0.5f - 0.15f, 46f), new Vector3(0.4f, Walk - 0.3f, 0.4f));
            b.Spawn(2, new Vector3(-60f, 0f, 29f), 90f, "furnace_w");
            b.Spawn(2, new Vector3(-16f, 0f, 36f), 120f, "furnace_e");
            b.Spawn(2, new Vector3(-40f, Walk + 0.05f, 47f), 90f, "furnace_walk");
            for (float x = -58f; x <= -18f; x += 20f) b.PointLight(new Vector3(x, 12f, 34f), new Color(1f, 0.82f, 0.6f), 22f, 1f);

            // ---------------- middle: casting floor (z -20..20) ----------------
            // the kiln: a brick block that breaks the long look down the hall
            b.Span("brick_dark", new Vector3(-30f, 0f, -6f), new Vector3(-16f, 12f, 6f));
            b.Span("steel_dark", new Vector3(-30.3f, 12f, -6.3f), new Vector3(-15.7f, 12.6f, 6.3f));
            Trim(b, "lava_glow", new Vector3(-15.94f, 1.8f, 0f), new Vector3(0.1f, 2.2f, 3.2f));
            Trim(b, "lava_glow", new Vector3(-30.06f, 1.8f, 0f), new Vector3(0.1f, 2.2f, 3.2f));
            b.Cyl("steel", new Vector3(-23f, 18f, 0f), 1.3f, 12f); // chimney into the roof
            b.PointLight(new Vector3(-14f, 2.5f, 0f), new Color(1f, 0.5f, 0.15f), 12f, 2.2f);
            // conveyor with hot ingots (low cover along the north side) and its press
            b.Box("steel_dark", new Vector3(-48f, 0.55f, 12f), new Vector3(24f, 1.1f, 2.2f));
            Trim(b, "rubber", new Vector3(-48f, 1.12f, 12f), new Vector3(24f, 0.04f, 1.8f));
            for (float x = -58f; x <= -38f; x += 4f) Trim(b, "lava_glow", new Vector3(x, 1.3f, 12f), new Vector3(1.4f, 0.32f, 0.7f));
            b.Box("steel", new Vector3(-48f, 2.6f, 12f), new Vector3(3f, 3f, 2.8f));
            Trim(b, accent, new Vector3(-48f, 4.15f, 12f), new Vector3(3.05f, 0.12f, 2.85f));
            // ingot stacks and molds (south side)
            Vector3[] stacks = { new Vector3(-56f, 0f, -8f), new Vector3(-44f, 0f, -13f), new Vector3(-38f, 0f, -4f), new Vector3(-10f, 0f, -12f), new Vector3(-10f, 0f, 9f) };
            for (int i = 0; i < stacks.Length; i++)
            {
                Vector3 p = stacks[i];
                float h = i % 2 == 0 ? 1.6f : 1.1f;
                b.Box("ingot", p + Vector3.up * (h * 0.5f), new Vector3(2.4f, h, 1.6f), i * 15f);
                Trim(b, "steel_dark", p + Vector3.up * (h + 0.05f), new Vector3(2.45f, 0.1f, 1.65f), i * 15f);
            }
            b.Box("concrete", new Vector3(-60f, 0.7f, 2f), new Vector3(1.6f, 1.4f, 3.2f));
            // catwalks along both hall walls at 7 m, a ramp up to each, and a crossing over the kiln
            for (int sz = -1; sz <= 1; sz += 2)
            {
                float z = sz * (LaneZ - 2.2f);
                b.Span("grate", new Vector3(-48f, Walk - 0.3f, z - 1.5f), new Vector3(-12f, Walk, z + 1.5f));
                b.Ramp("grate", new Vector3(-62f, 0.02f, z), new Vector3(-48f, Walk, z), 3f, 0.3f);
                b.Box("rail", new Vector3(-30f, Walk + 1f, z - sz * 1.45f), new Vector3(36f, 0.1f, 0.1f));
                for (float x = -46f; x <= -14f; x += 4f) Trim(b, "rail", new Vector3(x, Walk + 0.5f, z - sz * 1.45f), new Vector3(0.08f, 1f, 0.08f));
                for (float x = -44f; x <= -14f; x += 10f) b.Box("steel", new Vector3(x, Walk * 0.5f - 0.15f, z - sz * 1.2f), new Vector3(0.4f, Walk - 0.3f, 0.4f));
            }
            // the crucible hanging over the floor (landing spot for grapplers)
            Vector3 cr = new Vector3(-44f, 9.4f, 0f);
            b.Cyl("steel_dark", cr, 2f, 2.6f);
            Trim(b, "lava_glow", cr + Vector3.up * 1.32f, new Vector3(2.6f, 0.04f, 2.6f));
            for (int k = -1; k <= 1; k += 2) Trim(b, "metal_dark", cr + new Vector3(0f, 4.45f, k * 1.8f), new Vector3(0.08f, 6.3f, 0.08f));
            b.Box("crane", new Vector3(-44f, 17.1f, 0f), new Vector3(1.6f, 0.8f, 24f));
            b.PointLight(cr + Vector3.up * 2.5f, new Color(1f, 0.55f, 0.2f), 9f, 1.4f);
            for (int sz = -1; sz <= 1; sz += 2) b.PointLight(new Vector3(-40f, 12f, sz * 10f), new Color(1f, 0.82f, 0.6f), 22f, 1.1f);
            b.Spawn(2, new Vector3(-56f, 0f, 4f), 90f, "cast_w");
            b.Spawn(2, new Vector3(-34f, 0f, -14f), 60f, "cast_s");
            b.Spawn(2, new Vector3(-12f, 0f, 2f), 90f, "cast_e");
            b.Spawn(2, new Vector3(-40f, Walk + 0.05f, 17.8f), 90f, "cast_walk");

            // ---------------- south: scrap store (z -50..-20) ----------------
            b.Container("cont_red", new Vector3(-56f, 0f, -30f), 0f);
            b.Container("cont_blue", new Vector3(-56f, 2.6f, -30f), 0f);
            b.Container("cont_green", new Vector3(-40f, 0f, -42f), 90f);
            b.Container("cont_yellow", new Vector3(-26f, 0f, -28f), 0f);
            b.Container("cont_white", new Vector3(-14f, 0f, -44f), 90f);
            b.Container("cont_red", new Vector3(-14f, 2.6f, -44f), 90f);
            // scrap heaps (steps up onto the containers) and pallets
            b.Box("metal_dark", new Vector3(-48f, 0.6f, -24.5f), new Vector3(3f, 1.2f, 2.4f), 10f);
            b.Box("metal_dark", new Vector3(-50.5f, 1.3f, -24f), new Vector3(2f, 2.6f, 2f), -15f);
            b.Box("metal_dark", new Vector3(-30f, 0.7f, -36f), new Vector3(2.6f, 1.4f, 2.6f), 30f);
            b.Crate(new Vector3(-64f, 0f, -44f), 1.4f, 5f);
            b.Crate(new Vector3(-64f, 1.4f, -44.2f), 1.1f, 25f);
            b.Crate(new Vector3(-22f, 0f, -37f), 1.4f, -12f);
            b.Box("concrete", new Vector3(-10f, 0.7f, -30f), new Vector3(1.6f, 1.4f, 3.2f));
            for (float x = -58f; x <= -18f; x += 20f) b.PointLight(new Vector3(x, 12f, -35f), new Color(1f, 0.82f, 0.6f), 22f, 1f);
            b.Spawn(2, new Vector3(-62f, 0f, -36f), 90f, "store_w");
            b.Spawn(2, new Vector3(-32f, 0f, -46f), 60f, "store_s");
            b.Spawn(2, new Vector3(-18f, 0f, -24f), 120f, "store_e");
        }
    }
}
