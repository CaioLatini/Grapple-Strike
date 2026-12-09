using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Switches imported models (CC0 weapons and characters, which come with Standard materials) to the GrappleStrike/Toon
    /// shader, keeping their colors and textures. Converted materials are cached per source material.
    /// </summary>
    public static class Toonify
    {
        static Shader toon;
        static readonly Dictionary<Material, Material> cache = new Dictionary<Material, Material>();

        public static Shader Shader
        {
            get
            {
                if (toon == null) toon = Shader.Find("GrappleStrike/Toon");
                return toon;
            }
        }

        /// <summary>Opaque lit materials only: glass, particles, additive sights and the red dot are left alone.</summary>
        public static bool Convertible(Material m)
        {
            if (m == null || m.shader == null) return false;
            string n = m.shader.name;
            if (n == "GrappleStrike/Toon") return false;
            bool lit = n == "Standard" || n == "Standard (Specular setup)" || n.StartsWith("Legacy Shaders/Diffuse") || n.StartsWith("Legacy Shaders/Specular") || n.StartsWith("Mobile/Diffuse");
            return lit && m.renderQueue < 2450;
        }

        public static Material Convert(Material src)
        {
            if (!Convertible(src) || Shader == null) return src;
            if (cache.TryGetValue(src, out var m) && m != null) return m;
            m = new Material(Shader) { name = src.name + " (toon)" };
            if (src.HasProperty("_Color")) m.color = src.color;
            if (src.HasProperty("_MainTex") && src.mainTexture != null)
            {
                m.mainTexture = src.mainTexture;
                m.mainTextureScale = src.mainTextureScale;
                m.mainTextureOffset = src.mainTextureOffset;
            }
            if (src.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", src.GetFloat("_Glossiness"));
            if (src.HasProperty("_Metallic")) m.SetFloat("_Metallic", src.GetFloat("_Metallic"));
            if (src.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION")) m.SetColor("_EmissionColor", src.GetColor("_EmissionColor"));
            cache[src] = m;
            return m;
        }

        /// <summary>Converts every renderer under root.</summary>
        public static void Apply(GameObject root)
        {
            if (root == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var c = Convert(mats[i]);
                    if (c != mats[i]) { mats[i] = c; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
