// Team outline: a very faint, thin line around every other player (red = enemy, green = ally), so teams are easy to
// tell apart without giving away anything the eye would not see: normal depth test, hidden behind walls like the body.
// Much weaker than the red dot mark on purpose.
Shader "GrappleStrike/TeamOutline"
{
    Properties
    {
        _Color ("Color (alpha = strength)", Color) = (1, 0.15, 0.1, 0.4)
        _Width ("Width (px at 1080p)", Float) = 1.3
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+40" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float4 _Color;
            float _Width;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; };
            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 nv = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal);
                float2 n = mul((float2x2)UNITY_MATRIX_P, nv.xy);
                float len = length(n);
                n = len > 1e-5 ? n / len : float2(0, 0);
                float scale = _ScreenParams.y / 1080.0;
                o.pos.xy += n * (_Width * scale * 2.0 / _ScreenParams.xy) * o.pos.w;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return _Color; }
            ENDCG
        }
    }
}
