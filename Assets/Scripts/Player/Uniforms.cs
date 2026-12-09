using System.Collections.Generic;
using UnityEngine;

namespace GrappleStrike
{
    /// <summary>
    /// Team uniforms in the style of a volleyball kit: CORVOS play in black with orange trim, GATOS in red with white
    /// trim (two very different silhouettes, not just two hues). Every player wears a number on the back and chest.
    /// The CC0 soldier is one skinned mesh with six materials; a copy of it carries the rest-pose position of each
    /// vertex in uv1/uv2, so the Toon shader (patterns 20..24) can paint shorts, sleeves, socks and numbers that stay
    /// in place while the body animates.
    /// </summary>
    public static class Uniforms
    {
        public struct Kit
        {
            public Color jersey, trim, number, edge, shorts, socks, pad, hair;
        }

        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly Kit Corvos = new Kit
        {
            jersey = C(0.06f, 0.06f, 0.07f), trim = C(1f, 0.5f, 0.06f), number = C(0.97f, 0.97f, 0.97f), edge = C(1f, 0.5f, 0.06f),
            shorts = C(0.06f, 0.06f, 0.07f), socks = C(0.95f, 0.95f, 0.95f), pad = C(0.09f, 0.09f, 0.1f), hair = C(0.04f, 0.035f, 0.035f),
        };

        public static readonly Kit Gatos = new Kit
        {
            jersey = C(0.8f, 0.07f, 0.1f), trim = C(0.97f, 0.97f, 0.97f), number = C(0.97f, 0.97f, 0.97f), edge = C(0.25f, 0.02f, 0.04f),
            shorts = C(0.8f, 0.07f, 0.1f), socks = C(0.8f, 0.07f, 0.1f), pad = C(0.1f, 0.1f, 0.11f), hair = C(0.16f, 0.09f, 0.05f),
        };

        public static Kit For(int team) => team == 1 ? Gatos : Corvos;

        /// <summary>A jersey number (1..24) from the player's name, the same on every computer.</summary>
        public static int NumberFor(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            unchecked
            {
                uint h = 2166136261;
                foreach (char ch in name) h = (h ^ ch) * 16777619;
                return (int)(h % 24u) + 1;
            }
        }

        static readonly Dictionary<Mesh, Mesh> baked = new Dictionary<Mesh, Mesh>();
        static readonly Dictionary<(int, int, Color), Material> mats = new Dictionary<(int, int, Color), Material>();
        static readonly int IdPattern = Shader.PropertyToID("_SkinPattern"), IdA = Shader.PropertyToID("_SkinA"), IdB = Shader.PropertyToID("_SkinB"),
            IdC = Shader.PropertyToID("_SkinC"), IdShorts = Shader.PropertyToID("_UniShorts"), IdSocks = Shader.PropertyToID("_UniSocks"),
            IdPad = Shader.PropertyToID("_UniPad"), IdSkin = Shader.PropertyToID("_UniSkin"), IdHair = Shader.PropertyToID("_UniHair"),
            IdEdge = Shader.PropertyToID("_UniEdge"), IdNumber = Shader.PropertyToID("_Number"), IdGloss = Shader.PropertyToID("_Glossiness"),
            IdMetal = Shader.PropertyToID("_Metallic");

        /// <summary>The mesh copy with the rest pose in uv1 (x, z) and uv2 (y, 0), in meters. Null if the mesh cannot be read.</summary>
        static Mesh Baked(SkinnedMeshRenderer smr, Transform root)
        {
            var src = smr.sharedMesh;
            if (src == null) return null;
            if (baked.TryGetValue(src, out var m)) return m;
            m = null;
            if (src.isReadable)
            {
                float k = (root.worldToLocalMatrix * smr.transform.localToWorldMatrix).lossyScale.x;
                m = Object.Instantiate(src);
                m.name = src.name + " (uniform)";
                var v = src.vertices;
                var a = new List<Vector2>(v.Length);
                var b = new List<Vector2>(v.Length);
                for (int i = 0; i < v.Length; i++)
                {
                    a.Add(new Vector2(v[i].x * k, v[i].z * k));
                    b.Add(new Vector2(v[i].y * k, 0f));
                }
                m.SetUVs(1, a);
                m.SetUVs(2, b);
                m.UploadMeshData(true);
            }
            baked[src] = m;
            return m;
        }

        static int PatternFor(string matName)
        {
            if (matName.StartsWith("Main")) return 20;
            if (matName.StartsWith("Black")) return 21;
            if (matName.StartsWith("Grey") || matName.StartsWith("DarkGreen")) return 22;
            if (matName.StartsWith("Skin")) return 23;
            if (matName.StartsWith("Helmet")) return 24;
            return 0;
        }

        static Material Mat(int team, int pattern, Color skin)
        {
            var key = (team, pattern, skin);
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            var kit = For(team);
            m = new Material(Toonify.Shader) { name = "Uniform" + team + "_" + pattern };
            m.color = pattern == 23 ? skin : kit.jersey;
            m.SetFloat(IdPattern, pattern);
            m.SetColor(IdA, kit.jersey);
            m.SetColor(IdB, kit.trim);
            m.SetColor(IdC, kit.number);
            m.SetColor(IdEdge, kit.edge);
            m.SetColor(IdShorts, kit.shorts);
            m.SetColor(IdSocks, kit.socks);
            m.SetColor(IdPad, kit.pad);
            m.SetColor(IdSkin, skin);
            m.SetColor(IdHair, kit.hair);
            m.SetFloat(IdGloss, pattern == 24 ? 0.45f : 0.28f);
            m.SetFloat(IdMetal, 0f);
            mats[key] = m;
            return m;
        }

        /// <summary>Puts the team's kit on a character instance (the root of the instantiated prefab). False when the
        /// model is not the expected one; the caller then falls back to plain team colors.</summary>
        public static bool Dress(GameObject go, int team, int number)
        {
            if (go == null || Toonify.Shader == null) return false;
            bool any = false;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = Baked(smr, go.transform);
                if (mesh == null) continue;
                var cur = smr.sharedMaterials;
                // the skin color of this model (the original "Skin" material), for bare arms and legs
                Color skin = C(0.55f, 0.4f, 0.3f);
                foreach (var m in cur) if (m != null && m.name.StartsWith("Skin")) { skin = m.color; break; }
                if (skin.maxColorComponent < 0.2f) skin = C(0.36f, 0.24f, 0.17f); // very dark source tint: a readable deep skin tone
                bool changed = false;
                for (int i = 0; i < cur.Length; i++)
                {
                    if (cur[i] == null) continue;
                    int p = PatternFor(cur[i].name);
                    if (p == 0) continue;
                    cur[i] = Mat(team, p, skin);
                    changed = true;
                }
                if (!changed) continue;
                if (smr.sharedMesh != mesh) smr.sharedMesh = mesh;
                smr.sharedMaterials = cur;
                SetNumber(smr, number);
                any = true;
            }
            return any;
        }

        static MaterialPropertyBlock mpb;

        public static void SetNumber(GameObject go, int number)
        {
            if (go == null) return;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) SetNumber(smr, number);
        }

        /// <summary>Skin tones, one per player (picked from the number), so a team does not look like clones.</summary>
        static readonly Color[] SkinTones =
        {
            C(0.93f, 0.76f, 0.62f), C(0.8f, 0.6f, 0.45f), C(0.6f, 0.42f, 0.29f), C(0.38f, 0.25f, 0.17f),
        };

        static void SetNumber(Renderer r, int number)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetFloat(IdNumber, number);
            mpb.SetColor(IdSkin, SkinTones[(number * 7 + 1) % SkinTones.Length]);
            r.SetPropertyBlock(mpb);
        }
    }
}
