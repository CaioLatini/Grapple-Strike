// Surface of the Lapso Temporal islands: everything comes from the mesh, so one material draws every island.
// vertex color = albedo, vertex alpha = glow (neon, lights), uv.x = smoothness, uv.y = metallic.
Shader "GrappleStrike/LapsoSurface"
{
    Properties
    {
        _EmissionGain ("Brilho dos neons", Float) = 2.6
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        LOD 200

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows vertex:vert
        #pragma target 3.0

        float _EmissionGain;

        struct Input
        {
            float4 vcolor;
            float2 gm;
        };

        void vert (inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.vcolor = v.color;
            o.gm = v.texcoord.xy;
        }

        void surf (Input IN, inout SurfaceOutputStandard o)
        {
            float3 c = IN.vcolor.rgb;
            #ifndef UNITY_COLORSPACE_GAMMA
            c = GammaToLinearSpace(c); // vertex colors are authored in sRGB
            #endif
            float glow = IN.vcolor.a;
            o.Albedo = c * (1 - glow * 0.6);
            o.Smoothness = IN.gm.x;
            o.Metallic = IN.gm.y;
            o.Emission = c * glow * _EmissionGain;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
