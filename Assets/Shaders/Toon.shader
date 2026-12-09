// Objects, characters and weapons, lit with Unity's Standard model (ToonCore.cginc). Same property names as Standard
// (_Color, _MainTex, _Glossiness, _Metallic, _EmissionColor) so any material can switch to it, plus the weapon
// skin patterns, drawn in object space so they stick to the model while it moves.
Shader "GrappleStrike/Toon"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Albedo", 2D) = "white" {}
        _Glossiness ("Smoothness", Range(0,1)) = 0.3
        _Metallic ("Metallic", Range(0,1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,0)
        // skins
        _SkinPattern ("Skin pattern (0 none 1 camo 2 digital 3 tiger 4 carbon 5 halftone 6 damascus 7 cracks 8 grid 9 fade 10 blossom 11 waves 12 liquid 13 spirals 14 blocks 15 stained glass)", Float) = 0
        _SkinA ("Skin color A", Color) = (1,1,1,1)
        _SkinB ("Skin color B", Color) = (0,0,0,1)
        _SkinC ("Skin color C", Color) = (0.5,0.5,0.5,1)
        [HDR] _SkinGlow ("Skin glow (lines)", Color) = (0,0,0,0)
        _SkinScale ("Skin scale (repeats per meter)", Float) = 12
        // pictures (16 projected on the side of the whole weapon, 17 laid with the mesh UVs)
        _SkinTex ("Skin picture", 2D) = "black" {}
        _SkinRect ("Picture placement (u = z*x + y, v = y*z + w)", Vector) = (1,0,1,0)
        _SkinRow0 ("Part to weapon row 0", Vector) = (1,0,0,0)
        _SkinRow1 ("Part to weapon row 1", Vector) = (0,1,0,0)
        _SkinRow2 ("Part to weapon row 2", Vector) = (0,0,1,0)
        _SkinGlowAt ("Picture brightness that starts to shine", Float) = 2
        // team uniforms (patterns 20..24, drawn from the bind pose the character mesh carries in uv1/uv2)
        _Number ("Jersey number (0 = none)", Float) = 0
        _UniShorts ("Uniform shorts", Color) = (0,0,0,1)
        _UniSocks ("Uniform socks", Color) = (1,1,1,1)
        _UniPad ("Uniform knee pads", Color) = (0.1,0.1,0.1,1)
        _UniSkin ("Uniform bare skin", Color) = (0.6,0.45,0.35,1)
        _UniHair ("Uniform hair", Color) = (0.05,0.04,0.04,1)
        _UniEdge ("Uniform number outline", Color) = (0,0,0,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Toon fullforwardshadows vertex:vert
        #pragma target 3.5
        #include "ToonCore.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        half _Glossiness, _Metallic;
        fixed4 _EmissionColor;
        float _SkinPattern, _SkinScale;
        fixed4 _SkinA, _SkinB, _SkinC;
        half4 _SkinGlow;
        sampler2D _SkinTex;
        float4 _SkinRect, _SkinRow0, _SkinRow1, _SkinRow2;
        float _SkinGlowAt;
        float _Number;
        fixed4 _UniShorts, _UniSocks, _UniPad, _UniSkin, _UniHair, _UniEdge;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
            float3 objPos;
            float3 objNormal;
            float3 bindPos;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // object space scaled to meters, so the pattern size does not depend on how the part was scaled
            float3 s = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
            o.objPos = v.vertex.xyz * s;
            o.objNormal = v.normal;
            // characters: the rest-pose position in meters (x side, y front(-)/back(+), z up), baked by Uniforms.cs
            o.bindPos = float3(v.texcoord1.x, v.texcoord2.x, v.texcoord1.y);
            // weapon pictures: the vertex in the weapon's own space (the same for every part of the gun)
            if (_SkinPattern > 15.5 && _SkinPattern < 19.5)
            {
                float4 vp = float4(v.vertex.xyz, 1.0);
                o.bindPos = float3(dot(_SkinRow0, vp), dot(_SkinRow1, vp), dot(_SkinRow2, vp));
            }
        }

        // ---- team uniforms (volleyball kit): block digits, then one function per body material
        half SegBox(float2 p, float2 mn, float2 mx, float grow)
        {
            float2 d = max(mn - grow - p, p - mx - grow);
            return step(max(d.x, d.y), 0.0);
        }

        // 7-segment block digit in a unit cell (x right, y up); grow > 0 gives the outline
        half Digit(float2 p, int d, float grow)
        {
            if (p.x < -0.4 || p.x > 1.4 || p.y < -0.4 || p.y > 1.4) return 0;
            int bits = d == 0 ? 0x3F : d == 1 ? 0x06 : d == 2 ? 0x5B : d == 3 ? 0x4F : d == 4 ? 0x66
                     : d == 5 ? 0x6D : d == 6 ? 0x7D : d == 7 ? 0x07 : d == 8 ? 0x7F : 0x6F;
            const float t = 0.22;
            if (d == 1) return SegBox(p, float2(0.39, 0), float2(0.61, 1), grow); // a centered bar reads better than 7-seg
            half m = 0;
            if (bits & 1)  m = max(m, SegBox(p, float2(0, 1 - t), float2(1, 1), grow));
            if (bits & 2)  m = max(m, SegBox(p, float2(1 - t, 0.5), float2(1, 1), grow));
            if (bits & 4)  m = max(m, SegBox(p, float2(1 - t, 0), float2(1, 0.5), grow));
            if (bits & 8)  m = max(m, SegBox(p, float2(0, 0), float2(1, t), grow));
            if (bits & 16) m = max(m, SegBox(p, float2(0, 0), float2(t, 0.5), grow));
            if (bits & 32) m = max(m, SegBox(p, float2(0, 0.5), float2(t, 1), grow));
            if (bits & 64) m = max(m, SegBox(p, float2(0, 0.5 - t * 0.5), float2(1, 0.5 + t * 0.5), grow));
            return m;
        }

        // number centered at (0, cz) in (u, z) jersey space; 1 = fill, 0.5 = outline, 0 = none
        half JerseyNumber(float u, float z, float cz, float h, int n)
        {
            if (n <= 0) return 0;
            float w = h * 0.56, gap = h * 0.16;
            int tens = n / 10, ones = n - tens * 10;
            float total = tens > 0 ? 2.0 * w + gap : w;
            float x0 = -total * 0.5;
            float2 p = float2(u - x0, z - (cz - h * 0.5)) / float2(w, h);
            half fill = 0, edge = 0;
            if (tens > 0)
            {
                fill = Digit(p, tens, 0); edge = Digit(p, tens, 0.09);
                float2 q = p - float2((w + gap) / w, 0);
                fill = max(fill, Digit(q, ones, 0)); edge = max(edge, Digit(q, ones, 0.09));
            }
            else { fill = Digit(p, ones, 0); edge = Digit(p, ones, 0.09); }
            return fill > 0.5 ? 1.0 : edge > 0.5 ? 0.5 : 0.0;
        }

        // torso of the jersey: plain color with the number on the back (big) and the chest (small)
        half3 JerseyBody(float3 b)
        {
            float ax = abs(b.x);
            int n = (int)round(_Number);
            half num = 0;
            if (b.y > 0.02 && ax < 0.26) num = JerseyNumber(b.x, b.z, 0.86, 0.25, n);         // back, read from behind
            else if (b.y < -0.02 && ax < 0.16) num = JerseyNumber(-b.x, b.z, 0.97, 0.11, n); // chest, read from the front
            if (num > 0.75) return _SkinC.rgb;
            if (num > 0.25) return _UniEdge.rgb;
            return _SkinA.rgb;
        }

        // from the waist down: shorts with a trim hem and side stripe, knee pads, a bit of leg, socks with a stripe
        half3 Legs(float3 b)
        {
            if (b.z > 0.5) return (b.z < 0.53 || abs(b.x) > 0.29) ? _SkinB.rgb : _UniShorts.rgb;
            if (b.z > 0.39) return _UniPad.rgb;
            if (b.z > 0.33) return _UniSkin.rgb;
            if (b.z > 0.27 && b.z < 0.3) return _SkinB.rgb;
            return _UniSocks.rgb;
        }

        half3 Uniform(int p, float3 b, half3 baseCol)
        {
            float ax = abs(b.x);
            if (p == 20)
            {
                // jersey (torso and sleeves): short sleeves with trim cuffs, collar, side stripes, numbers back and front
                if (ax > 0.47) return _UniSkin.rgb;
                if (ax > 0.43) return _SkinB.rgb;
                if (b.z > 1.07 || b.z < 0.64) return _SkinB.rgb;
                if (ax > 0.25 && ax < 0.3 && b.z < 1.02) return _SkinB.rgb;
                return JerseyBody(b);
            }
            if (p == 21)
            {
                // pants: above the waist it hides under the jersey, then shorts with trim, bare legs below
                if (b.z > 0.64) return JerseyBody(b); // the vest and straps over the torso become jersey (numbers included)
                return Legs(b);
            }
            if (p == 22) return Legs(b); // thigh and shin pieces
            if (p == 23)
            {
                // bare skin, with white court shoes on the feet
                if (b.z < 0.035) return half3(0.12, 0.12, 0.13);
                if (b.z < 0.06) return _SkinB.rgb;
                if (b.z < 0.12) return half3(0.95, 0.95, 0.95);
                return _UniSkin.rgb;
            }
            if (p == 24)
            {
                // helmet -> hair with a headband in the trim color
                return b.z < 1.44 ? _SkinB.rgb : _UniHair.rgb;
            }
            return baseCol;
        }

        // A -> B -> C -> A along t (one color per unit), with short blends so the bands read like a poster.
        half3 Cycle3(float t)
        {
            float k = frac(t / 3.0) * 3.0;
            float s = smoothstep(0.42, 0.58, frac(k));
            if (k < 1.0) return lerp(_SkinA.rgb, _SkinB.rgb, s);
            if (k < 2.0) return lerp(_SkinB.rgb, _SkinC.rgb, s);
            return lerp(_SkinC.rgb, _SkinA.rgb, s);
        }

        // Skin pattern: returns the albedo and adds glow for the patterns that shine.
        // Picture skins: 16 projected from the side in weapon space (top and bottom faces a little darker), 17 by the mesh UVs.
        half3 Picture(int p, float3 rp, float3 on, float2 meshUv, out half3 glow)
        {
            float2 uv;
            half side = 1.0;
            if (p == 16)
            {
                uv = float2(rp.z * _SkinRect.x + _SkinRect.y, rp.y * _SkinRect.z + _SkinRect.w);
                float3 rn = normalize(float3(dot(_SkinRow0.xyz, on), dot(_SkinRow1.xyz, on), dot(_SkinRow2.xyz, on)));
                side = lerp(0.62, 1.0, smoothstep(0.2, 0.65, abs(rn.x)));
            }
            else uv = meshUv;
            half3 c = tex2D(_SkinTex, saturate(uv)).rgb;
            half bright = max(c.r, max(c.g, c.b));
            glow = c * smoothstep(_SkinGlowAt, _SkinGlowAt + 0.12, bright) * _SkinGlow.rgb;
            return c * side;
        }

        half3 Skin(int p, float3 op, float3 on, half3 baseCol, out half3 glow)
        {
            glow = 0;
            float axis;
            float2 uv = GSPlanar(op * _SkinScale, on, axis);
            if (p == 1)
            {
                // woodland camo: three blob layers
                float n1 = GSFbm(uv * 0.55), n2 = GSFbm(uv * 0.55 + 13.7);
                half3 c = _SkinA.rgb;
                c = lerp(c, _SkinB.rgb, step(0.52, n1));
                c = lerp(c, _SkinC.rgb, step(0.58, n2));
                return c;
            }
            if (p == 2)
            {
                // digital camo: the same idea on a pixel grid
                float2 q = floor(uv * 2.0) / 2.0;
                float n1 = GSFbm(q * 0.5), n2 = GSFbm(q * 0.5 + 9.1);
                half3 c = _SkinA.rgb;
                c = lerp(c, _SkinB.rgb, step(0.5, n1));
                c = lerp(c, _SkinC.rgb, step(0.6, n2));
                return c;
            }
            if (p == 3)
            {
                // tiger stripes: wavy bands
                float w = uv.x * 0.8 + GSFbm(uv * float2(0.3, 1.2)) * 2.2;
                float band = abs(frac(w) - 0.5);
                half3 c = lerp(_SkinB.rgb, _SkinA.rgb, smoothstep(0.12, 0.16, band));
                return c;
            }
            if (p == 4)
            {
                // carbon fiber weave
                float2 g = uv * 6.0;
                float2 f = frac(g);
                float checker = fmod(floor(g.x) + floor(g.y), 2.0);
                float t = checker > 0.5 ? f.x : f.y;
                half sh = 0.75 + 0.5 * sin(t * 3.14159);
                return lerp(_SkinA.rgb, _SkinB.rgb, checker * 0.35) * sh;
            }
            if (p == 5)
            {
                // comic halftone dots, bigger toward one end of the weapon
                float2 g = uv * 3.0;
                float2 f = frac(g) - 0.5;
                float r = lerp(0.12, 0.48, saturate(op.z * 2.0 + 0.5));
                half spot = 1.0 - smoothstep(r - 0.04, r + 0.04, length(f));
                return lerp(_SkinA.rgb, _SkinB.rgb, spot);
            }
            if (p == 6)
            {
                // damascus steel: flowing folded layers
                float w = uv.y * 1.5 + GSFbm(uv * 0.7) * 3.0 + sin(uv.x * 1.3) * 0.6;
                float l = abs(frac(w) - 0.5) * 2.0;
                return lerp(_SkinB.rgb, _SkinA.rgb, smoothstep(0.25, 0.75, l));
            }
            if (p == 7)
            {
                // ember cracks: dark body with glowing veins
                float2 b = uv * 1.2;
                float2 i = floor(b), f = frac(b);
                float d1 = 8, d2 = 8;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = float2(GSHash21(i + g), GSHash21(i + g + 31.0));
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                }
                half vein = 1.0 - smoothstep(0.02, 0.07, d2 - d1);
                glow = _SkinGlow.rgb * vein;
                return lerp(_SkinA.rgb, _SkinB.rgb, vein);
            }
            if (p == 8)
            {
                // neon grid: dark plates with thin glowing lines
                float2 f = frac(uv * 1.5) - 0.5;
                half ln = max(GSLine(f.x, 0.025), GSLine(f.y, 0.025));
                glow = _SkinGlow.rgb * ln;
                return lerp(_SkinA.rgb, _SkinB.rgb, ln);
            }
            if (p == 9)
            {
                // two-tone fade along the weapon, with a hard comic-style split
                float t = saturate(op.z * 2.2 + 0.5 + (GSValueNoise(uv * 2.0) - 0.5) * 0.1);
                half3 c = lerp(_SkinA.rgb, _SkinB.rgb, smoothstep(0.45, 0.55, t));
                return lerp(c, _SkinC.rgb, smoothstep(0.82, 0.86, t));
            }
            if (p == 10)
            {
                // blossom: scattered five-petal flowers on a base color
                float2 g = uv * 1.6;
                float2 i = floor(g), f = frac(g) - 0.5;
                float2 o = (float2(GSHash21(i), GSHash21(i + 7.0)) - 0.5) * 0.5;
                float2 q = f - o;
                float ang = atan2(q.y, q.x);
                float r = 0.18 + 0.07 * cos(ang * 5.0);
                half petal = (1.0 - smoothstep(r - 0.02, r + 0.02, length(q))) * step(0.35, GSHash21(i + 3.0));
                half center = 1.0 - smoothstep(0.03, 0.05, length(q));
                half3 c = lerp(_SkinA.rgb, _SkinB.rgb, petal);
                return lerp(c, _SkinC.rgb, center * petal);
            }
            if (p == 11)
            {
                // ocean waves: stacked curly bands
                float w = uv.y * 1.2 + sin(uv.x * 2.0) * 0.25 + GSFbm(uv * 0.8) * 0.5;
                float band = frac(w);
                half3 c = lerp(_SkinA.rgb, _SkinB.rgb, step(0.5, band));
                return lerp(c, _SkinC.rgb, GSLine(band - 0.5, 0.04) + GSLine(band, 0.04));
            }
            if (p == 12)
            {
                // psychedelic liquid: domain-warped noise cycling A -> B -> C in poster-like bands
                float2 q = uv * 0.45;
                float w = GSFbm(q + float2(GSFbm(q * 1.3 + 4.1), GSFbm(q * 1.3 + 9.7)) * 2.2);
                float t = w * 7.0 + op.z * 1.5;
                return Cycle3(t) * (1.0 - 0.75 * GSLine(frac(t) - 0.5, 0.035));
            }
            if (p == 13)
            {
                // hypnotic spirals: tiled swirls whose arms cycle A -> B -> C
                float2 g = uv * 0.3;
                float2 i = floor(g), f = frac(g) - 0.5;
                float r = length(f);
                float ang = atan2(f.y, f.x) / 6.28318;
                float dir = GSHash21(i) > 0.5 ? 1.0 : -1.0;
                float t = (ang * 3.0 * dir + r * 9.0 + GSHash21(i + 5.0) * 3.0);
                return Cycle3(t);
            }
            if (p == 14)
            {
                // modern art blocks: white plates, a few primary colors, thick black lines
                float2 g = uv * 0.55;
                float2 i = floor(g), f = frac(g);
                float sx = 0.25 + GSHash21(i + 1.3) * 0.5, sy = 0.25 + GSHash21(i + 7.9) * 0.5;
                float2 cell = i * 2.0 + float2(step(sx, f.x), step(sy, f.y));
                float h = GSHash21(cell + 17.0);
                half3 c = h < 0.55 ? _SkinA.rgb : h < 0.7 ? _SkinB.rgb : h < 0.85 ? _SkinC.rgb : half3(0.98, 0.82, 0.12);
                half ln = max(max(GSLine(f.x - sx, 0.045), GSLine(f.y - sy, 0.045)),
                              max(GSLine(f.x, 0.06) + GSLine(f.x - 1.0, 0.06), GSLine(f.y, 0.06) + GSLine(f.y - 1.0, 0.06)));
                return lerp(c, half3(0.03, 0.03, 0.035), saturate(ln));
            }
            if (p == 15)
            {
                // stained glass: cells of color with dark lead lines, faintly lit from inside
                float2 b = uv * 0.9;
                float2 i = floor(b), f = frac(b);
                float d1 = 8, d2 = 8;
                float2 id = 0;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = float2(GSHash21(i + g), GSHash21(i + g + 31.0));
                    float d = length(g + o - f);
                    if (d < d1) { d2 = d1; d1 = d; id = i + g; } else if (d < d2) d2 = d;
                }
                half3 c = Cycle3(floor(GSHash21(id + 3.3) * 6.0) * 0.5 + 0.25);
                half lead = 1.0 - smoothstep(0.03, 0.08, d2 - d1);
                glow = _SkinGlow.rgb * c * (1.0 - lead);
                return lerp(c, half3(0.04, 0.04, 0.05), lead);
            }
            return baseCol;
        }

        void surf (Input IN, inout SurfaceOutputToon o)
        {
            half3 base = tex2D(_MainTex, IN.uv_MainTex).rgb * _Color.rgb;
            half3 glow;
            int p = (int)round(_SkinPattern);
            half3 col;
            glow = 0;
            if (p >= 20) col = Uniform(p, IN.bindPos, base);
            else if (p == 16 || p == 17) col = Picture(p, IN.bindPos, normalize(IN.objNormal), IN.uv_MainTex, glow);
            else if (p > 0) col = Skin(p, IN.objPos, normalize(IN.objNormal), base, glow);
            else col = base;
            o.Albedo = col;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Emission = _EmissionColor.rgb + glow;
            o.Occlusion = 1;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
