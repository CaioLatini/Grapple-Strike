using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Weapon skins: every weapon has its default look plus its own list of skins (all free), picked in the Arsenal and
    /// saved on this computer. Families: camouflage, psychedelic, prints (shader patterns), lines (the same theme on
    /// several weapons: Fogarel, Arbóreo, Glitec, Degradê) and artistic skins (a real drawing, one per theme).
    /// Patterns are drawn by the toon shader in the part's object space. Lines and artistic skins are pictures
    /// (Resources/Skins) projected on the side of the whole weapon (shader pattern 16) or laid along the katana blade
    /// with the blade's own UVs (pattern 17). Other players see your choice through PlayerSession.skins (4 bits per
    /// weapon id); bots pick a fixed skin per name.
    /// </summary>
    public static class WeaponSkins
    {
        /// <summary>Most skins a weapon can have (default included): 4 bits per weapon in PlayerSession.skins.</summary>
        public const int MaxCount = 16;

        public enum Role { Body, Furniture, Metal }

        public enum Family { Padrao, Camuflada, Psicodelica, Estampa, Linha, Artistica }

        /// <summary>How a picture is laid on the weapon: Cover keeps its proportions and fills the side (crops the
        /// rest), Stretch spans it over the whole length and height, Uv uses the mesh UVs (katana blade).</summary>
        public enum Fit { Cover, Stretch, Uv }

        /// <summary>How one role is repainted: a shader pattern (1..15, see Toon.shader), a picture (16/17) or a solid color (pattern 0).</summary>
        public class Layer
        {
            public int pattern;
            public Color a, b, c, glow;
            public float scale = 12f, smooth = 0.35f, metal;
            public string tex;            // picture (Resources/Skins) for patterns 16 and 17
            public Fit fit;
            public float glowAt = 2f;     // pictures: brightness above which a pixel shines (2 = never)
        }

        public class Skin
        {
            public string pt, en;
            public Color swatch;          // menu chip
            public Family family;
            public string tex;            // picture shown on the menu chip (lines and artistic skins)
            public Layer body, furniture, metal;
            public bool bladeOnly;        // katana pictures: only the blade takes them, the gold fittings stay
            public Layer For(Role r) => r == Role.Body ? body : r == Role.Furniture ? furniture : metal;
        }

        static Layer Pat(int p, Color a, Color b, Color c = default, float scale = 12f, float smooth = 0.35f, float metal = 0f, Color glow = default)
            => new Layer { pattern = p, a = a, b = b, c = c, scale = scale, smooth = smooth, metal = metal, glow = glow };

        static Layer Solid(Color c, float smooth = 0.35f, float metal = 0f) => new Layer { pattern = 0, a = c, smooth = smooth, metal = metal };

        static Layer Pic(string tex, Fit fit, float smooth = 0.4f, float metal = 0f, float glowAt = 2f, float glow = 0f)
            => new Layer { pattern = fit == Fit.Uv ? 17 : 16, tex = tex, fit = fit, smooth = smooth, metal = metal, glowAt = glowAt, glow = new Color(glow, glow, glow) };

        static Color C(float r, float g, float b) => new Color(r, g, b);

        // ---- shared finishes
        static Layer DarkMetal => Solid(C(0.09f, 0.09f, 0.1f), 0.5f, 0.6f);

        /// <summary>One look of the catalogue; k scales the pattern to the weapon's size (small weapons get a finer print).</summary>
        class Look
        {
            public string pt, en;
            public Color swatch, wrap;
            public Family family;
            public System.Func<float, Layer> layer;
            public string tex;            // picture looks
            public Fit fit;
            public float smooth = 0.4f, metal, glowAt = 2f, glow;
            public bool Picture => tex != null;
        }

        static Look L(string pt, string en, Family f, Color swatch, Color wrap, System.Func<float, Layer> layer)
            => new Look { pt = pt, en = en, family = f, swatch = swatch, wrap = wrap, layer = layer };

        static Look P(string pt, string en, Family f, string tex, Fit fit, Color swatch, Color wrap, float smooth = 0.4f, float metal = 0f, float glowAt = 2f, float glow = 0f)
            => new Look { pt = pt, en = en, family = f, tex = tex, fit = fit, swatch = swatch, wrap = wrap, smooth = smooth, metal = metal, glowAt = glowAt, glow = glow };

        // ---------------- catalogue
        // camouflage
        static readonly Look Selva = L("Selva", "Jungle", Family.Camuflada, C(0.33f, 0.38f, 0.2f), C(0.17f, 0.21f, 0.11f),
            k => Pat(1, C(0.33f, 0.38f, 0.2f), C(0.17f, 0.21f, 0.11f), C(0.52f, 0.44f, 0.28f), 9f * k));
        static readonly Look Deserto = L("Deserto", "Desert", Family.Camuflada, C(0.76f, 0.66f, 0.48f), C(0.46f, 0.37f, 0.26f),
            k => Pat(2, C(0.78f, 0.68f, 0.5f), C(0.62f, 0.52f, 0.36f), C(0.46f, 0.37f, 0.26f), 18f * k));
        static readonly Look Artico = L("Ártico", "Arctic", Family.Camuflada, C(0.8f, 0.85f, 0.92f), C(0.36f, 0.4f, 0.48f),
            k => Pat(2, C(0.86f, 0.89f, 0.93f), C(0.56f, 0.62f, 0.7f), C(0.3f, 0.34f, 0.42f), 18f * k, 0.3f));
        static readonly Look Noturno = L("Noturno", "Night", Family.Camuflada, C(0.12f, 0.15f, 0.26f), C(0.05f, 0.06f, 0.1f),
            k => Pat(2, C(0.1f, 0.12f, 0.2f), C(0.05f, 0.06f, 0.1f), C(0.2f, 0.25f, 0.38f), 18f * k));
        static readonly Look Pantano = L("Pântano", "Swamp", Family.Camuflada, C(0.29f, 0.31f, 0.17f), C(0.16f, 0.15f, 0.09f),
            k => Pat(1, C(0.29f, 0.31f, 0.17f), C(0.2f, 0.17f, 0.1f), C(0.4f, 0.45f, 0.25f), 8f * k, 0.25f));
        // psychedelic
        static readonly Look Acido = L("Ácido", "Acid", Family.Psicodelica, C(1f, 0.15f, 0.6f), C(0.3f, 0.04f, 0.2f),
            k => Pat(12, C(1f, 0.15f, 0.6f), C(1f, 0.9f, 0.1f), C(0.1f, 0.85f, 0.95f), 12f * k, 0.45f));
        static readonly Look Miragem = L("Miragem", "Mirage", Family.Psicodelica, C(1f, 0.45f, 0.1f), C(0.2f, 0.05f, 0.3f),
            k => Pat(12, C(1f, 0.45f, 0.1f), C(0.45f, 0.1f, 0.75f), C(0.1f, 0.75f, 0.6f), 12f * k, 0.45f));
        static readonly Look Hipnose = L("Hipnose", "Hypnosis", Family.Psicodelica, C(0.92f, 0.92f, 0.92f), C(0.08f, 0.08f, 0.09f),
            k => Pat(13, C(0.95f, 0.95f, 0.95f), C(0.06f, 0.06f, 0.07f), C(0.5f, 0.5f, 0.52f), 14f * k, 0.45f));
        // prints (patterns)
        static readonly Look Quadrinho = L("Quadrinho", "Comic", Family.Estampa, C(1f, 0.85f, 0.15f), C(0.6f, 0.06f, 0.08f),
            k => Pat(5, C(1f, 0.85f, 0.15f), C(0.9f, 0.12f, 0.15f), default, 22f * k, 0.3f));
        static readonly Look Onda = L("Grande Onda", "Great Wave", Family.Estampa, C(0.13f, 0.35f, 0.65f), C(0.08f, 0.18f, 0.42f),
            k => Pat(11, C(0.08f, 0.18f, 0.42f), C(0.35f, 0.6f, 0.82f), C(0.96f, 0.94f, 0.86f), 14f * k, 0.4f));
        static readonly Look Sakura = L("Sakura", "Sakura", Family.Estampa, C(0.96f, 0.68f, 0.78f), C(0.5f, 0.12f, 0.26f),
            k => Pat(10, C(0.86f, 0.42f, 0.58f), C(1f, 0.9f, 0.94f), C(0.95f, 0.75f, 0.25f), 16f * k, 0.45f));
        // lines: the same theme on several weapons
        static readonly Look Fogarel = P("Fogarel", "Fogarel", Family.Linha, "fogarel", Fit.Stretch, C(1f, 0.45f, 0.08f), C(0.1f, 0.08f, 0.08f), 0.45f, 0.2f, 0.82f, 1.4f);
        static readonly Look Arboreo = P("Arbóreo", "Arboreal", Family.Linha, "arboreo", Fit.Cover, C(0.35f, 0.85f, 0.85f), C(0.08f, 0.1f, 0.25f), 0.45f, 0f, 0.8f, 1.1f);
        static readonly Look Glitec = P("Glitec", "Glitec", Family.Linha, "glitec", Fit.Cover, C(1f, 0.2f, 0.85f), C(0.05f, 0.05f, 0.12f), 0.6f, 0.2f, 0.72f, 1.8f);
        static readonly Look Degrade = P("Degradê", "Gradient", Family.Linha, "degrade", Fit.Stretch, C(0.3f, 0.9f, 0.4f), C(0.12f, 0.12f, 0.3f), 0.7f, 0.35f);
        static readonly Look DegradeBlade = P("Degradê", "Gradient", Family.Linha, "degrade", Fit.Uv, C(0.3f, 0.9f, 0.4f), C(0.12f, 0.12f, 0.3f), 0.75f, 0.6f);
        // artistic: a drawing
        static readonly Look Vibora = P("Víbora Neon", "Neon Viper", Family.Artistica, "katana_vibora", Fit.Uv, C(0.35f, 1f, 0.2f), C(0.05f, 0.12f, 0.06f), 0.7f, 0.5f, 0.75f, 2.2f);
        static readonly Look ChamaDourada = P("Chama Dourada", "Golden Flame", Family.Artistica, "katana_chama", Fit.Uv, C(0.95f, 0.3f, 0.08f), C(0.08f, 0.08f, 0.16f), 0.65f, 0.55f, 0.9f, 0.9f);
        static readonly Look Explosao = P("Explosão Mental", "Mind Blown", Family.Artistica, "explosao_mental", Fit.Cover, C(1f, 0.55f, 0.15f), C(0.1f, 0.05f, 0.2f));
        static readonly Look Carmesim = P("Carmesim", "Crimson", Family.Artistica, "carmesim", Fit.Cover, C(0.8f, 0.06f, 0.14f), C(0.1f, 0.05f, 0.07f));
        static readonly Look Medusa = P("Medusa", "Medusa", Family.Artistica, "medusa", Fit.Cover, C(0.25f, 0.6f, 0.45f), C(0.08f, 0.14f, 0.1f), 0.45f, 0.15f);
        static readonly Look Caveiras = P("Caveiras e Rosas", "Skulls & Roses", Family.Artistica, "caveiras_rosas", Fit.Cover, C(0.75f, 0.08f, 0.12f), C(0.05f, 0.05f, 0.05f));
        static readonly Look Crocodilo = P("Crocodilo", "Crocodile", Family.Artistica, "crocodilo", Fit.Cover, C(0.3f, 0.5f, 0.18f), C(0.12f, 0.16f, 0.07f));
        static readonly Look Grafite = P("Grafite", "Graffiti", Family.Artistica, "grafite", Fit.Cover, C(0.2f, 0.75f, 1f), C(0.12f, 0.12f, 0.14f));
        static readonly Look Luau = P("Luau", "Luau", Family.Artistica, "luau", Fit.Cover, C(0.95f, 0.5f, 0.3f), C(0.12f, 0.06f, 0.2f), 0.4f, 0f, 0.9f, 0.8f);
        static readonly Look Colmeia = P("Colmeia", "Beehive", Family.Artistica, "colmeia", Fit.Cover, C(1f, 0.72f, 0.1f), C(0.2f, 0.12f, 0.03f), 0.55f);
        static readonly Look Dragao = P("Dragão de Fogo", "Fire Dragon", Family.Artistica, "dragao_fogo", Fit.Cover, C(0.95f, 0.25f, 0.05f), C(0.06f, 0.03f, 0.03f), 0.45f, 0.1f, 0.85f, 1.2f);
        static readonly Look Chiclete = P("Chiclete", "Bubblegum", Family.Artistica, "chiclete", Fit.Cover, C(1f, 0.5f, 0.75f), C(0.45f, 0.15f, 0.35f), 0.6f);

        /// <summary>Guns: patterns cover body and furniture (camo keeps the bare metal, the loud ones get dark metal);
        /// pictures cover the whole side. Blades: the print goes on the steel, the wrap gets a matching solid color.</summary>
        static Skin Make(Look l, float k, bool blade)
        {
            var s = new Skin { pt = l.pt, en = l.en, swatch = l.swatch, family = l.family, tex = l.tex };
            if (l.Picture)
            {
                var pic = Pic(l.tex, l.fit, l.smooth, l.metal, l.glowAt, l.glow);
                if (blade) { s.body = Solid(l.wrap, 0.2f); s.metal = pic; s.bladeOnly = l.fit == Fit.Uv; }
                else { s.body = pic; s.furniture = pic; s.metal = pic; }
                return s;
            }
            var layer = l.layer(k);
            if (blade) { s.body = Solid(l.wrap, 0.2f); s.metal = layer; }
            else { s.body = layer; s.furniture = layer; s.metal = l.family == Family.Camuflada ? null : DarkMetal; }
            return s;
        }

        static Skin[] Set(float k, bool blade, params Look[] looks)
        {
            var list = new Skin[Mathf.Min(looks.Length, MaxCount - 1)];
            for (int i = 0; i < list.Length; i++) list[i] = Make(looks[i], k, blade);
            return list;
        }

        static readonly Dictionary<int, Skin[]> Defs = BuildDefs();

        static Dictionary<int, Skin[]> BuildDefs()
        {
            var d = new Dictionary<int, Skin[]>();
            d[WeaponDB.Katana] = Set(2f, true, Selva, Artico, Acido, Hipnose, Sakura, Onda, DegradeBlade, Vibora, ChamaDourada);
            d[WeaponDB.Machete] = Set(2f, true, Deserto, Miragem, Quadrinho);
            d[WeaponDB.P9] = Set(1.6f, false, Artico, Miragem, Hipnose, Quadrinho, Glitec, Explosao, Carmesim);
            d[WeaponDB.Magnum] = Set(1.6f, false, Deserto, Acido, Degrade, Fogarel, Glitec);
            d[WeaponDB.AR7] = Set(1f, false, Noturno, Pantano, Acido, Hipnose, Arboreo, Grafite, Luau, Colmeia);
            d[WeaponDB.R4] = Set(1f, false, Selva, Noturno, Acido, Hipnose);
            d[WeaponDB.M60] = Set(1f, false, Deserto, Miragem, Quadrinho, Onda, Glitec, Dragao, Carmesim);
            d[WeaponDB.Shotgun] = Set(1f, false, Selva, Acido, Hipnose, Sakura, Fogarel, Crocodilo);
            d[WeaponDB.Sniper] = Set(0.85f, false, Artico, Noturno, Miragem, Onda, Fogarel, Degrade, Chiclete, Colmeia, Dragao);
            d[WeaponDB.P67] = Set(1.4f, false, Selva, Acido, Hipnose, Sakura, Arboreo, Medusa, Caveiras);
            return d;
        }

        /// <summary>Skins of a weapon, the default look included.</summary>
        public static int CountFor(int id) => Defs.TryGetValue(id, out var s) ? s.Length + 1 : 1;

        /// <summary>Most skins any weapon has (tests lay them out in a grid).</summary>
        public static int MostSkins
        {
            get { int n = 1; foreach (var kv in Defs) n = Mathf.Max(n, kv.Value.Length + 1); return n; }
        }

        static string FamilyKey(Family f)
        {
            switch (f)
            {
                case Family.Camuflada: return "Camuflada";
                case Family.Psicodelica: return "Psicodélica";
                case Family.Estampa: return "Estampa";
                case Family.Linha: return "Linha";
                case Family.Artistica: return "Artística";
                default: return "Padrão";
            }
        }

        /// <summary>The style family of a weapon's skin, as a Portuguese key for Loc.T.</summary>
        public static string FamilyName(int id, int skin)
        {
            var s = Get(id, skin);
            return s == null ? "Padrão" : FamilyKey(s.family);
        }

        /// <summary>The skin (1..), or null for the default look.</summary>
        public static Skin Get(int id, int skin)
            => skin > 0 && Defs.TryGetValue(id, out var s) && skin <= s.Length ? s[skin - 1] : null;

        public static string Name(int id, int skin)
        {
            var s = Get(id, skin);
            if (s == null) return Loc.T("Padrão");
            return Loc.En ? s.en : s.pt;
        }

        public static Color Swatch(int id, int skin)
        {
            var s = Get(id, skin);
            return s != null ? s.swatch : new Color(0.35f, 0.35f, 0.38f);
        }

        /// <summary>The picture of a line or artistic skin (null for patterns and the default look).</summary>
        public static Texture2D Preview(int id, int skin)
        {
            var s = Get(id, skin);
            return s != null && s.tex != null ? Picture(s.tex) : null;
        }

        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>();

        static Texture2D Picture(string name)
        {
            if (pictures.TryGetValue(name, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>("Skins/" + name);
            if (t != null) { t.wrapMode = TextureWrapMode.Clamp; t.anisoLevel = 4; }
            else Debug.LogWarning("[GrappleStrike] skin picture missing: Skins/" + name);
            pictures[name] = t;
            return t;
        }

        // ---------------- selection (this computer)

        /// <summary>Tests: picks are kept in memory only, so they never touch the player's saved settings.</summary>
        public static bool Volatile;
        static readonly Dictionary<int, int> volatilePicks = new Dictionary<int, int>();

        public static int Selected(int id)
        {
            if (Volatile) return volatilePicks.TryGetValue(id, out int v) ? Mathf.Clamp(v, 0, CountFor(id) - 1) : 0;
            return Mathf.Clamp(PlayerPrefs.GetInt("gs_skin_" + id, 0), 0, CountFor(id) - 1);
        }

        public static void Select(int id, int skin)
        {
            skin = Mathf.Clamp(skin, 0, CountFor(id) - 1);
            if (Volatile) volatilePicks[id] = skin;
            else PlayerPrefs.SetInt("gs_skin_" + id, skin);
            if (PlayerSession.Local != null && PlayerSession.Local.IsOwner) PlayerSession.Local.skins.Value = PackSelection();
            var vm = CameraRig.Instance != null ? CameraRig.Instance.viewmodel : null;
            if (vm != null) vm.RefreshSkin();
        }

        /// <summary>Every weapon's pick in one number: 4 bits per weapon id.</summary>
        public static ulong PackSelection()
        {
            ulong p = 0;
            foreach (var d in WeaponDB.All)
                if (d.id >= 0 && d.id < 16) p |= (ulong)(Selected(d.id) & 0xF) << (d.id * 4);
            return p;
        }

        public static int Unpack(ulong packed, int id)
            => id >= 0 && id < 16 ? Mathf.Clamp((int)((packed >> (id * 4)) & 0xF), 0, CountFor(id) - 1) : 0;

        /// <summary>Bots: a fixed skin per bot name and weapon (some keep the default look).</summary>
        public static int ForBot(string botName, int id)
        {
            unchecked
            {
                int h = 17;
                foreach (char ch in botName ?? "") h = h * 31 + ch;
                h = h * 31 + id * 7919;
                return (int)((uint)h % CountFor(id));
            }
        }

        // ---------------- painting

        static readonly Dictionary<(Material, string), Material> cache = new Dictionary<(Material, string), Material>();
        static readonly int IdPattern = Shader.PropertyToID("_SkinPattern"), IdA = Shader.PropertyToID("_SkinA"),
            IdB = Shader.PropertyToID("_SkinB"), IdC = Shader.PropertyToID("_SkinC"), IdGlow = Shader.PropertyToID("_SkinGlow"),
            IdScale = Shader.PropertyToID("_SkinScale"), IdGloss = Shader.PropertyToID("_Glossiness"), IdMetal = Shader.PropertyToID("_Metallic"),
            IdEmission = Shader.PropertyToID("_EmissionColor"), IdTex = Shader.PropertyToID("_SkinTex"), IdRect = Shader.PropertyToID("_SkinRect"),
            IdRow0 = Shader.PropertyToID("_SkinRow0"), IdRow1 = Shader.PropertyToID("_SkinRow1"), IdRow2 = Shader.PropertyToID("_SkinRow2"),
            IdGlowAt = Shader.PropertyToID("_SkinGlowAt");

        /// <summary>Which part of the weapon a material is, from its color: bare metal, wood/tan furniture or the body.</summary>
        public static Role Classify(Material m)
        {
            Color c = m.color;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            float metal = m.HasProperty(IdMetal) ? m.GetFloat(IdMetal) : 0f;
            float gloss = m.HasProperty(IdGloss) ? m.GetFloat(IdGloss) : 0f;
            if (metal >= 0.3f || (s < 0.15f && v > 0.45f && gloss >= 0.5f)) return Role.Metal;
            if (h > 0.02f && h < 0.14f && s > 0.3f && v > 0.15f) return Role.Furniture;
            return Role.Body;
        }

        static bool Paintable(Renderer r) => (r is MeshRenderer || r is SkinnedMeshRenderer) && r.gameObject.name != "sight";

        /// <summary>Box of the weapon in its own space (the sights left out); the katana counts its blade only.</summary>
        static Bounds WeaponBox(GameObject root, bool bladeOnly)
        {
            var w2l = root.transform.worldToLocalMatrix;
            bool any = false;
            var box = new Bounds();
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!Paintable(r) || (bladeOnly && r.gameObject.name != "blade")) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = w2l * r.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                    else box.Encapsulate(p);
                }
            }
            return box;
        }

        /// <summary>Where the picture lands on the side (z along the gun, y up): u = z * x + y, v = y * z + w.</summary>
        static Vector4 PictureRect(Bounds b, Fit fit, Texture2D tex)
        {
            float L = Mathf.Max(b.size.z, 0.01f), H = Mathf.Max(b.size.y, 0.01f);
            if (fit != Fit.Cover || tex == null)
                return new Vector4(1f / L, -b.min.z / L, 1f / H, -b.min.y / H);
            float aspect = tex.width / (float)Mathf.Max(1, tex.height);
            if (L / H >= aspect)
            {
                float th = L / aspect; // picture height in meters
                return new Vector4(1f / L, -b.min.z / L, 1f / th, 0.5f - b.center.y / th);
            }
            float tw = H * aspect;
            return new Vector4(1f / tw, 0.5f - b.center.z / tw, 1f / H, -b.min.y / H);
        }

        /// <summary>Repaints a freshly built weapon model (WeaponModelFactory) with a skin. Sights keep their look.</summary>
        public static void Apply(GameObject root, int id, int skin)
        {
            var def = Get(id, skin);
            if (def == null || root == null || Toonify.Shader == null) return;
            bool pictures = def.body?.tex != null || def.metal?.tex != null;
            Bounds box = pictures ? WeaponBox(root, def.bladeOnly) : default;
            var w2l = root.transform.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (!Paintable(r)) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                Matrix4x4 toRoot = w2l * r.transform.localToWorldMatrix;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || m.shader != Toonify.Shader) continue;
                    if (m.HasProperty(IdEmission) && m.GetColor(IdEmission).maxColorComponent > 0.05f) continue;
                    var layer = def.For(Classify(m));
                    if (layer == null) continue;
                    if (def.bladeOnly && layer.tex != null && r.gameObject.name != "blade") continue;
                    mats[i] = Painted(m, id, skin, layer, toRoot, box);
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        static int Q(float v) => Mathf.RoundToInt(v * 2000f);

        static Material Painted(Material src, int id, int skin, Layer l, Matrix4x4 toRoot, Bounds box)
        {
            bool projected = l.pattern == 16;
            // projected pictures depend on where the part sits in the weapon: one material per placement
            string key = id + "_" + skin;
            if (projected)
                key += "_" + Q(toRoot.m00) + "," + Q(toRoot.m01) + "," + Q(toRoot.m02) + "," + Q(toRoot.m03) + "," + Q(toRoot.m10) + "," + Q(toRoot.m11) + ","
                     + Q(toRoot.m12) + "," + Q(toRoot.m13) + "," + Q(toRoot.m20) + "," + Q(toRoot.m21) + "," + Q(toRoot.m22) + "," + Q(toRoot.m23)
                     + "|" + Q(box.min.z) + "," + Q(box.max.z) + "," + Q(box.min.y) + "," + Q(box.max.y);
            if (cache.TryGetValue((src, key), out var m) && m != null) return m;
            m = new Material(src) { name = src.name + " skin" + id + "_" + skin };
            if (l.pattern <= 0)
            {
                m.color = l.a;
                m.mainTexture = null;
                m.SetFloat(IdPattern, 0f);
            }
            else if (l.tex != null)
            {
                var tex = Picture(l.tex);
                m.SetFloat(IdPattern, tex != null ? l.pattern : 0f);
                m.color = Color.Lerp(l.a, Color.gray, 0.5f);
                m.SetTexture(IdTex, tex);
                m.SetColor(IdGlow, l.glow);
                m.SetFloat(IdGlowAt, l.glowAt);
                m.SetVector(IdRect, PictureRect(box, l.fit, tex));
                m.SetVector(IdRow0, toRoot.GetRow(0));
                m.SetVector(IdRow1, toRoot.GetRow(1));
                m.SetVector(IdRow2, toRoot.GetRow(2));
                if (l.pattern == 17) m.SetTextureScale("_MainTex", Vector2.one);
            }
            else
            {
                m.SetFloat(IdPattern, l.pattern);
                m.SetColor(IdA, l.a);
                m.SetColor(IdB, l.b);
                m.SetColor(IdC, l.c);
                m.SetColor(IdGlow, l.glow);
                m.SetFloat(IdScale, l.scale);
            }
            m.SetFloat(IdGloss, l.smooth);
            m.SetFloat(IdMetal, l.metal);
            cache[(src, key)] = m;
            return m;
        }
    }
}
