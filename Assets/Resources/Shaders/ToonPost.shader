// GrappleStrike screen effects (ToonPost.cs): bloom, color grading and vignette.
Shader "Hidden/GrappleStrike/ToonPost"
{
    Properties { _MainTex ("", 2D) = "white" {} }

    CGINCLUDE
    #include "UnityCG.cginc"

    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D _BloomTex;

    half _BloomThreshold, _BloomIntensity;
    half _Saturation, _Contrast, _Vignette;
    half4 _Tint, _Lift;

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    half3 Prefilter(half3 c)
    {
        half br = max(c.r, max(c.g, c.b));
        half soft = clamp(br - _BloomThreshold + 0.25, 0, 0.5);
        soft = soft * soft * 2.0;
        half w = max(soft, br - _BloomThreshold) / max(br, 1e-4);
        return c * w;
    }

    half4 fragPrefilter (v2f i) : SV_Target
    {
        float4 d = _MainTex_TexelSize.xyxy * float4(-1, -1, 1, 1);
        half3 c = tex2D(_MainTex, i.uv + d.xy).rgb + tex2D(_MainTex, i.uv + d.zy).rgb + tex2D(_MainTex, i.uv + d.xw).rgb + tex2D(_MainTex, i.uv + d.zw).rgb;
        return half4(Prefilter(c * 0.25), 1);
    }

    half4 fragDown (v2f i) : SV_Target
    {
        float4 d = _MainTex_TexelSize.xyxy * float4(-1, -1, 1, 1);
        half3 c = tex2D(_MainTex, i.uv + d.xy).rgb + tex2D(_MainTex, i.uv + d.zy).rgb + tex2D(_MainTex, i.uv + d.xw).rgb + tex2D(_MainTex, i.uv + d.zw).rgb;
        return half4(c * 0.25, 1);
    }

    half4 fragUp (v2f i) : SV_Target
    {
        float4 d = _MainTex_TexelSize.xyxy * float4(-0.5, -0.5, 0.5, 0.5);
        half3 c = tex2D(_MainTex, i.uv + d.xy).rgb + tex2D(_MainTex, i.uv + d.zy).rgb + tex2D(_MainTex, i.uv + d.xw).rgb + tex2D(_MainTex, i.uv + d.zw).rgb;
        return half4(c * 0.25, 1);
    }

    half4 fragGrade (v2f i) : SV_Target
    {
        half4 src = tex2D(_MainTex, i.uv);
        half3 c = src.rgb + tex2D(_BloomTex, i.uv).rgb * _BloomIntensity;
        // soft shoulder: bright sunlit sand or snow keeps its color instead of clipping to flat white/yellow
        half3 over = max(c - 0.7, 0);
        c = c - over + over / (1.0 + over * 1.6);
        half3 g = LinearToGammaSpace(max(c, 0));
        half lum = dot(g, half3(0.2126, 0.7152, 0.0722));
        g = lerp(lum.xxx, g, _Saturation);
        g = (g - 0.5) * _Contrast + 0.5;
        g = g * _Tint.rgb + _Lift.rgb;
        float2 v = i.uv - 0.5;
        g *= 1.0 - dot(v, v) * _Vignette;
        return half4(GammaToLinearSpace(saturate(g)), src.a);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragPrefilter
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDown
            ENDCG }
        Pass { Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragUp
            ENDCG }
        Pass { CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragGrade
            ENDCG }
    }
}
