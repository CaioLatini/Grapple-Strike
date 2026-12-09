using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Observatório Boreal — a snowy summit plateau surrounded by cliffs. In the middle stands a domed observatory with
    /// four diagonal doors and a raised telescope platform inside. Each side has a cable-car station (spawn), a lab
    /// with a walkable roof, a radio dish on a pedestal, an antenna mast and a frozen pond with very little friction.
    /// The plateau edges are open: a missed jump or a bad grapple ends in the abyss. Mirrored across x = 0.
    /// </summary>
    public static class MapObservatorio
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(14f, -38f, 0f),
            sunColor = new Color(1f, 0.82f, 0.7f),
            sunIntensity = 1.05f,
            ambSky = new Color(0.48f, 0.56f, 0.74f),
            ambEquator = new Color(0.6f, 0.62f, 0.72f),
            ambGround = new Color(0.42f, 0.44f, 0.52f),
            fog = new Color(0.7f, 0.76f, 0.86f),
            fogDensity = 0.0032f,
            skyTint = new Color(0.55f, 0.62f, 0.85f),
            skyGround = new Color(0.7f, 0.72f, 0.8f),
            clouds = 0.45f,
            killY = -20f,
            camPos = new Vector3(-52f, 22f, -38f),
            camLook = new Vector3(0f, 4f, 0f),
        };

        const float PX = 62f, PZ = 40f; // plateau half extents
        const float DrumR = 12f, DrumH = 9f, Plat = 4.5f;

        public static void Build(MapBuilder b)
        {
            // the plateau: rock body with a layer of snow, cliffs all around
            b.Span("rock_grey", new Vector3(-PX, -60f, -PZ), new Vector3(PX, -0.6f, PZ));
            b.Span("snow", new Vector3(-PX, -0.6f, -PZ), new Vector3(PX, 0f, PZ));
            // no invisible walls: whoever leaves the plateau falls down the cliffs and dies 20 m below its edge

            // valley far below and distant peaks (scenery only)
            Decor(b.Box("snow", new Vector3(0f, -90f, 0f), new Vector3(900f, 2f, 900f)));
            var rng = new System.Random(1337);
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.2f;
                float r = 230f + (float)rng.NextDouble() * 140f;
                float h = 70f + (float)rng.NextDouble() * 110f, w = 60f + (float)rng.NextDouble() * 60f;
                Vector3 c = new Vector3(Mathf.Cos(a) * r, -90f + h * 0.35f, Mathf.Sin(a) * r);
                float yaw = (float)rng.NextDouble() * 90f;
                Decor(b.BoxR("rock_grey", c, new Vector3(w, h, w), Quaternion.Euler(45f, yaw, 45f)));
                Decor(b.BoxR("snow", c + Vector3.up * (h * 0.22f), new Vector3(w * 0.62f, h * 0.62f, w * 0.62f), Quaternion.Euler(45f, yaw, 45f)));
            }

            // cliff lips: broken rock along the north and south edges (cover with gaps)
            for (int sz = -1; sz <= 1; sz += 2)
                for (float x = -50f; x <= 50f; x += 20f)
                {
                    float off = sz * (PZ - 1.4f);
                    b.Box("rock_grey", new Vector3(x + 4f * sz, 0.6f, off), new Vector3(5.5f, 1.8f, 2.2f), 12f * sz);
                }

            Observatory(b);

            // neutral cover along the middle line
            for (int sz = -1; sz <= 1; sz += 2)
            {
                b.Box("rock_grey", new Vector3(0f, 1.1f, sz * 26f), new Vector3(6f, 2.2f, 3f));
                Decor(b.Box("snow", new Vector3(0f, 2.25f, sz * 26f), new Vector3(5.6f, 0.15f, 2.6f)));
                b.Crate(new Vector3(3.6f, 0f, sz * 30f), 1.3f, 20f);
                b.Crate(new Vector3(-3.6f, 0f, sz * 30f), 1.3f, -20f);
            }

            b.Spawn(2, new Vector3(0f, 0f, 33f), 180f, "n");
            b.Spawn(2, new Vector3(0f, 0f, -33f), 0f, "s");
            b.Spawn(2, new Vector3(0f, Plat + 0.05f, -3.2f), 90f, "scope");

            b.Mirror(Side);
        }

        /// <summary>The domed drum in the middle: 16 wall segments, doors on the diagonals, platform and telescope inside.</summary>
        static void Observatory(MapBuilder b)
        {
            const int N = 16;
            const float t = 0.8f, doorH = 3.6f;
            float seg = 2f * DrumR * Mathf.Sin(Mathf.PI / N) + 0.12f;
            for (int i = 0; i < N; i++)
            {
                float ang = i * 360f / N;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                Vector3 c = dir * (DrumR - t * 0.5f);
                bool door = i % 4 == 2; // 45°, 135°, 225°, 315°
                if (door)
                {
                    b.Box("dome", c + Vector3.up * (doorH + (DrumH - doorH) * 0.5f), new Vector3(seg, DrumH - doorH, t), ang);
                    Trim(b, "metal_dark", c + dir * 0.42f + Vector3.up * (doorH + 0.15f), new Vector3(seg - 0.6f, 0.3f, 0.1f), ang);
                }
                else
                {
                    b.Box("dome", c + Vector3.up * (DrumH * 0.5f), new Vector3(seg, DrumH, t), ang);
                    if (i % 2 == 1) Trim(b, "window_dark", c + dir * 0.42f + Vector3.up * 6.2f, new Vector3(1.1f, 1.6f, 0.08f), ang);
                }
                if (!door) Trim(b, "lab_wall", c + dir * 0.45f + Vector3.up * 0.4f, new Vector3(seg, 0.8f, 0.12f), ang); // plinth band
            }
            // cornice and the stacked dome
            b.Cyl("lab_wall", new Vector3(0f, DrumH + 0.25f, 0f), DrumR + 0.4f, 0.5f);
            float[] rs = { 12.1f, 11.6f, 10.8f, 9.6f, 8.0f, 6.0f, 3.6f };
            for (int k = 0; k < rs.Length; k++)
                b.Cyl("dome", new Vector3(0f, DrumH + 0.5f + k * 0.85f + 0.42f, 0f), rs[k], 0.86f);
            // the shutter slit: a dark band over the top, following the steps of the dome
            for (int k = 0; k < rs.Length; k++)
                Trim(b, "metal_dark", new Vector3(0f, DrumH + 0.5f + k * 0.85f + 0.42f, 0f), new Vector3(2.2f, 0.88f, rs[k] * 2f + 0.06f));

            // inside: central platform reached by two ramps along the x axis
            b.Cyl("steel", new Vector3(0f, Plat * 0.5f, 0f), 4.8f, Plat);
            Trim(b, "paint", new Vector3(0f, Plat + 0.01f, 0f), new Vector3(9.2f, 0.02f, 0.18f));
            for (int s = -1; s <= 1; s += 2)
            {
                b.Ramp("metal", new Vector3(s * 10.9f, 0.02f, 0f), new Vector3(s * 4.2f, Plat, 0f), 2.6f);
                Trim(b, "metal_dark", new Vector3(s * 7.55f, Plat * 0.5f + 0.9f, 1.36f), new Vector3(6.9f, 0.08f, 0.08f), 0f);
            }
            // railing around the platform (except the ramp ends)
            for (int i = 0; i < 12; i++)
            {
                float ang = i * 30f + 15f;
                if (Mathf.Abs(Mathf.DeltaAngle(ang, 90f)) < 20f || Mathf.Abs(Mathf.DeltaAngle(ang, 270f)) < 20f) continue;
                Vector3 d = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                b.Box("metal_dark", d * 4.6f + Vector3.up * (Plat + 0.5f), new Vector3(2.4f, 1f, 0.1f), ang);
            }
            // telescope: pedestal, fork and a long tube aimed at the slit
            b.Cyl("steel_dark", new Vector3(0f, Plat + 0.7f, 0f), 0.8f, 1.4f);
            b.Box("steel_dark", new Vector3(0f, Plat + 2f, 0f), new Vector3(2.4f, 1.4f, 0.6f));
            CylR(b, "dish_white", new Vector3(0f, Plat + 3.2f, 0.9f), 0.75f, 6f, Quaternion.Euler(55f, 0f, 0f));
            CylR(b, "metal_dark", new Vector3(0f, Plat + 4.9f, 3.35f), 0.82f, 0.6f, Quaternion.Euler(55f, 0f, 0f));
            // consoles along the wall and lights
            for (int s = -1; s <= 1; s += 2)
            {
                b.Box("lab_wall", new Vector3(0f, 0.55f, s * 9.6f), new Vector3(4f, 1.1f, 1f));
                Trim(b, "lamp", new Vector3(0f, 1.12f, s * 9.6f), new Vector3(3.6f, 0.04f, 0.7f));
            }
            b.PointLight(new Vector3(0f, 7.6f, 0f), new Color(0.75f, 0.85f, 1f), 18f, 1.3f);
            b.PointLight(new Vector3(0f, 2.6f, 7f), new Color(0.6f, 0.8f, 1f), 8f, 0.8f);
            b.PointLight(new Vector3(0f, 2.6f, -7f), new Color(0.6f, 0.8f, 1f), 8f, 0.8f);
        }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            var rng = new System.Random(77); // same sequence on both halves: mirrored layout

            // cable-car station at the west cliff (spawn)
            const float sx = -55f;
            b.Span("concrete", new Vector3(sx - 7f, 0f, -9f), new Vector3(sx + 4f, 0.3f, 9f));
            for (int k = -1; k <= 1; k += 2)
                for (int j = -1; j <= 1; j += 2)
                    b.Box("steel", new Vector3(sx + (j < 0 ? -6.4f : 3.4f), 3.3f, k * 8.4f), new Vector3(0.5f, 6f, 0.5f));
            b.Box("metal_dark", new Vector3(sx - 1.5f, 6.5f, 0f), new Vector3(12f, 0.5f, 18.4f));
            Trim(b, side == 0 ? "canopy" : "canopy_red", new Vector3(sx + 4.5f, 6.5f, 0f), new Vector3(0.06f, 0.52f, 18.4f));
            b.Box("lab_wall", new Vector3(sx - 6.2f, 1.6f, 6f), new Vector3(1.2f, 2.6f, 5f)); // ticket booth / machine
            Trim(b, "window_dark", new Vector3(sx - 5.58f, 2.1f, 6f), new Vector3(0.05f, 1f, 3.6f));
            b.Box("steel_dark", new Vector3(sx - 6.2f, 1.2f, -6f), new Vector3(1.4f, 1.8f, 3f));
            // the bull wheel and cables out over the void, with a parked cabin
            CylR(b, "steel_dark", new Vector3(sx - 4f, 5.6f, 0f), 2.4f, 0.3f, Quaternion.identity);
            for (int k = -1; k <= 1; k += 2)
                Trim(b, "metal_dark", new Vector3(sx - 60f, 5.3f, k * 1.6f), new Vector3(110f, 0.08f, 0.08f));
            Trim(b, "steel", new Vector3(sx - 11f, 4.6f, 0f), new Vector3(0.2f, 1.8f, 0.2f));
            b.Box(side == 0 ? "canopy" : "canopy_red", new Vector3(sx - 11f, 2.4f, 0f), new Vector3(2.6f, 2.6f, 3.6f));
            Trim(b, "window_dark", new Vector3(sx - 11f, 2.8f, 0f), new Vector3(2.65f, 1f, 3.2f));
            b.PointLight(new Vector3(sx - 1.5f, 5.6f, 0f), new Color(1f, 0.85f, 0.65f), 14f, 1f);
            b.Spawn(side, new Vector3(sx + 1f, 0.32f, 4f), 90f, "a");
            b.Spawn(side, new Vector3(sx + 1f, 0.32f, -4f), 90f, "b");

            // lab with a walkable roof (ramp along its south face)
            Vector3 lab = new Vector3(-38f, 0f, 20f);
            b.Shed("lab_wall", "metal_dark", lab, new Vector3(12f, 4.5f, 9f));
            for (int k = -1; k <= 1; k += 2) Trim(b, "window_dark", lab + new Vector3(k * 3f, 2.6f, -4.52f), new Vector3(2f, 1.2f, 0.05f));
            b.Ramp("metal", new Vector3(-46.5f, 0.02f, 14.4f), new Vector3(-37.5f, 4.9f, 14.4f), 2.4f);
            b.Box("lab_wall", lab + new Vector3(-2.5f, 0.6f, 2.8f), new Vector3(4f, 1.2f, 1.2f));
            b.Box("steel_dark", lab + new Vector3(3.2f, 1f, 2.6f), new Vector3(1.4f, 2f, 1.6f));
            b.PointLight(lab + new Vector3(0f, 3.6f, 0f), new Color(0.8f, 0.9f, 1f), 10f, 0.9f);
            // rooftop vent and antenna box (roof cover)
            b.Box("steel", lab + new Vector3(2.5f, 5.3f, 1.5f), new Vector3(2f, 1.2f, 2f));

            // radio dish on its pedestal
            Vector3 dish = new Vector3(-40f, 0f, -22f);
            b.Box("concrete", dish + Vector3.up * 1.5f, new Vector3(4f, 3f, 4f));
            b.Box("steel", dish + Vector3.up * 4f, new Vector3(1.2f, 2f, 1.2f));
            CylR(b, "dish_white", dish + new Vector3(1.2f, 6.4f, 0f), 5f, 0.5f, Quaternion.Euler(0f, 0f, 50f));
            CylR(b, "steel_dark", dish + new Vector3(3.6f, 8.3f, 0f), 0.35f, 2.2f, Quaternion.Euler(0f, 0f, 50f));
            b.Ramp("metal", dish + new Vector3(-7.5f, 0.02f, -0.5f), dish + new Vector3(-2f, 3f, -0.5f), 1.8f);
            b.Crate(dish + new Vector3(4.5f, 0f, -3.2f), 1.2f, 10f);
            b.Crate(dish + new Vector3(5.4f, 0f, -1.8f), 1f, 35f);

            // antenna mast with a red beacon
            Vector3 mast = new Vector3(-26f, 0f, 30f);
            b.Box("steel", mast + Vector3.up * 9f, new Vector3(0.7f, 18f, 0.7f));
            b.Box("concrete", mast + Vector3.up * 0.4f, new Vector3(2.4f, 0.8f, 2.4f));
            Trim(b, "lamp_red", mast + Vector3.up * 18.2f, new Vector3(0.5f, 0.5f, 0.5f));
            for (int k = 0; k < 3; k++)
            {
                float a = k * 120f + 30f;
                Vector3 d = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
                Vector3 foot = mast + d * 7f, top = mast + Vector3.up * 14f;
                Vector3 mid = (foot + top) * 0.5f;
                Trim(b, "metal_dark", mid, new Vector3(0.05f, 0.05f, (top - foot).magnitude), 0f).transform.localRotation =
                    Quaternion.LookRotation(new Vector3((top - foot).x * b.mirror, (top - foot).y, (top - foot).z));
            }

            // frozen pond: almost no friction
            var ice = b.Cyl("ice", new Vector3(-22f, 0.03f, -24f), 7.5f, 0.08f);
            ice.AddComponent<SurfaceFriction>().friction = 0.12f;
            for (int k = 0; k < 7; k++)
            {
                float a = k / 7f * Mathf.PI * 2f;
                b.Box("rock_grey", new Vector3(-22f + Mathf.Cos(a) * 8.6f, 0.35f, -24f + Mathf.Sin(a) * 8.6f), new Vector3(1.6f, 0.9f, 1.2f), k * 37f);
            }

            // fuel tanks and generator by the station
            CylR(b, "tank", new Vector3(-48f, 1.2f, -14f), 1.1f, 4.4f, Quaternion.Euler(0f, 0f, 90f));
            CylR(b, "tank", new Vector3(-48f, 1.2f, -16.6f), 1.1f, 4.4f, Quaternion.Euler(0f, 0f, 90f));
            b.Box("steel_dark", new Vector3(-47f, 0.9f, 14f), new Vector3(2.6f, 1.8f, 1.6f));

            // rock outcrops and snow drifts between the side and the observatory
            Vector3[] rocks =
            {
                new Vector3(-20f, 0f, 6f), new Vector3(-26f, 0f, -6f), new Vector3(-16f, 0f, 18f), new Vector3(-30f, 0f, 10f),
                new Vector3(-14f, 0f, -14f), new Vector3(-34f, 0f, -34f), new Vector3(-12f, 0f, 33f), new Vector3(-50f, 0f, 30f),
                new Vector3(-52f, 0f, -28f),
            };
            foreach (var p in rocks)
            {
                float w = 2.6f + (float)rng.NextDouble() * 2.4f, h = 1.6f + (float)rng.NextDouble() * 1.6f, d = 2.2f + (float)rng.NextDouble() * 2f;
                float yaw = (float)rng.NextDouble() * 90f;
                b.BoxR("rock_grey", p + Vector3.up * (h * 0.5f - 0.2f), new Vector3(w, h, d), Quaternion.Euler(0f, yaw, (float)rng.NextDouble() * 10f - 5f));
                Decor(b.Box("snow", p + Vector3.up * (h - 0.2f + 0.05f), new Vector3(w * 0.85f, 0.12f, d * 0.85f), yaw));
            }
            for (int k = 0; k < 6; k++)
            {
                Vector3 p = new Vector3(-10f - (float)rng.NextDouble() * 44f, 0f, -36f + (float)rng.NextDouble() * 72f);
                if (Mathf.Abs(p.z) < 10f && p.x < -44f) continue; // keep the station clear
                Decor(b.BoxR("snow", p, new Vector3(4f, 1.2f, 2.4f), Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 20f)));
            }

            b.Spawn(2, new Vector3(-38f, 0f, 8f), 90f, "lab");
            b.Spawn(2, new Vector3(-38f, 4.95f, 22f), 120f, "roof");
            b.Spawn(2, new Vector3(-32f, 0f, -12f), 60f, "dish");
            b.Spawn(2, new Vector3(-20f, 0f, 32f), 150f, "mast");
            b.Spawn(2, new Vector3(-16f, 0f, -34f), 30f, "pond");
        }
    }
}
