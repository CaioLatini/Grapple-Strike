using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>Layer indices and masks. Layers are created by the editor bootstrap (GrappleStrike menu).</summary>
    public static class Layers
    {
        public const int Default = 0;
        public const int Player = 8;
        public const int Hitbox = 9;
        public const int Viewmodel = 10;
        public const int Corpse = 11;
        public const int Clip = 12;

        public const int WorldMask = 1 << Default;
        public const int ShotMask = (1 << Default) | (1 << Hitbox);
        public const int GroundMask = (1 << Default) | (1 << Clip);
        public const int HookMask = 1 << Default;

        public static void SetRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform t in go.transform) SetRecursive(t.gameObject, layer);
        }

        /// <summary>Applied at runtime too, so the collision matrix is right even if project settings drift.</summary>
        public static void ApplyCollisionMatrix()
        {
            for (int i = 0; i < 32; i++)
            {
                Physics.IgnoreLayerCollision(Hitbox, i, true);
                Physics.IgnoreLayerCollision(Viewmodel, i, true);
                Physics.IgnoreLayerCollision(Clip, i, i != Player);
            }
            Physics.IgnoreLayerCollision(Corpse, Player, true);
            Physics.IgnoreLayerCollision(Corpse, Default, false);
            Physics.IgnoreLayerCollision(Corpse, Corpse, false);
        }
    }

    public static class GameSettings
    {
        // Read every frame (mouse look, camera, crosshair), so the values are cached instead of asking PlayerPrefs each time.
        static float? sens, fov, vol, music;
        static int adsToggle = -1, lang = -1, showFps = -1;

        public static float Sensitivity { get => sens ??= PlayerPrefs.GetFloat("gs_sens", 1.6f); set { sens = value; PlayerPrefs.SetFloat("gs_sens", value); } }
        /// <summary>CS-style FOV: horizontal degrees on a 4:3 frame (hor+ on wider screens).</summary>
        public static float FovCS { get => fov ??= PlayerPrefs.GetFloat("gs_fov", 90f); set { fov = value; PlayerPrefs.SetFloat("gs_fov", value); } }
        public static float Volume { get => vol ??= PlayerPrefs.GetFloat("gs_vol", 0.7f); set { vol = value; PlayerPrefs.SetFloat("gs_vol", value); AudioListener.volume = value; } }
        /// <summary>Volume da música do menu e do lobby, 0 a 1 (multiplica o volume geral).</summary>
        public static float MusicVolume { get => music ??= PlayerPrefs.GetFloat("gs_music", 0.8f); set { music = Mathf.Clamp01(value); PlayerPrefs.SetFloat("gs_music", music.Value); } }
        /// <summary>false = segurar o botão direito para mirar; true = clicar para alternar.</summary>
        public static bool AdsToggle
        {
            get { if (adsToggle < 0) adsToggle = PlayerPrefs.GetInt("gs_adstoggle", 0); return adsToggle == 1; }
            set { adsToggle = value ? 1 : 0; PlayerPrefs.SetInt("gs_adstoggle", adsToggle); }
        }

        /// <summary>FPS counter in the corner of the HUD.</summary>
        public static bool ShowFps
        {
            get { if (showFps < 0) showFps = PlayerPrefs.GetInt("gs_showfps", 0); return showFps == 1; }
            set { showFps = value ? 1 : 0; PlayerPrefs.SetInt("gs_showfps", showFps); }
        }

        /// <summary>Graphics presets shown in the menu, mapped to the Quality Settings levels (Low, Medium, High, Ultra).</summary>
        public static readonly int[] QualityLevels = { 1, 2, 3, 5 };
        /// <summary>Index into <see cref="QualityLevels"/>. Default "Alto": shadows up to 40 m, light enough for weaker PCs.</summary>
        public static int Graphics
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt("gs_gfx", 2), 0, QualityLevels.Length - 1);
            set { PlayerPrefs.SetInt("gs_gfx", value); ApplyGraphics(); }
        }
        /// <summary>Applies the graphics preset. VSync stays off: the frame cap is Application.targetFrameRate.</summary>
        public static void ApplyGraphics()
        {
            QualitySettings.SetQualityLevel(QualityLevels[Graphics], true);
            QualitySettings.vSyncCount = 0;
        }
        public static int Port { get => PlayerPrefs.GetInt("gs_port", 7777); set => PlayerPrefs.SetInt("gs_port", value); }
        public static int Primary { get => PlayerPrefs.GetInt("gs_pri", WeaponDB.AR7); set => PlayerPrefs.SetInt("gs_pri", value); }
        public static int Secondary { get => PlayerPrefs.GetInt("gs_sec", WeaponDB.P9); set => PlayerPrefs.SetInt("gs_sec", value); }
        public static int Melee { get => PlayerPrefs.GetInt("gs_mel", WeaponDB.Katana); set => PlayerPrefs.SetInt("gs_mel", value); }
        /// <summary>0 = português (Brasil), 1 = English (US).</summary>
        public static int Language
        {
            get
            {
                if (LanguageOverride >= 0) return LanguageOverride;
                if (lang < 0) lang = PlayerPrefs.GetInt("gs_lang", 0);
                return lang;
            }
            set { if (LanguageOverride >= 0) LanguageOverride = value; else { lang = value; PlayerPrefs.SetInt("gs_lang", value); } }
        }
        /// <summary>Autotests: language that is never saved to PlayerPrefs (-1 = off).</summary>
        public static int LanguageOverride = -1;

        /// <summary>Temporary name (autotests) that is never saved to PlayerPrefs.</summary>
        public static string NameOverride;

        public static string PlayerName
        {
            get
            {
                if (!string.IsNullOrEmpty(NameOverride)) return NameOverride;
                if (!PlayerPrefs.HasKey("gs_name")) PlayerPrefs.SetString("gs_name", "Jogador" + Random.Range(100, 999));
                return PlayerPrefs.GetString("gs_name");
            }
            set => PlayerPrefs.SetString("gs_name", value);
        }

        static float vfovFor = -1f, vfov;
        public static float VerticalFov()
        {
            float cs = FovCS;
            if (cs != vfovFor) { vfovFor = cs; vfov = 2f * Mathf.Atan(Mathf.Tan(cs * Mathf.Deg2Rad * 0.5f) * 0.75f) * Mathf.Rad2Deg; }
            return vfov;
        }
    }

    public static class Prim
    {
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();

        public static Mesh Mesh(PrimitiveType t)
        {
            if (!meshes.TryGetValue(t, out var m) || m == null)
            {
                var go = GameObject.CreatePrimitive(t);
                m = go.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(go);
                meshes[t] = m;
            }
            return m;
        }

        /// <summary>Collider-free render part.</summary>
        public static GameObject Part(Transform parent, PrimitiveType t, Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default, string name = null)
        {
            var go = new GameObject(name ?? t.ToString());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = Mesh(t);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            return go;
        }
    }

    public static class MatCache
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        static Material Make(Material src, string fallbackShader)
        {
            if (src != null) return new Material(src);
            var sh = Shader.Find(fallbackShader);
            return new Material(sh != null ? sh : Shader.Find("Standard"));
        }

        public static Material Flat(Color c, float smooth = 0.25f, float metal = 0f)
        {
            string k = "F" + ColorUtility.ToHtmlStringRGBA(c) + smooth.ToString("0.00") + metal.ToString("0.00");
            if (cache.TryGetValue(k, out var m) && m) return m;
            var r = GSResources.I;
            m = Make(r ? r.flatMaterial : null, "Standard");
            m.color = c;
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            cache[k] = m;
            return m;
        }

        public static Material Unlit(Color c)
        {
            string k = "U" + ColorUtility.ToHtmlStringRGBA(c);
            if (cache.TryGetValue(k, out var m) && m) return m;
            var r = GSResources.I;
            m = Make(r ? r.unlitMaterial : null, "Unlit/Color");
            m.color = c;
            cache[k] = m;
            return m;
        }

        public static Material Additive(Color c)
        {
            string k = "A" + ColorUtility.ToHtmlStringRGBA(c);
            if (cache.TryGetValue(k, out var m) && m) return m;
            var r = GSResources.I;
            m = Make(r ? r.additiveMaterial : null, "Legacy Shaders/Particles/Additive");
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", c);
            cache[k] = m;
            return m;
        }

        public static Material ParticleAlpha()
        {
            const string k = "PA";
            if (cache.TryGetValue(k, out var m) && m) return m;
            var r = GSResources.I;
            m = Make(r ? r.alphaParticleMaterial : null, "Legacy Shaders/Particles/Alpha Blended");
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            cache[k] = m;
            return m;
        }

        public static Material Line()
        {
            const string k = "L";
            if (cache.TryGetValue(k, out var m) && m) return m;
            var r = GSResources.I;
            m = Make(r ? r.lineMaterial : null, "Sprites/Default");
            cache[k] = m;
            return m;
        }
    }

    public static class Str
    {
        public static FixedString32Bytes Fixed32(string s)
        {
            if (string.IsNullOrEmpty(s)) s = "Jogador";
            if (s.Length > 20) s = s.Substring(0, 20);
            while (s.Length > 0)
            {
                if (System.Text.Encoding.UTF8.GetByteCount(s) <= 29) return new FixedString32Bytes(s);
                s = s.Substring(0, s.Length - 1);
            }
            return new FixedString32Bytes("Jogador");
        }

        public static string Time(float seconds)
        {
            int s = Mathf.CeilToInt(Mathf.Max(0f, seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }
    }
}

namespace GrappleStrike
{
    /// <summary>Sorts physics hits nearest first (for the NonAlloc casts, which return them unordered).</summary>
    public sealed class HitByDistance : System.Collections.Generic.IComparer<UnityEngine.RaycastHit>
    {
        public static readonly HitByDistance I = new HitByDistance();
        public int Compare(UnityEngine.RaycastHit a, UnityEngine.RaycastHit b) => a.distance.CompareTo(b.distance);
    }
}
