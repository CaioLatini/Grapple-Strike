using UnityEngine;
using static GrappleStrike.MapKit;

namespace GrappleStrike
{
    /// <summary>
    /// Mesa do Gigante — the players are the size of a thumb on a giant's desk (scale ~1:100: a book is 24 m long, a
    /// pencil 17 m). The desk top is 280 x 160 m, a little bigger than Cânion Sagrado; its edges are a 75 m drop to the
    /// floor of the room (falling kills 25 m down). Mirrored across x = 0.
    ///   Spawns: each team starts under an open book lying face down like a tent, with a pencil case behind it (the desk
    ///           edge) and an eraser screening the front.
    ///   Center: a tower of four stacked books, with a trench between the two atlases at the bottom (a die in the middle
    ///           breaks the long look) and leaning pencils as ramps between the levels.
    ///   North: the laptop, keyboard as a low plateau and its screen as a 23 m glowing wall; each side has a stack of
    ///          books reached by a staircase of coins.
    ///   South: the desk lamp, whose arm reaches over the tower at 33 m (a hook route and an exposed perch); each side
    ///          has a coffee mug with a ruler leaning on it, a phone and a calculator.
    /// Hook points: the pencils in the pencil cups, the laptop screen, the lamp, the mugs and the book tower.
    /// </summary>
    public static class MapMesa
    {
        public static MapEnv Env => new MapEnv
        {
            sunEuler = new Vector3(42f, 200f, 0f), // window light from the north-east
            sunColor = new Color(1f, 0.92f, 0.78f),
            sunIntensity = 1.2f,
            ambSky = new Color(0.74f, 0.72f, 0.7f),
            ambEquator = new Color(0.62f, 0.54f, 0.46f),
            ambGround = new Color(0.36f, 0.28f, 0.22f),
            fog = new Color(0.36f, 0.31f, 0.27f),
            fogDensity = 0.0032f,
            solidSky = true,
            solidColor = new Color(0.36f, 0.31f, 0.27f),
            killY = -25f, // the floor of the room is 75 m down
            camPos = new Vector3(-150f, 70f, -120f),
            camLook = new Vector3(0f, 6f, 0f),
            flyCenter = new Vector3(0f, 6f, 0f), flyRX = 120f, flyRZ = 78f, flyHeight = 40f,
            thumbPos = new Vector3(-62f, 30f, -58f), thumbLook = new Vector3(0f, 9f, 2f), // the book tower and the lamp
        };

        // desk half sizes; book tower levels
        const float HX = 140f, HZ = 80f, L1 = 4f, L2 = 7.5f, L3 = 12f, L4 = 15f;
        const float Floor = -75f;

        public static void Build(MapBuilder b)
        {
            Room(b);
            Tower(b);
            Laptop(b);
            Lamp(b);

            b.Spawn(2, new Vector3(0f, L4 + 0.05f, 0f), 90f, "tower");
            b.Spawn(2, new Vector3(0f, 0.05f, 28f), 180f, "north");
            b.Spawn(2, new Vector3(0f, 1.65f, 50f), 180f, "keys");
            b.Spawn(2, new Vector3(0f, 0.05f, -36f), 0f, "lamp");
            Zone(b, 1, new Vector3(0f, L4 + 0.05f, 0f), 4f, 5f);
            b.Mirror(Side);
        }

        /// <summary>The desk (top at y 0) on four legs, the floor of the room far below and its walls lost in the haze.</summary>
        static void Room(MapBuilder b)
        {
            var desk = b.Box("desk", new Vector3(0f, -1.5f, 0f), new Vector3(HX * 2f, 3f, HZ * 2f));
            b.Deco(desk, "wood_dark", new Vector3(0f, -0.2f, -HZ - 0.06f), new Vector3(HX * 2f, 2.2f, 0.1f)); // edge band
            b.Deco(desk, "wood_dark", new Vector3(0f, -0.2f, HZ + 0.06f), new Vector3(HX * 2f, 2.2f, 0.1f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                b.Deco(desk, "wood_dark", new Vector3(sx * (HX + 0.06f), -0.2f, 0f), new Vector3(0.1f, 2.2f, HZ * 2f));
                for (int sz = -1; sz <= 1; sz += 2)
                    Decor(b.Box("wood_dark", new Vector3(sx * (HX - 6f), (Floor - 3f) * 0.5f, sz * (HZ - 6f)), new Vector3(8f, -Floor - 3f, 8f)));
            }
            // a drawer block under the north side and the apron between the legs
            Decor(b.Box("desk", new Vector3(-60f, -16f, 0f), new Vector3(70f, 26f, 150f)));
            Decor(b.Box("wood_dark", new Vector3(-60f, -16f, -75.2f), new Vector3(60f, 0.6f, 0.4f)));
            Decor(b.Box("desk", new Vector3(30f, -6f, 0f), new Vector3(150f, 6f, 150f)));
            // the room: floor, walls and a bright window behind the laptop (no colliders: nobody gets there alive)
            Decor(b.Box("wood_floor", new Vector3(0f, Floor - 1f, 0f), new Vector3(1200f, 2f, 1000f)));
            Decor(b.Box("plaster_cream", new Vector3(0f, 150f, 340f), new Vector3(1200f, 450f, 4f)));
            Decor(b.Box("plaster_cream", new Vector3(0f, 150f, -460f), new Vector3(1200f, 450f, 4f)));
            Decor(b.Box("plaster_cream", new Vector3(560f, 150f, 0f), new Vector3(4f, 450f, 1000f)));
            Decor(b.Box("plaster_cream", new Vector3(-560f, 150f, 0f), new Vector3(4f, 450f, 1000f)));
            Decor(b.Box("window", new Vector3(80f, 120f, 337f), new Vector3(260f, 200f, 1f)));
            Decor(b.Box("wood_dark", new Vector3(80f, 120f, 336f), new Vector3(8f, 200f, 1.5f)));
            Decor(b.Box("wood_dark", new Vector3(80f, 120f, 336f), new Vector3(260f, 8f, 1.5f)));
            Decor(b.Box("wood_dark", new Vector3(80f, 18f, 334f), new Vector3(290f, 6f, 10f))); // sill
        }

        /// <summary>
        /// Book lying flat: pages as the solid body, covers on top and bottom and a spine on its local -x side (decor).
        /// Returns the body.
        /// </summary>
        static GameObject Book(MapBuilder b, string cover, Vector3 bottom, float sx, float h, float sz, float yaw = 0f)
        {
            var body = b.Box("paper", bottom + Vector3.up * (h * 0.5f), new Vector3(sx, h, sz), yaw);
            b.Deco(body, cover, new Vector3(0.1f, h * 0.5f - 0.16f, 0f), new Vector3(sx + 0.4f, 0.36f, sz + 0.5f));
            b.Deco(body, cover, new Vector3(0.1f, -h * 0.5f + 0.16f, 0f), new Vector3(sx + 0.4f, 0.32f, sz + 0.5f));
            b.Deco(body, cover, new Vector3(-sx * 0.5f - 0.1f, 0f, 0f), new Vector3(0.4f, h, sz + 0.5f));
            b.Deco(body, "gold", new Vector3(-sx * 0.5f - 0.32f, h * 0.25f, 0f), new Vector3(0.05f, 0.25f, sz * 0.6f));
            b.Deco(body, "gold", new Vector3(-sx * 0.5f - 0.32f, -h * 0.25f, 0f), new Vector3(0.05f, 0.25f, sz * 0.6f));
            return body;
        }

        /// <summary>A pencil leaning as a ramp: its top surface goes from 'from' to 'to'. Eraser at the low end, point at the top.</summary>
        static void Pencil(MapBuilder b, Vector3 from, Vector3 to, float w = 2.2f)
        {
            const float t = 1.2f;
            var go = b.Ramp("pencil", from, to, w, t);
            float len = Vector3.Distance(from, to);
            b.Deco(go, "eraser", new Vector3(0f, 0f, -len * 0.5f + 0.5f), new Vector3(w + 0.04f, t + 0.04f, 1f));
            b.Deco(go, "steel", new Vector3(0f, 0f, -len * 0.5f + 1.6f), new Vector3(w + 0.1f, t + 0.1f, 1.2f));
            b.Deco(go, "wood", new Vector3(0f, -0.05f, len * 0.5f - 0.9f), new Vector3(w * 0.8f, t * 0.8f, 1.8f));
            b.Deco(go, "graphite", new Vector3(0f, -0.1f, len * 0.5f - 0.15f), new Vector3(w * 0.35f, t * 0.35f, 0.3f));
            b.Deco(go, "paint", new Vector3(0f, t * 0.5f + 0.01f, 0f), new Vector3(0.12f, 0.02f, len - 3f)); // a facet line
        }

        /// <summary>A pencil standing in a cup, tilted (euler), from 'foot' upwards: a hook point.</summary>
        static void StandingPencil(MapBuilder b, Vector3 foot, Vector3 euler, float len, string body = "pencil")
        {
            var q = Quaternion.Euler(euler);
            var go = b.BoxR(body, foot + q * Vector3.up * (len * 0.5f), new Vector3(1.2f, len, 1.2f), q);
            b.Deco(go, "wood", new Vector3(0f, len * 0.5f + 0.6f, 0f), new Vector3(0.8f, 1.2f, 0.8f));
            b.Deco(go, "graphite", new Vector3(0f, len * 0.5f + 1.4f, 0f), new Vector3(0.35f, 0.5f, 0.35f));
        }

        /// <summary>Stacks of coins as a staircase: each stack one coin (0.4 m) taller, along dir from 'start'.</summary>
        static void CoinStairs(MapBuilder b, Vector3 start, Vector3 dir, int steps)
        {
            for (int i = 1; i <= steps; i++)
            {
                float h = 0.4f * i;
                Vector3 p = start + dir * (1.7f * (i - 1));
                b.Cyl(i % 3 == 0 ? "bronze" : "gold", new Vector3(p.x, h * 0.5f, p.z), 1.5f, h);
            }
        }

        /// <summary>A crumpled paper ball: three tilted cubes (cover).</summary>
        static void PaperBall(MapBuilder b, Vector3 c, float s)
        {
            b.BoxR("paper", c, Vector3.one * s, Quaternion.Euler(20f, 30f, 10f));
            b.BoxR("paper", c + new Vector3(0.2f, 0.1f, 0f), Vector3.one * s * 0.9f, Quaternion.Euler(-35f, 70f, 25f));
            b.BoxR("paper", c + new Vector3(-0.1f, 0.2f, 0.2f), Vector3.one * s * 0.85f, Quaternion.Euler(50f, -20f, -40f));
        }

        /// <summary>A sheet of paper lying on the desk (decor).</summary>
        static void Sheet(MapBuilder b, Vector3 c, float yaw, string m = "paper")
            => Trim(b, m, new Vector3(c.x, 0.03f, c.z), new Vector3(21f, 0.06f, 29.7f), yaw);

        /// <summary>The center: four books stacked, a trench between the two atlases at the bottom.</summary>
        static void Tower(MapBuilder b)
        {
            // level 1: two atlases with the trench (z ±2.5) between them; level 2 roofs its middle 20 m
            Book(b, "book_blue", new Vector3(0f, 0f, 8.75f), 32f, L1, 12.5f);
            Book(b, "book_green", new Vector3(0f, 0f, -8.75f), 32f, L1, 12.5f);
            Book(b, "book_red", new Vector3(0f, L1, 0f), 26f, L2 - L1, 20f, 90f);  // x ±10, z ±13
            Book(b, "book_orange", new Vector3(0f, L2, 0f), 18f, L3 - L2, 14f);    // x ±9, z ±7
            Book(b, "book_blue", new Vector3(0f, L3, 0f), 8f, L4 - L3, 8f, 90f);
            // the die in the trench
            var die = b.Box("paper", new Vector3(0f, 1.2f, 0f), new Vector3(2.4f, 2.4f, 2.4f));
            // pips: one on top, two on +x and -x... each a flat square on its face
            Vector3 pipX = new Vector3(0.03f, 0.45f, 0.45f), pipY = new Vector3(0.45f, 0.03f, 0.45f), pipZ = new Vector3(0.45f, 0.45f, 0.03f);
            b.Deco(die, "graphite", new Vector3(0f, 1.21f, 0f), pipY);
            b.Deco(die, "graphite", new Vector3(1.21f, 0.5f, 0.5f), pipX);
            b.Deco(die, "graphite", new Vector3(1.21f, -0.5f, -0.5f), pipX);
            b.Deco(die, "graphite", new Vector3(-1.21f, 0.5f, 0.5f), pipX);
            b.Deco(die, "graphite", new Vector3(-1.21f, -0.5f, -0.5f), pipX);
            foreach (int s in new[] { -1, 1 })
            {
                b.Deco(die, "graphite", new Vector3(0.6f, 0.6f, s * 1.21f), pipZ);
                b.Deco(die, "graphite", new Vector3(0f, 0f, s * 1.21f), pipZ);
                b.Deco(die, "graphite", new Vector3(-0.6f, -0.6f, s * 1.21f), pipZ);
            }
            b.PointLight(new Vector3(0f, 3f, 6f), new Color(1f, 0.85f, 0.65f), 9f, 0.8f);
            b.PointLight(new Vector3(0f, 3f, -6f), new Color(1f, 0.85f, 0.65f), 9f, 0.8f);
            // level 2 to 3 from both z ends (x = 0, so both teams share them)
            foreach (int s in new[] { -1, 1 })
                Pencil(b, new Vector3(0f, L2, s * 12.7f), new Vector3(0f, L3, s * 7f));
        }

        /// <summary>North center: the laptop, keyboard as a 1.6 m plateau and its screen as a glowing wall.</summary>
        static void Laptop(MapBuilder b)
        {
            const float top = 1.6f, z0 = 42f, z1 = 66f, hx = 17f;
            var baseGo = b.Span("laptop", new Vector3(-hx, 0f, z0), new Vector3(hx, top, z1));
            b.Deco(baseGo, "metal_dark", new Vector3(0f, -top * 0.5f + 0.1f, 0f), new Vector3(hx * 2f + 0.1f, 0.2f, z1 - z0 + 0.1f));
            // keys: low enough to walk over, real colliders
            for (int r = 0; r < 5; r++)
                for (int c = 0; c < 13; c++)
                {
                    float kw = r == 4 && c >= 4 && c <= 8 ? 0f : 1.7f;
                    if (kw == 0f) continue;
                    b.Box("keycap", new Vector3(-12.6f + c * 2.1f, top + 0.1f, 62.5f - r * 2.3f), new Vector3(kw, 0.2f, 1.8f));
                }
            b.Box("keycap", new Vector3(0f, top + 0.1f, 62.5f - 4f * 2.3f), new Vector3(9.6f, 0.2f, 1.8f)); // space bar
            Trim(b, "metal_dark", new Vector3(0f, top + 0.02f, 47.5f), new Vector3(11f, 0.04f, 6.5f)); // trackpad
            b.Ramp("laptop", new Vector3(0f, 0f, z0 - 5f), new Vector3(0f, top, z0), 12f, 0.6f);
            // the screen: hinged at the back edge, opened to 105°
            var q = Quaternion.Euler(15f, 0f, 0f);
            Vector3 hinge = new Vector3(0f, top, z1 - 0.4f);
            var scr = b.BoxR("laptop", hinge + q * new Vector3(0f, 11.5f, 0.4f), new Vector3(hx * 2f, 23f, 0.8f), q);
            b.Deco(scr, "screen", new Vector3(0f, 0.4f, -0.42f), new Vector3(hx * 2f - 2.4f, 19.5f, 0.04f));
            b.Deco(scr, "metal_dark", new Vector3(0f, -11.3f, -0.1f), new Vector3(hx * 2f - 6f, 0.6f, 1f)); // hinge bar
            b.PointLight(new Vector3(0f, 12f, 58f), new Color(0.55f, 0.75f, 1f), 26f, 1.1f);
        }

        /// <summary>South center: the desk lamp. Its upper arm runs over the tower at about 33 m.</summary>
        static void Lamp(MapBuilder b)
        {
            Vector3 foot = new Vector3(0f, 0f, -60f), elbow = new Vector3(0f, 34f, -54f), head = new Vector3(0f, 32f, -14f);
            b.Cyl("metal_dark", foot + Vector3.up * 1f, 7f, 2f);
            b.Cyl("steel", foot + Vector3.up * 2.4f, 2f, 0.8f);
            Arm(b, foot + Vector3.up * 2.6f, elbow, 1.4f);
            Arm(b, elbow, head + new Vector3(0f, 1.5f, -3f), 1.2f);
            b.Cyl("steel", elbow, 1.6f, 2.4f); // the elbow joint (pivot along x)
            // springs along the lower arm (decor)
            for (int i = 1; i < 9; i++)
                Trim(b, "steel", Vector3.Lerp(foot + Vector3.up * 2.6f, elbow, i / 9f) + new Vector3(1.3f, 0f, 0f), new Vector3(0.3f, 0.6f, 0.6f));
            // the shade: a box with a lip, the bulb glowing under it
            var shade = b.BoxR("lamp_metal", head + new Vector3(0f, 1f, 0f), new Vector3(9f, 4f, 9f), Quaternion.Euler(-12f, 0f, 0f));
            b.Deco(shade, "lamp_metal", new Vector3(0f, -2.3f, 0f), new Vector3(10.4f, 0.6f, 10.4f));
            Trim(b, "lamp", head + new Vector3(0f, -1.6f, 0.4f), new Vector3(5f, 0.8f, 5f));
            b.PointLight(head + new Vector3(0f, -4f, 0f), new Color(1f, 0.88f, 0.65f), 42f, 1.6f);
            // the cable across the desk (decor)
            Trim(b, "rubber", new Vector3(0f, 0.25f, -71f), new Vector3(0.5f, 0.5f, 18f));
            Trim(b, "rubber", new Vector3(-20f, 0.25f, -79.6f), new Vector3(40f, 0.5f, 0.5f));
        }

        static void Arm(MapBuilder b, Vector3 from, Vector3 to, float w)
        {
            Vector3 d = to - from;
            var go = b.BoxR("lamp_metal", (from + to) * 0.5f, new Vector3(w, w, d.magnitude), Quaternion.LookRotation(d.normalized, Vector3.up));
            b.Deco(go, "steel", new Vector3(0f, w * 0.5f + 0.02f, 0f), new Vector3(w * 0.4f, 0.04f, d.magnitude - 1f));
        }

        static void Side(MapBuilder b)
        {
            int side = b.mirror > 0f ? 0 : 1;
            string cover = side == 0 ? "book_orange" : "book_red";

            // ---------------- spawn: an open book lying face down like a tent (ridge along x at 9 m) ----------------
            const float x0 = -134f, x1 = -110f, ridge = 9f, half = 14.4f;
            float ang = Mathf.Atan2(ridge, half) * Mathf.Rad2Deg, slab = Mathf.Sqrt(ridge * ridge + half * half);
            for (int k = -1; k <= 1; k += 2)
            {
                var q = Quaternion.Euler(k * ang, 0f, 0f);
                Vector3 n = q * Vector3.up;
                var go = b.BoxR("paper", new Vector3((x0 + x1) * 0.5f, ridge * 0.5f, k * half * 0.5f) + n * 0.75f, new Vector3(x1 - x0, 1.5f, slab + 0.6f), q);
                b.Deco(go, cover, new Vector3(0f, 0.8f, 0f), new Vector3(x1 - x0 + 0.6f, 0.2f, slab + 0.9f));
            }
            Trim(b, cover, new Vector3((x0 + x1) * 0.5f, ridge + 1.1f, 0f), new Vector3(x1 - x0 + 0.6f, 1.2f, 2.2f)); // spine
            Trim(b, "gold", new Vector3(x1 + 0.35f, ridge + 1.1f, 0f), new Vector3(0.05f, 0.5f, 1.4f));
            b.PointLight(new Vector3(-122f, 5f, 0f), new Color(1f, 0.85f, 0.65f), 14f, 1.1f);
            for (int i = 0; i < 5; i++)
                b.Spawn(side, new Vector3(-123f, 0.1f, -8f + i * 4f), 90f, ((char)('a' + i)).ToString());
            // the pencil case behind (the desk edge) and the eraser screening the mouth
            var pcase = b.Span("cloth", new Vector3(-139.5f, 0f, -17f), new Vector3(-135f, 5.5f, 17f));
            b.Deco(pcase, "steel", new Vector3(0f, 2.76f, 0f), new Vector3(0.6f, 0.05f, 33f)); // zipper
            Trim(b, "steel", new Vector3(-136.5f, 2.9f, 16.8f), new Vector3(1f, 2f, 0.2f));
            var er = b.Box("eraser", new Vector3(-102f, 3.5f, 0f), new Vector3(4.5f, 7f, 10f)); // standing on end: hides the tent from the tower and the lamp
            b.Deco(er, "plastic_blue", new Vector3(0f, 0f, 2.6f), new Vector3(4.56f, 7.06f, 4.8f)); // the two-tone eraser
            b.Box("eraser", new Vector3(-104f, 1.2f, 20f), new Vector3(8f, 2.4f, 4f), 25f);
            b.Box("eraser", new Vector3(-104f, 1.2f, -20f), new Vector3(8f, 2.4f, 4f), -25f);
            b.Spawn(2, new Vector3(-128f, 0.1f, 9f), 90f, "tent");

            // ---------------- pencil cups beside the spawn: tall hook points ----------------
            foreach (int s in new[] { -1, 1 })
            {
                Vector3 cup = new Vector3(-118f, 0f, s * 34f);
                b.Cyl(s > 0 ? "mug" : "plastic_blue", cup + Vector3.up * 5.5f, 4.2f, 11f);
                Trim(b, "graphite", cup + Vector3.up * 11.02f, new Vector3(6f, 0.04f, 6f));
                StandingPencil(b, cup + new Vector3(1.2f, 4f, 0.8f), new Vector3(s * 14f, 0f, -12f), 17f);
                StandingPencil(b, cup + new Vector3(-1.4f, 4f, -0.6f), new Vector3(-s * 10f, 0f, 16f), 16f, "plastic_blue");
                StandingPencil(b, cup + new Vector3(0.2f, 4f, -1.6f), new Vector3(s * 6f, 0f, 8f), 19f, cover);
            }

            // ---------------- middle lane ----------------
            // a stack of sticky notes (2 m) with a coin step: the conquest point of this side
            var notes = b.Span("postit", new Vector3(-74f, 0f, -4f), new Vector3(-66f, 2f, 4f));
            for (int i = 1; i < 6; i++) b.Deco(notes, "paper", new Vector3(0f, -1f + i * 0.33f, 4.01f), new Vector3(7.9f, 0.04f, 0.02f));
            CoinStairs(b, new Vector3(-78.5f, 0f, 0f), Vector3.right, 4);
            CoinStairs(b, new Vector3(-61.5f, 0f, 0f), Vector3.left, 4);
            Zone(b, side == 0 ? 0 : 2, new Vector3(-70f, 2.05f, 0f), 5f, 5f);
            b.Spawn(2, new Vector3(-70f, 2.05f, 2f), 90f, "notes");
            // the stapler, lying across the lane
            var st = b.Span("plastic_blue", new Vector3(-50f, 0f, -9f), new Vector3(-46f, 2.6f, 9f));
            b.Deco(st, "steel", new Vector3(0f, 1.32f, -1f), new Vector3(3.2f, 0.06f, 14f));
            b.BoxR("plastic_blue", new Vector3(-48f, 3.4f, 1.5f), new Vector3(3.4f, 1.4f, 15f), Quaternion.Euler(-4f, 0f, 0f));
            PaperBall(b, new Vector3(-88f, 1.6f, -8f), 3.2f);
            PaperBall(b, new Vector3(-30f, 1.4f, 10f), 2.8f);
            b.Box("eraser", new Vector3(-32f, 1f, -10f), new Vector3(3f, 2f, 6f), 15f);
            // pencils onto the atlases (level 1) and on to level 2
            Pencil(b, new Vector3(-27f, 0f, 9f), new Vector3(-16f, L1, 9f));
            Pencil(b, new Vector3(-27f, 0f, -9f), new Vector3(-16f, L1, -9f));
            Pencil(b, new Vector3(-16f, L1, 12f), new Vector3(-10f, L2, 12f), 2f);
            Pencil(b, new Vector3(-16f, L1, -12f), new Vector3(-10f, L2, -12f), 2f);
            // level 3 to the top
            Pencil(b, new Vector3(-6.5f, L2, 12.7f), new Vector3(-6.5f, L3, 7f), 2f);
            Pencil(b, new Vector3(-6.5f, L2, -12.7f), new Vector3(-6.5f, L3, -7f), 2f);
            Pencil(b, new Vector3(-9f, L3, 0f), new Vector3(-4f, L4, 0f), 2f);
            b.Spawn(2, new Vector3(-13f, L1 + 0.05f, 7f), 90f, "atlas");

            // ---------------- north: a stack of books on coin stairs, a glue stick, a ramp onto the laptop ----------------
            Book(b, "book_green", new Vector3(-82f, 0f, 54f), 30f, 3.6f, 22f);
            Book(b, side == 0 ? "book_blue" : "book_orange", new Vector3(-83f, 3.6f, 55f), 24f, 3.2f, 17f, 90f);
            CoinStairs(b, new Vector3(-52f, 0f, 50f), Vector3.left, 9);   // up the east face of the first book (3.6 m)
            Pencil(b, new Vector3(-68.5f, 3.6f, 60f), new Vector3(-74.5f, 6.8f, 60f), 2f); // onto the second
            Trim(b, "paper", new Vector3(-83f, 6.83f, 55f), new Vector3(10f, 0.04f, 7f), 20f);
            b.Spawn(2, new Vector3(-83f, 6.85f, 58f), 90f, "books");
            CylR(b, "plastic_blue", new Vector3(-48f, 1.6f, 30f), 1.6f, 11f, Quaternion.Euler(0f, 70f, 0f) * Quaternion.Euler(0f, 0f, 90f));
            CylR(b, "paper", new Vector3(-52.9f, 1.6f, 28.2f), 1.7f, 1.6f, Quaternion.Euler(0f, 70f, 0f) * Quaternion.Euler(0f, 0f, 90f));
            b.Ramp("laptop", new Vector3(-23f, 0f, 54f), new Vector3(-17f, 1.6f, 54f), 8f, 0.6f);
            Sheet(b, new Vector3(-40f, 0f, 62f), 12f);
            Sheet(b, new Vector3(-100f, 0f, 58f), -8f, "postit");
            PaperBall(b, new Vector3(-30f, 1.4f, 50f), 2.6f);
            b.Box("eraser", new Vector3(-100f, 1f, 30f), new Vector3(3f, 2f, 6f), -20f);

            // ---------------- south: the coffee mug and its ruler, a phone, a calculator ----------------
            Vector3 mug = new Vector3(-66f, 0f, -50f);
            b.Cyl("mug", mug + Vector3.up * 5f, 5f, 10f);
            Decor(b.Cyl("coffee", mug + Vector3.up * 10.02f, 4.4f, 0.04f));
            // handle on the south face
            b.Box("mug", mug + new Vector3(0f, 7.5f, -6f), new Vector3(1.2f, 1.2f, 3f));
            b.Box("mug", mug + new Vector3(0f, 2.5f, -6f), new Vector3(1.2f, 1.2f, 3f));
            b.Box("mug", mug + new Vector3(0f, 5f, -7.2f), new Vector3(1.2f, 6.2f, 1.2f));
            Decor(b.Cyl("coffee", mug + new Vector3(0.8f, 0.02f, 0.6f), 6f, 0.04f)); // the ring stain
            // the ruler leaning on the mug: a long ramp up to the coffee
            var ruler = b.Ramp("ruler", new Vector3(-94f, 0f, -50f), new Vector3(-70.6f, 10f, -50f), 3.2f, 0.3f);
            for (int i = 0; i < 25; i++)
                b.Deco(ruler, "graphite", new Vector3(-1.2f + (i % 5 == 0 ? 0.25f : 0f), 0.16f, -12.5f + i), new Vector3(i % 5 == 0 ? 1.1f : 0.6f, 0.02f, 0.08f));
            b.Spawn(2, new Vector3(-66f, 10.1f, -50f), 90f, "coffee");
            // the phone (0.8 m: a hop up) with its screen lit
            var phone = b.Box("metal_dark", new Vector3(-36f, 0.4f, -42f), new Vector3(8f, 0.8f, 16f), -10f);
            b.Deco(phone, "screen", new Vector3(0f, 0.41f, 0f), new Vector3(7f, 0.02f, 14.4f));
            // the calculator, ramped at its low end
            var calc = b.Box("plastic_blue", new Vector3(-96f, 0.8f, -30f), new Vector3(9f, 1.6f, 15f), 8f);
            b.Deco(calc, "screen", new Vector3(0f, 0.81f, 5f), new Vector3(7f, 0.02f, 3f));
            for (int r = 0; r < 4; r++)
                for (int c = 0; c < 4; c++)
                    b.Deco(calc, "keycap", new Vector3(-2.9f + c * 1.95f, 0.88f, 1.8f - r * 2.3f), new Vector3(1.5f, 0.16f, 1.6f));
            b.Ramp("plastic_blue", new Vector3(-97.8f, 0f, -43f), new Vector3(-96.9f, 1.6f, -36.8f), 6f, 0.4f);
            PaperBall(b, new Vector3(-80f, 1.5f, -66f), 3f);
            PaperBall(b, new Vector3(-26f, 1.3f, -60f), 2.6f);
            b.Box("eraser", new Vector3(-48f, 1f, -30f), new Vector3(6f, 2f, 3f), 30f);
            Sheet(b, new Vector3(-36f, 0f, -64f), -15f);
            Sheet(b, new Vector3(-112f, 0f, -55f), 6f);
            b.Spawn(2, new Vector3(-100f, 0.05f, -66f), 60f, "south");
            b.Spawn(2, new Vector3(-30f, 0.05f, -30f), 90f, "phone");
        }
    }
}
