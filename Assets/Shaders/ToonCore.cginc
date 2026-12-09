// GrappleStrike surface core: the procedural surface patterns used by the maps and weapon skins, lit with Unity's
// Standard (physically based) model. (The file keeps its old "Toon" name so no material or shader has to change.)
#ifndef GS_TOON_CORE_INCLUDED
#define GS_TOON_CORE_INCLUDED

#include "UnityPBSLighting.cginc"

struct SurfaceOutputToon
{
    fixed3 Albedo;
    fixed3 Normal;
    half3 Emission;
    half Metallic;
    half Smoothness;
    fixed Alpha;
    half Occlusion;
};

// ---------------------------------------------------------------- noise helpers

float GSHash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float GSValueNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    float a = GSHash21(i), b = GSHash21(i + float2(1, 0)), c = GSHash21(i + float2(0, 1)), d = GSHash21(i + float2(1, 1));
    float2 u = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
}

float GSFbm(float2 p)
{
    return GSValueNoise(p) * 0.6 + GSValueNoise(p * 2.13 + 7.1) * 0.28 + GSValueNoise(p * 4.37 + 3.3) * 0.12;
}

// Anti-aliased line: 1 on the line, 0 elsewhere. d = distance to the line in pattern units, w = half width.
float GSLine(float d, float w)
{
    float aa = max(fwidth(d), 1e-4);
    return 1.0 - smoothstep(w - aa, w + aa, abs(d));
}

// The projection of a world position onto the plane facing its dominant axis (no blending: crisp pattern edges).
float2 GSPlanar(float3 p, float3 n, out float axis)
{
    float3 a = abs(n);
    if (a.y >= a.x && a.y >= a.z) { axis = 1; return p.xz; }
    if (a.x >= a.z) { axis = 0; return float2(p.z, p.y); }
    axis = 2; return float2(p.x, p.y);
}

// ---------------------------------------------------------------- surface patterns
// pattern: 0 plain, 1 brick, 2 planks, 3 tiles, 4 metal panels, 5 stucco, 6 corrugated, 7 cobble, 8 grate, 9 rock strata
// Returns a multiplier for the albedo (around 1) and writes how much "seam" ink there is.

half GSPattern(int pattern, float2 uv, float axis, out half seam)
{
    seam = 0;
    half m = 1;
    if (pattern == 1)
    {
        // bricks 0.25 x 0.5 (in pattern units), alternate rows offset; mortar is light, bricks vary
        float2 b = uv * float2(2.0, 4.0);
        float row = floor(b.y);
        b.x += fmod(abs(row), 2.0) * 0.5;
        float2 cell = floor(b), f = frac(b);
        float mortar = 1.0 - GSLine(f.y - 0.5, 0.45) * GSLine(f.x - 0.5, 0.47);
        m = lerp(0.86 + GSHash21(cell) * 0.24, 1.18, mortar);
        seam = mortar * 0.35;
    }
    else if (pattern == 2)
    {
        // planks along x, random lengths, darker seams and a little grain
        float2 b = uv * float2(0.6, 5.0);
        float row = floor(b.y);
        b.x += GSHash21(float2(row, 3.1)) * 3.0;
        float2 cell = floor(b), f = frac(b);
        float joint = 1.0 - GSLine(f.y - 0.5, 0.46) * GSLine(f.x - 0.5, 0.49);
        float grain = GSValueNoise(float2(uv.x * 2.0, uv.y * 40.0));
        m = (0.84 + GSHash21(cell) * 0.26) * (0.94 + grain * 0.1);
        m = lerp(m, 0.55, joint);
        seam = joint * 0.6;
    }
    else if (pattern == 3)
    {
        // square tiles with thin grout and a slight checker variation
        float2 b = uv * 3.0;
        float2 cell = floor(b), f = frac(b);
        float grout = 1.0 - GSLine(f.x - 0.5, 0.465) * GSLine(f.y - 0.5, 0.465);
        m = lerp(0.92 + GSHash21(cell) * 0.14, 0.7, grout);
        seam = grout * 0.4;
    }
    else if (pattern == 4)
    {
        // metal panels: big plates, seams and rivets near the corners
        float2 b = uv * float2(0.75, 0.75);
        float2 cell = floor(b), f = frac(b);
        float s = 1.0 - GSLine(f.x - 0.5, 0.488) * GSLine(f.y - 0.5, 0.488);
        float2 c = abs(f - 0.5);
        float rivet = 1.0 - smoothstep(0.012, 0.02, length(c - 0.445));
        m = 0.92 + GSHash21(cell) * 0.12 + rivet * 0.25;
        m = lerp(m, 0.6, s);
        seam = s * 0.7;
    }
    else if (pattern == 5)
    {
        // stucco / plaster: soft blotches
        float n = GSFbm(uv * 3.0);
        m = 0.9 + n * 0.2;
    }
    else if (pattern == 6)
    {
        // corrugated sheet: vertical ridges catch light in bands
        float r = sin(uv.x * 6.2831 * 4.0);
        m = 0.9 + 0.14 * smoothstep(-0.2, 0.6, r);
        if (axis == 1) m = 1;
    }
    else if (pattern == 7)
    {
        // cobble: irregular stones (cheap voronoi) with dark gaps
        float2 b = uv * 3.0;
        float2 i = floor(b), f = frac(b);
        float d1 = 8, d2 = 8; float2 id = 0;
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            float2 g = float2(x, y);
            float2 o = float2(GSHash21(i + g), GSHash21(i + g + 17.0)) * 0.8 + 0.1;
            float d = length(g + o - f);
            if (d < d1) { d2 = d1; d1 = d; id = i + g; }
            else if (d < d2) d2 = d;
        }
        float gap = 1.0 - smoothstep(0.04, 0.09, d2 - d1);
        m = lerp(0.85 + GSHash21(id) * 0.28, 0.5, gap);
        seam = gap * 0.6;
    }
    else if (pattern == 8)
    {
        // grate: square holes
        float2 f = frac(uv * 8.0);
        float hole = GSLine(f.x - 0.5, 0.3) * GSLine(f.y - 0.5, 0.3);
        m = lerp(1.05, 0.25, hole);
    }
    else if (pattern == 9)
    {
        // rock strata: wavy horizontal layers
        float y = uv.y * 2.0 + GSFbm(uv * float2(0.6, 0.6)) * 1.4;
        float band = frac(y);
        float edge = GSLine(band - 0.5, 0.47);
        m = 0.86 + GSHash21(float2(floor(y), 5.0)) * 0.24;
        m = lerp(m, 0.68, 1.0 - edge);
        seam = (1.0 - edge) * 0.3;
        if (axis == 1) { m = 0.9 + GSFbm(uv * 2.0) * 0.2; seam = 0; }
    }
    return m;
}

// Fine "printed paper" grain on every surface, so flat colors never look like plastic.
half GSGrain(float3 wp)
{
    return 0.965 + GSValueNoise(wp.xz * 3.1 + wp.y * 2.3) * 0.05 + GSValueNoise(wp.zy * 0.7 + wp.x) * 0.03;
}

// ---------------------------------------------------------------- lighting
// Unity's Standard model: smooth light falloff, soft shadows, real reflections of the map's sky.

inline SurfaceOutputStandard GSToStandard(SurfaceOutputToon s)
{
    SurfaceOutputStandard o;
    o.Albedo = s.Albedo;
    o.Normal = s.Normal;
    o.Emission = s.Emission;
    o.Metallic = s.Metallic;
    o.Smoothness = s.Smoothness;
    o.Occlusion = s.Occlusion;
    o.Alpha = s.Alpha;
    return o;
}

inline half4 LightingToon(SurfaceOutputToon s, half3 viewDir, UnityGI gi)
{
    return LightingStandard(GSToStandard(s), viewDir, gi);
}

inline void LightingToon_GI(SurfaceOutputToon s, UnityGIInput data, inout UnityGI gi)
{
    LightingStandard_GI(GSToStandard(s), data, gi);
}

#endif
