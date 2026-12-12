using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Procedural low-poly weapon models (barrel along +Z, origin at the firing hand).
    /// Each model exposes "Muzzle", "GripR" and "GripL" child transforms.
    /// If a prefab exists at Resources/Weapons/W_{id}, it is used instead, so CC0 models can be dropped in later.
    /// </summary>
    /// <summary>
    /// Builds physical sights on a weapon model and the "Sight" marker the viewmodel aligns with the screen center.
    /// The camera axis passes through the marker along the weapon's +Z.
    /// </summary>
    public static class SightBuilder
    {
        static Material Black => MatCache.Flat(new Color(0.05f, 0.05f, 0.06f), 0.3f);

        static void B(Transform t, float x, float y, float z, float sx, float sy, float sz, Material m)
            => Prim.Part(t, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, default, "sight");

        static void Q(Transform t, float x, float y, float z, float sx, float sy, Material m)
        {
            var q = Prim.Part(t, PrimitiveType.Quad, new Vector3(x, y, z), new Vector3(sx, sy, 1f), m, default, "sight");
            q.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void Marker(Transform t, Vector3 p)
        {
            var old = t.Find("Sight");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var g = new GameObject("Sight");
            g.transform.SetParent(t, false);
            g.transform.localPosition = p;
        }

        /// <summary>Open sights: rear notch at zRear, front post whose tip sits exactly at height y at zFront.</summary>
        public static void AddIron(Transform t, float y, float zRear, float zFront, float s = 1f, float riserRear = 0f, float riserFront = 0f)
        {
            var dot = MatCache.Additive(new Color(0.3f, 1f, 0.45f, 1f));
            if (riserRear > 0.001f) B(t, 0f, y - 0.013f * s - riserRear * 0.5f, zRear, 0.02f * s, riserRear, 0.012f * s, Black);
            if (riserFront > 0.001f) B(t, 0f, y - 0.016f * s - riserFront * 0.5f, zFront, 0.012f * s, riserFront, 0.01f * s, Black);
            B(t, 0f, y - 0.009f * s, zRear, 0.028f * s, 0.008f * s, 0.01f * s, Black);
            B(t, -0.009f * s, y - 0.001f * s, zRear, 0.008f * s, 0.016f * s, 0.008f * s, Black);
            B(t, 0.009f * s, y - 0.001f * s, zRear, 0.008f * s, 0.016f * s, 0.008f * s, Black);
            Q(t, -0.006f * s, y - 0.002f * s, zRear - 0.0045f * s, 0.0018f * s, 0.0018f * s, dot);
            Q(t, 0.006f * s, y - 0.002f * s, zRear - 0.0045f * s, 0.0018f * s, 0.0018f * s, dot);
            B(t, 0f, y - 0.013f * s, zFront, 0.016f * s, 0.006f * s, 0.012f * s, Black);
            B(t, 0f, y - 0.005f * s, zFront, 0.0028f * s, 0.01f * s, 0.004f * s, Black);
            B(t, -0.0075f * s, y - 0.004f * s, zFront, 0.0022f * s, 0.013f * s, 0.006f * s, Black);
            B(t, 0.0075f * s, y - 0.004f * s, zFront, 0.0022f * s, 0.013f * s, 0.006f * s, Black);
            Q(t, 0f, y - 0.0013f * s, zFront - 0.0025f * s, 0.0022f * s, 0.0022f * s, dot);
            Marker(t, new Vector3(0f, y, zRear));
        }

        /// <summary>
        /// Red dot: a small framed window with tinted glass and the reticle. The reticle (shape, color, size and
        /// brightness) comes from <see cref="RedDotSettings"/>, shared by every red dot. The weapons that carry one have
        /// their modelled open sights removed (see WeaponPartsBuilder), so only the reticle is seen when aiming.
        /// </summary>
        public static void AddRedDot(Transform t, float y, float z, float s = 1f, float riser = 0f)
        {
            if (riser > 0.001f) B(t, 0f, y - 0.029f * s - riser * 0.5f, z, 0.022f * s, riser, 0.035f * s, Black);
            B(t, 0f, y - 0.025f * s, z, 0.03f * s, 0.008f * s, 0.05f * s, Black);
            B(t, -0.0175f * s, y - 0.004f * s, z + 0.006f * s, 0.004f * s, 0.036f * s, 0.02f * s, Black);
            B(t, 0.0175f * s, y - 0.004f * s, z + 0.006f * s, 0.004f * s, 0.036f * s, 0.02f * s, Black);
            B(t, 0f, y + 0.0155f * s, z + 0.006f * s, 0.039f * s, 0.004f * s, 0.02f * s, Black);
            B(t, 0f, y - 0.0195f * s, z + 0.006f * s, 0.039f * s, 0.004f * s, 0.02f * s, Black);
            // glass: only a faint blue sheen (it used to wash the view out and got in the way of aiming)
            Q(t, 0f, y, z + 0.012f * s, 0.031f * s, 0.031f * s, MatCache.Additive(new Color(0.01f, 0.02f, 0.03f, 1f)));
            float q = RedDotSettings.QuadSize * s;
            Q(t, 0f, y, z + 0.0100f * s, q, q, RedDotSettings.Material);
            Marker(t, new Vector3(0f, y, z));
        }
    }

    public static class WeaponModelFactory
    {
        static Material Gun => MatCache.Flat(new Color(0.14f, 0.14f, 0.15f), 0.5f, 0.6f);
        static Material Poly => MatCache.Flat(new Color(0.07f, 0.07f, 0.08f), 0.2f);
        static Material Wood => MatCache.Flat(new Color(0.46f, 0.26f, 0.12f), 0.3f);
        static Material Tan => MatCache.Flat(new Color(0.62f, 0.53f, 0.37f), 0.2f);
        static Material Olive => MatCache.Flat(new Color(0.3f, 0.34f, 0.2f), 0.25f);
        static Material Silver => MatCache.Flat(new Color(0.72f, 0.72f, 0.75f), 0.7f, 0.8f);
        static Material Steel => MatCache.Flat(new Color(0.82f, 0.84f, 0.87f), 0.85f, 0.9f);
        static Material Bakelite => MatCache.Flat(new Color(0.5f, 0.2f, 0.07f), 0.45f);
        static Material Lens => MatCache.Flat(new Color(0.1f, 0.35f, 0.5f), 0.95f, 0.3f);

        /// <summary>Builds the model of a weapon, painted with a skin (0 = default look, see WeaponSkins).</summary>
        public static GameObject Build(int id, int skin = 0)
        {
            var def = WeaponDB.Get(id);
            var prefab = UseCC0 && !ProceduralOnly(id) ? Resources.Load<GameObject>("Weapons/W_" + id) : null;
            if (prefab != null)
            {
                var inst = Object.Instantiate(prefab);
                inst.name = "W_" + id;
                var mount = inst.GetComponent<WeaponSightMount>();
                if (mount != null) mount.Apply(def.sight);
                Toonify.Apply(inst);
                WeaponSkins.Apply(inst, id, skin);
                return inst;
            }

            var root = new GameObject("W_" + id);
            var t = root.transform;
            switch (id)
            {
                case WeaponDB.Katana: Katana(t); break;
                case WeaponDB.Machete: Machete(t); break;
                case WeaponDB.P9: P9(t); SightBuilder.AddRedDot(t, 0.078f, -0.01f, 0.85f); break;
                case WeaponDB.Magnum: Magnum(t); SightBuilder.AddRedDot(t, 0.1f, 0.06f, 0.85f); break;
                case WeaponDB.AR7: AR7(t); SightBuilder.AddIron(t, 0.083f, 0.12f, 0.6f); break;
                case WeaponDB.R4: R4(t); SightBuilder.AddRedDot(t, 0.108f, 0.08f); break;
                case WeaponDB.M60: M60(t); SightBuilder.AddIron(t, 0.12f, 0.12f, 0.6f, 1.2f); break;
                case WeaponDB.Shotgun: Shotgun(t); SightBuilder.AddIron(t, 0.064f, 0.1f, 0.66f); break;
                case WeaponDB.Sniper: Sniper(t); break;
                case WeaponDB.P67: P67(t); SightBuilder.AddRedDot(t, 0.131f, 0.05f, 0.9f); break;
            }
            WeaponSkins.Apply(root, id, skin);
            return root;
        }

        /// <summary>Weapons drawn here even when a CC0 prefab exists (the katana replaced the old knife, which had one).</summary>
        static bool ProceduralOnly(int id) => id == WeaponDB.Katana || id == WeaponDB.P67;

        /// <summary>Use the CC0 models in Resources/Weapons when present (toggle off to compare with the procedural ones).</summary>
        public static bool UseCC0 = true;

        static void B(Transform t, float x, float y, float z, float sx, float sy, float sz, Material m, float rx = 0f, float ry = 0f, float rz = 0f)
            => Prim.Part(t, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, new Vector3(rx, ry, rz));

        static void C(Transform t, float x, float y, float z, float r, float len, Material m)
            => Prim.Part(t, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(2f * r, len * 0.5f, 2f * r), m, new Vector3(90f, 0f, 0f));

        static void Mark(Transform t, string name, float x, float y, float z)
        {
            var g = new GameObject(name);
            g.transform.SetParent(t, false);
            g.transform.localPosition = new Vector3(x, y, z);
        }

        static Material Wrap => MatCache.Flat(new Color(0.07f, 0.08f, 0.13f), 0.15f);
        static Material Ray => MatCache.Flat(new Color(0.86f, 0.84f, 0.78f), 0.35f);
        static Material Gold => MatCache.Flat(new Color(0.62f, 0.47f, 0.2f), 0.6f, 0.8f);
        static Material Smoke => MatCache.Flat(new Color(0.24f, 0.21f, 0.14f), 0.9f, 0.2f);
        static Material Brass => MatCache.Flat(new Color(0.86f, 0.64f, 0.24f), 0.6f, 0.5f);

        static Transform G(Transform t, string name, float x, float y, float z)
        {
            var g = new GameObject(name).transform;
            g.SetParent(t, false);
            g.localPosition = new Vector3(x, y, z);
            return g;
        }

        /// <summary>Katana of ~1 m: 25 cm two-hand grip, round tsuba and a gently curved 72 cm blade. Origin at the right hand.</summary>
        static void Katana(Transform t)
        {
            // grip (tsuka): ray skin under a dark diamond wrap
            B(t, 0, 0, -0.08f, 0.028f, 0.032f, 0.25f, Ray);
            for (int i = 0; i < 7; i++)
            {
                float z = -0.19f + i * 0.034f;
                B(t, 0, 0, z, 0.031f, 0.035f, 0.016f, Wrap, 0f, 0f, 45f);
            }
            B(t, 0, 0, -0.21f, 0.033f, 0.037f, 0.018f, Gold);             // pommel (kashira)
            B(t, 0, 0, 0.048f, 0.031f, 0.035f, 0.012f, Gold);             // collar (fuchi)
            C(t, 0, 0, 0.06f, 0.043f, 0.008f, Gun);                       // guard (tsuba)
            B(t, 0, 0.002f, 0.074f, 0.011f, 0.03f, 0.02f, Gold);          // blade collar (habaki)
            // blade: one smooth curved mesh (sori) whose edge sweeps up into the point (kissaki)
            var blade = new GameObject("blade");
            blade.transform.SetParent(t, false);
            blade.AddComponent<MeshFilter>().sharedMesh = KatanaBlade(out Vector3 tip);
            blade.AddComponent<MeshRenderer>().sharedMaterials = new[] { Steel, Silver };
            Mark(t, "Muzzle", 0, tip.y, tip.z);
            Mark(t, "GripR", 0, 0, 0);
            Mark(t, "GripL", 0, -0.004f, -0.15f);
        }
        static Mesh katanaBlade;
        static Vector3 katanaTip;

        /// <summary>
        /// The katana blade: 24 rings along a gently rising curve (spine above, edge below, ridge line on each side).
        /// Over the last 14% the edge arcs up to meet the spine in a rounded point. Flat-shaded faces; submesh 0 is the
        /// flat of the blade, submesh 1 the brighter cutting bevel.
        /// </summary>
        static Mesh KatanaBlade(out Vector3 tip)
        {
            if (katanaBlade != null) { tip = katanaTip; return katanaBlade; }
            const int N = 24;
            const float L = 0.72f, H0 = 0.03f, H1 = 0.025f, KS = 0.86f;
            var spine = new Vector3[N + 1];
            var up = new Vector3[N + 1];
            var hs = new float[N + 1];
            var th = new float[N + 1];
            Vector3 p = new Vector3(0f, 0.016f, 0.084f);
            for (int i = 0; i <= N; i++)
            {
                float s = i / (float)N;
                float ang = (0.5f + 4.5f * s) * Mathf.Deg2Rad;          // tangent rises a little more toward the tip
                var dir = new Vector3(0f, Mathf.Sin(ang), Mathf.Cos(ang));
                up[i] = new Vector3(0f, Mathf.Cos(ang), -Mathf.Sin(ang));
                float h = Mathf.Lerp(H0, H1, s);
                float k = s > KS ? (s - KS) / (1f - KS) : 0f;
                h *= Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));           // the edge sweeps up in an arc
                hs[i] = h;
                th[i] = Mathf.Lerp(1f, 0.55f, s) * (1f - k * k * 0.85f); // thinner toward the point
                spine[i] = p - up[i] * (0.004f * k * k);              // the spine dips a hair at the point
                if (i < N) p += dir * (L / N);
            }
            tip = spine[N] - up[N] * 0.002f;
            // ring: top, right shoulder, right ridge, edge, left ridge, left shoulder (x = side)
            Vector3 Ring(int i, int j)
            {
                float h = Mathf.Max(hs[i], 0.0015f), w = th[i];
                switch (j)
                {
                    case 0: return spine[i];
                    case 1: return spine[i] + new Vector3(0.0032f * w, 0f, 0f) - up[i] * (0.15f * h);
                    case 2: return spine[i] + new Vector3(0.0040f * w, 0f, 0f) - up[i] * (0.4f * h);
                    case 3: return spine[i] - up[i] * h;
                    case 4: return spine[i] + new Vector3(-0.0040f * w, 0f, 0f) - up[i] * (0.4f * h);
                    default: return spine[i] + new Vector3(-0.0032f * w, 0f, 0f) - up[i] * (0.15f * h);
                }
            }
            // UVs for the blade pictures (skins): u along the blade (0 at the collar, 1 at the point), v from the edge (0) to the spine (1)
            float[] ringV = { 1f, 0.85f, 0.6f, 0f, 0.6f, 0.85f };
            Vector2 RingUv(int i, int j) => new Vector2(i / (float)N, ringV[j]);
            var verts = new System.Collections.Generic.List<Vector3>();
            var uvs = new System.Collections.Generic.List<Vector2>();
            var flat = new System.Collections.Generic.List<int>();
            var bevel = new System.Collections.Generic.List<int>();
            // faces point away from the blade's core (winding picked per face, so the order of the ring does not matter)
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, System.Collections.Generic.List<int> into, Vector3 core, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + c) * 0.5f - core) < 0f) { var x = b; b = d; d = x; var ux = ub; ub = ud; ud = ux; }
                int o = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                into.Add(o); into.Add(o + 1); into.Add(o + 2);
                into.Add(o); into.Add(o + 2); into.Add(o + 3);
            }
            for (int i = 0; i < N; i++)
                for (int j = 0; j < 6; j++)
                {
                    int jn = (j + 1) % 6;
                    var into = j == 2 || j == 3 ? bevel : flat; // ridge -> edge faces on both sides
                    Vector3 core = (spine[i] - up[i] * (0.45f * hs[i]) + spine[i + 1] - up[i + 1] * (0.45f * hs[i + 1])) * 0.5f;
                    Quad(Ring(i, j), Ring(i + 1, j), Ring(i + 1, jn), Ring(i, jn), into, core, RingUv(i, j), RingUv(i + 1, j), RingUv(i + 1, jn), RingUv(i, jn));
                }
            // base cap (inside the collar) and the point cap
            void Tri(Vector3 a, Vector3 b, Vector3 c, System.Collections.Generic.List<int> into, Vector3 outward, float u)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f) { var x = b; b = c; c = x; }
                int o = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(u, 0.5f)); uvs.Add(new Vector2(u, 0.5f)); uvs.Add(new Vector2(u, 0.5f));
                into.Add(o); into.Add(o + 1); into.Add(o + 2);
            }
            Vector3 back = -(spine[1] - spine[0]);
            for (int j = 1; j < 5; j++) Tri(Ring(0, 0), Ring(0, j + 1), Ring(0, j), flat, back, 0f);
            Vector3 endCore = spine[N] - up[N] * (0.45f * Mathf.Max(hs[N], 0.0015f));
            for (int j = 0; j < 6; j++) Tri(Ring(N, j), Ring(N, (j + 1) % 6), tip, bevel, (Ring(N, j) + Ring(N, (j + 1) % 6) + tip) / 3f - endCore + (tip - spine[N - 1]).normalized * 0.001f, 1f);
            var m = new Mesh { name = "KatanaBlade" };
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.subMeshCount = 2;
            m.SetTriangles(flat, 0);
            m.SetTriangles(bevel, 1);
            m.RecalculateNormals();
            m.RecalculateBounds();
            katanaBlade = m;
            katanaTip = tip;
            return m;
        }

        static void Machete(Transform t)
        {
            B(t, 0, 0, 0, 0.03f, 0.035f, 0.13f, Wood);
            B(t, 0, 0, 0.07f, 0.045f, 0.015f, 0.015f, Gun);
            B(t, 0, 0.01f, 0.27f, 0.004f, 0.05f, 0.38f, Gun);
            B(t, 0, 0.02f, 0.47f, 0.004f, 0.035f, 0.05f, Gun, -25f);
            Mark(t, "Muzzle", 0, 0, 0.5f);
            Mark(t, "GripR", 0, 0, 0);
            Mark(t, "GripL", -0.05f, -0.05f, -0.05f);
        }

        static void P9(Transform t)
        {
            B(t, 0, -0.055f, -0.01f, 0.03f, 0.11f, 0.045f, Poly, 15f);
            B(t, 0, 0.005f, 0.06f, 0.032f, 0.03f, 0.17f, Poly);
            B(t, 0, 0.035f, 0.06f, 0.03f, 0.032f, 0.19f, Gun);
            B(t, 0, -0.02f, 0.04f, 0.008f, 0.022f, 0.04f, Poly);
            C(t, 0, 0.035f, 0.157f, 0.007f, 0.012f, Steel);
            C(t, 0, 0.035f, 0.2465f, 0.0085f, 0.165f, Poly);              // suppressor, slim and long
            Mark(t, "Muzzle", 0, 0.035f, 0.33f);
            Mark(t, "GripR", 0, -0.05f, -0.01f);
            Mark(t, "GripL", -0.02f, -0.07f, 0.0f);
        }

        static void Magnum(Transform t)
        {
            B(t, 0, -0.06f, -0.015f, 0.036f, 0.12f, 0.05f, Wood, 15f);
            B(t, 0, 0.005f, 0.07f, 0.036f, 0.035f, 0.22f, Silver);
            B(t, 0, 0.045f, 0.08f, 0.034f, 0.045f, 0.26f, Silver);
            B(t, 0, 0.072f, 0.08f, 0.012f, 0.01f, 0.24f, Gun);
            B(t, 0, -0.022f, 0.045f, 0.009f, 0.024f, 0.045f, Gun);
            Mark(t, "Muzzle", 0, 0.045f, 0.215f);
            Mark(t, "GripR", 0, -0.055f, -0.015f);
            Mark(t, "GripL", -0.02f, -0.075f, 0.0f);
        }

        static void AR7(Transform t)
        {
            B(t, 0, 0.02f, 0.08f, 0.05f, 0.07f, 0.32f, Gun);
            B(t, 0, 0.025f, 0.33f, 0.055f, 0.06f, 0.2f, Wood);
            B(t, 0, 0.065f, 0.32f, 0.025f, 0.025f, 0.22f, Gun);
            C(t, 0, 0.03f, 0.52f, 0.011f, 0.22f, Gun);
            B(t, 0, 0.06f, 0.6f, 0.006f, 0.03f, 0.01f, Gun);
            B(t, 0, -0.06f, 0.12f, 0.03f, 0.1f, 0.06f, Bakelite, -10f);
            B(t, 0, -0.14f, 0.15f, 0.03f, 0.09f, 0.055f, Bakelite, -28f);
            B(t, 0, -0.05f, -0.03f, 0.032f, 0.1f, 0.045f, Wood, 18f);
            B(t, 0, 0.0f, -0.2f, 0.042f, 0.09f, 0.26f, Wood, -4f);
            B(t, 0, 0.065f, 0.12f, 0.01f, 0.02f, 0.04f, Gun);
            Mark(t, "Muzzle", 0, 0.03f, 0.64f);
            Mark(t, "GripR", 0, -0.04f, -0.03f);
            Mark(t, "GripL", 0, -0.0f, 0.3f);
        }

        static void R4(Transform t)
        {
            B(t, 0, 0.02f, 0.08f, 0.05f, 0.075f, 0.3f, Poly);
            B(t, 0, 0.025f, 0.32f, 0.056f, 0.062f, 0.22f, Tan);
            B(t, 0, 0.075f, 0.18f, 0.022f, 0.018f, 0.36f, Poly);
            C(t, 0, 0.028f, 0.5f, 0.01f, 0.18f, Gun);
            C(t, 0, 0.028f, 0.6f, 0.014f, 0.05f, Poly);
            B(t, 0, -0.08f, 0.12f, 0.028f, 0.13f, 0.06f, Poly, -8f);
            B(t, 0, -0.05f, -0.03f, 0.03f, 0.1f, 0.045f, Tan, 18f);
            C(t, 0, 0.02f, -0.15f, 0.014f, 0.16f, Gun);
            B(t, 0, 0.0f, -0.26f, 0.04f, 0.08f, 0.14f, Tan);
            Mark(t, "Muzzle", 0, 0.028f, 0.63f);
            Mark(t, "GripR", 0, -0.04f, -0.03f);
            Mark(t, "GripL", 0, 0.0f, 0.3f);
        }

        static void M60(Transform t)
        {
            B(t, 0, 0.03f, 0.1f, 0.08f, 0.1f, 0.45f, Olive);
            B(t, 0, 0.09f, 0.1f, 0.075f, 0.025f, 0.3f, Gun);
            C(t, 0, 0.035f, 0.55f, 0.014f, 0.5f, Gun);
            C(t, 0, 0.035f, 0.45f, 0.024f, 0.25f, Poly);
            // drum magazine straight down, its round faces toward the muzzle and the shooter
            B(t, 0, -0.02f, 0.12f, 0.03f, 0.04f, 0.04f, Olive);
            Prim.Part(t, PrimitiveType.Cylinder, new Vector3(0f, -0.09f, 0.12f), new Vector3(0.11f, 0.023f, 0.11f), Poly, new Vector3(90f, 0f, 0f));
            Prim.Part(t, PrimitiveType.Cylinder, new Vector3(0f, -0.09f, 0.12f), new Vector3(0.036f, 0.026f, 0.036f), Steel, new Vector3(90f, 0f, 0f));
            B(t, 0.015f, -0.005f, 0.6f, 0.008f, 0.008f, 0.2f, Gun, 8f);
            B(t, -0.015f, -0.005f, 0.6f, 0.008f, 0.008f, 0.2f, Gun, 8f);
            B(t, 0, -0.05f, -0.06f, 0.032f, 0.1f, 0.045f, Poly, 18f);
            B(t, 0, 0.0f, -0.25f, 0.05f, 0.1f, 0.28f, Olive, -3f);
            Mark(t, "Muzzle", 0, 0.035f, 0.82f);
            Mark(t, "GripR", 0, -0.05f, -0.06f);
            Mark(t, "GripL", 0, 0.0f, 0.42f);
        }

        static void Shotgun(Transform t)
        {
            B(t, 0, 0.015f, 0.05f, 0.05f, 0.07f, 0.22f, Gun);
            C(t, 0, 0.035f, 0.42f, 0.012f, 0.55f, Gun);
            C(t, 0, 0.005f, 0.36f, 0.011f, 0.42f, Gun);
            B(t, 0, -0.005f, 0.36f, 0.05f, 0.045f, 0.14f, Wood);
            B(t, 0, -0.04f, -0.06f, 0.034f, 0.09f, 0.05f, Wood, 22f);
            B(t, 0, -0.02f, -0.24f, 0.045f, 0.1f, 0.3f, Wood, -6f);
            B(t, 0, 0.055f, 0.68f, 0.006f, 0.012f, 0.01f, Silver);
            Mark(t, "Muzzle", 0, 0.035f, 0.7f);
            Mark(t, "GripR", 0, -0.04f, -0.06f);
            Mark(t, "GripL", 0, -0.02f, 0.36f);
        }

        /// <summary>
        /// P67: bullpup PDW (original design in the P90's family): the magazine lies on top along the gun, the
        /// grip is a thumbhole in the front of the body and the action sits behind the hand. Origin at the right hand.
        /// </summary>
        static void P67(Transform t)
        {
            // upper body and stock
            B(t, 0, 0.035f, -0.02f, 0.056f, 0.07f, 0.4f, Olive);
            B(t, 0, 0.012f, -0.225f, 0.058f, 0.115f, 0.03f, Poly);         // butt pad
            B(t, 0, -0.02f, -0.12f, 0.052f, 0.05f, 0.18f, Olive, 6f);     // belly behind the hand
            // thumbhole grip: rear grip, bottom bar and front post (the left hand holds it)
            B(t, 0, -0.04f, -0.005f, 0.034f, 0.09f, 0.042f, Poly, 14f);
            B(t, 0, -0.082f, 0.075f, 0.046f, 0.022f, 0.15f, Poly);
            B(t, 0, -0.045f, 0.152f, 0.046f, 0.09f, 0.034f, Poly, -10f);
            B(t, 0, 0.0f, 0.12f, 0.05f, 0.03f, 0.12f, Olive);
            // front: shroud, barrel and muzzle brake
            B(t, 0, 0.035f, 0.22f, 0.05f, 0.06f, 0.08f, Poly);
            C(t, 0, 0.035f, 0.29f, 0.0095f, 0.07f, Gun);
            C(t, 0, 0.035f, 0.33f, 0.013f, 0.025f, Poly);
            // trigger inside the thumbhole
            var trig = G(t, "Trigger", 0f, -0.012f, 0.045f);
            B(trig, 0, -0.022f, 0.004f, 0.007f, 0.036f, 0.01f, Gun, 12f);
            // magazine lying on top (smoked translucent body, brass rounds visible underneath)
            var mag = G(t, "Mag", 0f, 0.087f, -0.02f);
            B(mag, 0, 0.0f, 0.0f, 0.05f, 0.03f, 0.34f, Smoke);
            B(mag, 0, -0.006f, 0.0f, 0.016f, 0.012f, 0.3f, Brass);
            B(mag, 0, 0.0f, -0.17f, 0.052f, 0.032f, 0.02f, Poly);
            Mark(mag, "MagHold", 0f, 0.02f, -0.13f);
            // sight mount on the magazine well
            B(t, 0.031f, 0.095f, 0.05f, 0.006f, 0.02f, 0.05f, Poly);
            B(t, -0.031f, 0.095f, 0.05f, 0.006f, 0.02f, 0.05f, Poly);
            // charging handle on the left side
            var ch = G(t, "Charge", -0.031f, 0.04f, 0.15f);
            B(ch, -0.008f, 0f, 0f, 0.016f, 0.014f, 0.02f, Gun);
            Mark(ch, "ChargeHold", -0.02f, 0f, -0.01f);
            Mark(t, "Eject", 0.03f, 0.01f, -0.06f);
            Mark(t, "Muzzle", 0, 0.035f, 0.345f);
            Mark(t, "GripR", 0, -0.04f, -0.005f);
            Mark(t, "GripL", 0, -0.04f, 0.152f);
        }
        static void Sniper(Transform t)
        {
            B(t, 0, 0.02f, 0.1f, 0.06f, 0.08f, 0.4f, Olive);
            C(t, 0, 0.035f, 0.58f, 0.012f, 0.6f, Gun);
            B(t, 0, 0.035f, 0.9f, 0.035f, 0.03f, 0.06f, Gun);
            C(t, 0, 0.095f, 0.09f, 0.02f, 0.28f, Poly);
            C(t, 0, 0.095f, 0.25f, 0.027f, 0.05f, Poly);
            C(t, 0, 0.095f, -0.07f, 0.024f, 0.05f, Poly);
            C(t, 0, 0.095f, 0.276f, 0.022f, 0.003f, Lens);
            B(t, 0, 0.068f, 0.02f, 0.015f, 0.025f, 0.02f, Gun);
            B(t, 0, 0.068f, 0.17f, 0.015f, 0.025f, 0.02f, Gun);
            B(t, 0.045f, 0.035f, -0.02f, 0.04f, 0.012f, 0.012f, Gun);
            B(t, 0, -0.05f, 0.12f, 0.04f, 0.06f, 0.08f, Gun);
            B(t, 0, -0.04f, -0.05f, 0.034f, 0.1f, 0.05f, Olive, 22f);
            B(t, 0, -0.01f, -0.26f, 0.05f, 0.12f, 0.3f, Olive);
            B(t, 0, 0.06f, -0.24f, 0.04f, 0.03f, 0.16f, Olive);
            Mark(t, "Muzzle", 0, 0.035f, 0.94f);
            Mark(t, "GripR", 0, -0.04f, -0.05f);
            Mark(t, "GripL", 0, -0.01f, 0.3f);
        }
    }
}
