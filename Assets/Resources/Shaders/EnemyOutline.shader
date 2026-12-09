// Red dot mark: the enemy's whole body painted in the chosen color, with a line around it (an inverted hull pushed out
// a fixed number of pixels, so it stays the same width near and far) and a soft glow.
// _ZTest = LessEqual while the enemy is in sight: hidden behind walls exactly like the body (no wallhack).
// _ZTest = Always for the short moment after the enemy hides (RedDotSettings.MarkLinger), fading out with _Alpha.
Shader "GrappleStrike/EnemyOutline"
{
    Properties
    {
        _Color ("Color", Color) = (1, 0.12, 0.08, 1)
        _Width ("Width (px at 1080p)", Float) = 2.5
        _Glow ("Glow", Range(0, 1)) = 0.5
        _Alpha ("Alpha", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+50" "RenderType" = "Opaque" "IgnoreProjector" = "True" }

        CGINCLUDE
        #include "UnityCG.cginc"
        float4 _Color;
        float _Width;
        float _Glow;
        float _Alpha;
        struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
        struct v2f { float4 pos : SV_POSITION; };

        v2f Extrude(appdata v, float px)
        {
            v2f o;
            o.pos = UnityObjectToClipPos(v.vertex);
            float3 nv = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
            float2 n = mul((float2x2)UNITY_MATRIX_P, nv.xy);
            float len = length(n);
            n = len > 1e-5 ? n / len : float2(0, 0);
            float scale = _ScreenParams.y / 1080.0;
            o.pos.xy += n * (px * scale * 2.0 / _ScreenParams.xy) * o.pos.w;
            return o;
        }
        ENDCG

        Pass // soft glow around the line
        {
            Cull Front
            ZWrite Off
            ZTest [_ZTest]
            Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            v2f vert(appdata v) { return Extrude(v, _Width * 2.6); }
            fixed4 frag(v2f i) : SV_Target { return fixed4(_Color.rgb, 0.4 * _Glow * _Alpha); }
            ENDCG
        }

        Pass // crisp line
        {
            Cull Front
            ZWrite Off
            ZTest [_ZTest]
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            v2f vert(appdata v) { return Extrude(v, _Width); }
            fixed4 frag(v2f i) : SV_Target { return fixed4(saturate(_Color.rgb * (1.0 + _Glow * 0.6)), _Alpha); }
            ENDCG
        }

        Pass // the body itself, all in the color (a little shading keeps arms and legs readable)
        {
            Cull Back
            ZWrite Off
            ZTest [_ZTest]
            Offset -1, -1
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct v2fb { float4 pos : SV_POSITION; float facing : TEXCOORD0; };
            v2fb vert(appdata v)
            {
                v2fb o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 nv = normalize(mul((float3x3)UNITY_MATRIX_IT_MV, v.normal));
                o.facing = saturate(nv.z);
                return o;
            }
            fixed4 frag(v2fb i) : SV_Target { return fixed4(_Color.rgb * (0.72 + 0.28 * i.facing), _Alpha); }
            ENDCG
        }
    }
}
