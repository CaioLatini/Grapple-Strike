using System;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Formato do ponto do red dot. AnelPonto = anel grande com ponto no centro (estilo holográfico).</summary>
    public enum RedDotShape { Ponto, AnelPonto, Cruz, Chevron }

    /// <summary>
    /// Ajustes do red dot (a mira das armas R4, M60 e Magnum), separados da retícula da tela. Valem para todas as armas
    /// com red dot e mudam na hora, inclusive com a arma na mão.
    /// </summary>
    [Serializable]
    public class RedDotConfig
    {
        public RedDotShape shape = RedDotShape.Ponto;
        /// <summary>Cor (vermelho, verde e azul de 0 a 1).</summary>
        public float r = 1f, g = 0.1f, b = 0.06f;
        /// <summary>Tamanho do ponto, de 1 a 10 (4 = o ponto original, uns 2,6 mm no vidro).</summary>
        public float size = 4f;
        /// <summary>Intensidade da luz, de 0,3 a 1.</summary>
        public float brightness = 1f;
        /// <summary>Brilho suave em volta do desenho.</summary>
        public bool glow = true;

        /// <summary>Enemy outline while aiming with a red dot (only enemies in sight, never through walls).</summary>
        public bool outline = true;
        /// <summary>Outline color (0 to 1).</summary>
        public float outR = 1f, outG = 0.12f, outB = 0.08f;
        /// <summary>Outline width in pixels of a 1080p screen.</summary>
        public float outlineWidth = 2.5f;
        /// <summary>Soft glow around the outline, 0 to 1.</summary>
        public float outlineGlow = 0.5f;

        public Color OutlineRgb => new Color(outR, outG, outB, 1f);
        public void SetRgb(Color c) { r = c.r; g = c.g; b = c.b; }
        public RedDotConfig Clone() => (RedDotConfig)MemberwiseClone();

        public void Clamp()
        {
            r = Safe(r, 0f, 1f, 1f);
            g = Safe(g, 0f, 1f, 0.1f);
            b = Safe(b, 0f, 1f, 0.06f);
            size = Safe(size, RedDotSettings.MinSize, RedDotSettings.MaxSize, 4f);
            brightness = Safe(brightness, RedDotSettings.MinBrightness, 1f, 1f);
            outR = Safe(outR, 0f, 1f, 1f);
            outG = Safe(outG, 0f, 1f, 0.12f);
            outB = Safe(outB, 0f, 1f, 0.08f);
            outlineWidth = Safe(outlineWidth, RedDotSettings.MinOutline, RedDotSettings.MaxOutline, 2.5f);
            outlineGlow = Safe(outlineGlow, 0f, 1f, 0.5f);
            if (!Enum.IsDefined(typeof(RedDotShape), shape)) shape = RedDotShape.Ponto;
        }

        static float Safe(float v, float min, float max, float fallback) => float.IsNaN(v) ? fallback : Mathf.Clamp(v, min, max);
    }

    /// <summary>
    /// The red dot settings, saved in PlayerPrefs, and the one texture + material every red dot shares: changing a setting
    /// redraws the texture and every red dot in the game (viewmodel or world) follows at once.
    /// </summary>
    public static class RedDotSettings
    {
        public const float MinSize = 1f, MaxSize = 10f, MinBrightness = 0.3f, MinOutline = 1f, MaxOutline = 6f;
        /// <summary>How far the aim has to be in (0 = hip, 1 = fully aimed) for the enemy outline to show.</summary>
        public const float OutlineAds = 0.5f;

        /// <summary>After a marked enemy goes out of sight (behind a wall or a box) the mark stays this long, then goes.</summary>
        public const float MarkLinger = 1f;

        static Material outlineMat, outlineThroughMat;

        /// <summary>Material of the red dot mark (shader in Resources/Shaders), kept in step with the settings.</summary>
        public static Material OutlineMaterial => MarkMaterial(false);

        /// <summary>
        /// The red dot mark: the enemy painted all in the outline color. throughWalls = the short linger after the
        /// enemy hides (drawn over the cover, fading out); otherwise it hides behind walls like the body.
        /// </summary>
        public static Material MarkMaterial(bool throughWalls)
        {
            ref Material m = ref throughWalls ? ref outlineThroughMat : ref outlineMat;
            if (m == null)
            {
                var sh = Resources.Load<Shader>("Shaders/EnemyOutline");
                if (sh == null) return null;
                m = new Material(sh) { name = throughWalls ? "EnemyMarkLinger" : "EnemyMark", hideFlags = HideFlags.DontSave };
                m.SetFloat("_ZTest", (float)(throughWalls ? UnityEngine.Rendering.CompareFunction.Always : UnityEngine.Rendering.CompareFunction.LessEqual));
                if (throughWalls) m.renderQueue = 3100; // after the transparent things too, so the cover never hides it
            }
            var c = Current;
            m.SetColor("_Color", c.OutlineRgb);
            m.SetFloat("_Width", c.outlineWidth);
            m.SetFloat("_Glow", c.outlineGlow);
            return m;
        }

        static Material teamEnemy, teamAlly;
        /// <summary>Strength (alpha) and width of the faint team outline: much weaker than the red dot mark.</summary>
        public const float TeamOutlineAlpha = 0.38f, TeamOutlineWidth = 1.3f;

        /// <summary>The faint team outline every other player always has: red for enemies, green for allies.</summary>
        public static Material TeamMaterial(bool enemy)
        {
            ref Material m = ref enemy ? ref teamEnemy : ref teamAlly;
            if (m == null)
            {
                var sh = Resources.Load<Shader>("Shaders/TeamOutline");
                if (sh == null) return null;
                m = new Material(sh) { name = enemy ? "TeamOutlineEnemy" : "TeamOutlineAlly", hideFlags = HideFlags.DontSave };
                m.SetColor("_Color", enemy ? new Color(1f, 0.16f, 0.1f, TeamOutlineAlpha) : new Color(0.2f, 1f, 0.3f, TeamOutlineAlpha));
                m.SetFloat("_Width", TeamOutlineWidth);
            }
            return m;
        }

        /// <summary>Whether this avatar counts as an enemy of the local player (everyone else in free-for-all).</summary>
        public static bool IsEnemy(PlayerAvatar target)
        {
            var local = PlayerAvatar.Local;
            if (local == null || target == null || target == local) return false;
            var gs = GameState.Instance;
            return (gs != null && gs.FreeForAll) || target.team.Value != local.team.Value;
        }

        static int outlineFrame = -1;
        static bool outlineAiming;

        /// <summary>
        /// True when the local player should see this avatar outlined: aiming down a red dot sight, outline on, and the
        /// avatar is a live enemy. Visibility is left to the depth test (the outline hides behind walls like the body).
        /// </summary>
        public static bool OutlineFor(PlayerAvatar target)
        {
            if (outlineFrame != Time.frameCount)
            {
                outlineFrame = Time.frameCount;
                var me = PlayerAvatar.Local;
                outlineAiming = me != null && me.alive.Value && Current.outline && me.weapons != null
                    && me.weapons.Current.sight == SightType.RedDot && me.weapons.AdsAmount >= OutlineAds;
                if (outlineAiming) { if (outlineMat != null) MarkMaterial(false); if (outlineThroughMat != null) MarkMaterial(true); } // follow setting changes made in the pause menu
            }
            if (!outlineAiming || target == null || !target.alive.Value) return false;
            var local = PlayerAvatar.Local;
            if (target == local) return false;
            var gs = GameState.Instance;
            return (gs != null && gs.FreeForAll) || target.team.Value != local.team.Value;
        }
        public static readonly string[] Names = { "Ponto", "Anel", "Cruz", "Chevron" };

        /// <summary>Tests use another prefix so they never touch the player's red dot.</summary>
        public static string KeyPrefix = "gs_rd_";

        /// <summary>Side of the square quad the reticle is drawn on, for a sight of scale 1 (m).</summary>
        public const float QuadSize = 0.022f;
        const int N = 128;

        static RedDotConfig cfg;
        static Texture2D tex;
        static Material mat;
        static string drawn;

        public static RedDotConfig Default() => new RedDotConfig();

        public static RedDotConfig Current
        {
            get
            {
                if (cfg == null) Load();
                return cfg;
            }
        }

        public static void Save()
        {
            Current.Clamp();
            PlayerPrefs.SetString(KeyPrefix + "cfg", JsonUtility.ToJson(cfg));
            Refresh();
        }

        public static void ResetToDefault()
        {
            cfg = Default();
            Save();
        }

        public static void Load()
        {
            cfg = Default();
            string json = PlayerPrefs.GetString(KeyPrefix + "cfg", "");
            if (json.Length > 0)
            {
                try { JsonUtility.FromJsonOverwrite(json, cfg); }
                catch (ArgumentException) { cfg = Default(); }
            }
            cfg.Clamp();
            Refresh();
        }

        /// <summary>Deletes everything saved under the current prefix (tests).</summary>
        public static void DeleteSaved()
        {
            PlayerPrefs.DeleteKey(KeyPrefix + "cfg");
            cfg = null;
        }

        /// <summary>White reticle (alpha = shape) for the current settings. Also used by the menu preview.</summary>
        public static Texture2D Texture
        {
            get
            {
                if (cfg == null) Load();
                Refresh();
                return tex;
            }
        }

        /// <summary>Additive material of the reticle quad, shared by every red dot.</summary>
        public static Material Material
        {
            get
            {
                if (cfg == null) Load();
                if (mat == null)
                {
                    mat = new Material(MatCache.Additive(Color.white)) { name = "RedDotReticle" };
                    drawn = null;
                }
                Refresh();
                return mat;
            }
        }

        /// <summary>The color the reticle shines with (color x brightness).</summary>
        public static Color Light
        {
            get
            {
                float k = Current.brightness * 0.5f; // the additive shader brightens 4x: full brightness still saturates
                return new Color(Current.r * k, Current.g * k, Current.b * k, 1f);
            }
        }

        static readonly System.Collections.Generic.Dictionary<string, Texture2D> others = new System.Collections.Generic.Dictionary<string, Texture2D>();

        /// <summary>A reticle texture for other settings (menu cards); cached.</summary>
        public static Texture2D TextureFor(RedDotConfig c)
        {
            string key = c.shape + "|" + c.size.ToString("0.0") + "|" + c.glow; // the texture is white: color does not matter
            if (others.TryGetValue(key, out var t) && t != null) return t;
            if (others.Count > 24)
            {
                foreach (var o in others.Values) if (o != null) UnityEngine.Object.Destroy(o);
                others.Clear();
            }
            t = NewTexture();
            Paint(t, c);
            others[key] = t;
            return t;
        }

        static Texture2D NewTexture() => new Texture2D(N, N, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "RedDotReticle" };

        static void Refresh()
        {
            string key = JsonUtility.ToJson(cfg);
            if (key == drawn && tex != null) return;
            drawn = key;
            if (tex == null) tex = NewTexture();
            Paint(tex, cfg);
            if (mat != null)
            {
                mat.mainTexture = tex;
                if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", Light);
            }
        }

        static void Paint(Texture2D t, RedDotConfig c)
        {
            var px = new Color32[N * N];
            float aa = 1f / N;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2((x + 0.5f) / N - 0.5f, (y + 0.5f) / N - 0.5f);
                    float d = Distance(p, c);
                    float core = Mathf.Clamp01(0.5f - d / aa);
                    float halo = c.glow ? Mathf.Pow(Mathf.Clamp01(1f - Mathf.Max(0f, d) / 0.06f), 2f) * 0.32f : 0f;
                    byte a = (byte)Mathf.RoundToInt(Mathf.Max(core, halo) * 255f);
                    px[y * N + x] = new Color32(255, 255, 255, a);
                }
            t.SetPixels32(px);
            t.Apply(true);
        }

        /// <summary>Distance (in quad units, negative inside) from p to the reticle drawing.</summary>
        static float Distance(Vector2 p, RedDotConfig c)
        {
            float rd = c.size * 0.01465f; // 4 -> 2.6 mm on a 22 mm quad
            float dot = p.magnitude - rd;
            switch (c.shape)
            {
                case RedDotShape.AnelPonto:
                    return Mathf.Min(dot, Mathf.Abs(p.magnitude - 0.4f) - 0.014f);
                case RedDotShape.Cruz:
                {
                    float half = Mathf.Max(0.012f, rd * 0.45f);
                    float bars = float.MaxValue;
                    float ax = Mathf.Abs(p.x), ay = Mathf.Abs(p.y);
                    // four bars from 0.12 to 0.36 away from the center
                    bars = Mathf.Min(bars, Box(new Vector2(ax - 0.24f, ay), new Vector2(0.12f, half)));
                    bars = Mathf.Min(bars, Box(new Vector2(ax, ay - 0.24f), new Vector2(half, 0.12f)));
                    return Mathf.Min(bars, p.magnitude - rd * 0.7f);
                }
                case RedDotShape.Chevron:
                {
                    // an upside-down V whose tip is the aim point
                    float half = Mathf.Max(0.012f, rd * 0.45f);
                    var q = new Vector2(Mathf.Abs(p.x), p.y);
                    return Segment(q, Vector2.zero, new Vector2(0.2f, -0.2f)) - half;
                }
                default:
                    return dot;
            }
        }

        static float Box(Vector2 p, Vector2 half)
        {
            var d = new Vector2(Mathf.Abs(p.x) - half.x, Mathf.Abs(p.y) - half.y);
            return new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude + Mathf.Min(Mathf.Max(d.x, d.y), 0f);
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }
    }
}
