// Map surfaces: a procedural pattern per material (brick, planks, tiles, panels...) and light "worn" edges on boxes,
// lit with Unity's Standard model (ToonCore.cginc). The name is kept from the old prototype-grid shader so every map
// material switches over with no asset changes.
Shader "GrappleStrike/Triplanar"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _MainTex ("Unused (box UVs drive the worn edges)", 2D) = "white" {}
        _Scale ("Pattern scale (repeats per meter)", Float) = 0.25
        _GridStrength ("Pattern strength", Range(0,1)) = 0.35
        _Pattern ("Pattern (0 plain 1 brick 2 planks 3 tiles 4 panels 5 stucco 6 corrugated 7 cobble 8 grate 9 strata 10 water)", Float) = 0
        _EdgeWear ("Worn edges", Range(0,1)) = 0.5
        _Glossiness ("Smoothness", Range(0,1)) = 0.2
        _Metallic ("Metallic", Range(0,1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Toon fullforwardshadows
        #pragma target 3.0
        #pragma multi_compile_instancing
        #include "ToonCore.cginc"

        sampler2D _MainTex;
        fixed4 _Color;
        float _Scale, _GridStrength, _Pattern, _EdgeWear;
        half _Glossiness, _Metallic;
        fixed4 _EmissionColor;

        struct Input
        {
            float2 uv_MainTex;
            float3 worldPos;
            float3 worldNormal;
        };

        // Distance (m) from this pixel to the nearest edge of its face, for meshes whose faces span UV 0..1 (boxes).
        float FaceEdgeDistance(float2 uv, float3 wp)
        {
            float2 dx = ddx(uv), dy = ddy(uv);
            float3 px = ddx(wp), py = ddy(wp);
            float det = dx.x * dy.y - dy.x * dx.y;
            if (abs(det) < 1e-9) return 100;
            float3 wu = (px * dy.y - py * dx.y) / det;   // meters per unit of u
            float3 wv = (py * dx.x - px * dy.x) / det;   // meters per unit of v
            float2 e = min(uv, 1 - uv) * float2(length(wu), length(wv));
            return min(e.x, e.y);
        }

        void surf (Input IN, inout SurfaceOutputToon o)
        {
            float3 n = normalize(IN.worldNormal);
            float axis;
            float2 uv = GSPlanar(IN.worldPos, n, axis) * _Scale;
            half seam;
            half pat = GSPattern((int)round(_Pattern), uv, axis, seam);
            half3 col = _Color.rgb * lerp(1.0, pat, _GridStrength) * GSGrain(IN.worldPos);

            // worn edges: a light chamfer line along box edges, so walls read as solid blocks, not flat cards
            float e = FaceEdgeDistance(IN.uv_MainTex, IN.worldPos);
            half edge = (1.0 - smoothstep(0.035, 0.07, e)) * _EdgeWear;
            col = lerp(col, col * 1.35 + 0.05, edge);

            // water: mirrors the horizon (fog) color at grazing angles and carries drifting light streaks
            half3 streaks = 0;
            if (_Pattern > 9.5)
            {
                float3 V = normalize(_WorldSpaceCameraPos - IN.worldPos);
                col = lerp(col, unity_FogColor.rgb, pow(1.0 - saturate(dot(n, V)), 4.0) * 0.6);
                float2 w = IN.worldPos.xz * 0.16;
                float wave = GSValueNoise(w + _Time.y * float2(0.05, 0.03)) + GSValueNoise(w * 2.3 - _Time.y * float2(0.04, 0.06)) * 0.5;
                float near = saturate(1.0 - distance(IN.worldPos, _WorldSpaceCameraPos) / 140.0);
                streaks = GSLine(frac(wave * 2.5) - 0.5, 0.03) * near * near * (unity_FogColor.rgb * 0.5 + 0.15);
            }

            o.Albedo = saturate(col);
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness;
            o.Emission = _EmissionColor.rgb + streaks;
            o.Occlusion = 1.0 - seam * 0.5;
            o.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
