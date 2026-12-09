// Map sky: a smooth gradient (horizon = the map's fog color, so the world melts into it), a soft sun or moon with a
// glow, soft drifting clouds lit from the sun's side, and stars on night maps.
Shader "GrappleStrike/ToonSky"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.3, 0.4, 0.7, 1)
        _Mid ("Middle band", Color) = (0.55, 0.65, 0.85, 1)
        _Horizon ("Horizon (= fog)", Color) = (0.85, 0.8, 0.75, 1)
        _Ground ("Below the horizon", Color) = (0.4, 0.35, 0.3, 1)
        [HDR] _SunColor ("Sun", Color) = (1.4, 1.3, 1.1, 1)
        _SunSize ("Sun radius (radians)", Float) = 0.05
        _CloudLight ("Cloud lit side", Color) = (1, 0.97, 0.92, 1)
        _CloudShade ("Cloud shadow side", Color) = (0.6, 0.6, 0.75, 1)
        _CloudCover ("Cloud cover", Range(0, 1)) = 0.4
        _CloudScale ("Cloud scale", Float) = 1.5
        _Stars ("Stars", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            half4 _Zenith, _Mid, _Horizon, _Ground, _SunColor, _CloudLight, _CloudShade;
            float _SunSize, _CloudCover, _CloudScale, _Stars;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float Hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Hash3(float3 p) { return Hash(p.xy + p.z * 17.17); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }
            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.03 + 5.2) * 0.3 + Noise(p * 4.1 + 1.7) * 0.15; }

            half4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float y = d.y;

                // smooth gradient: horizon -> middle -> zenith
                float t = sqrt(saturate(y));
                half3 col = t < 0.4 ? lerp(_Horizon.rgb, _Mid.rgb, smoothstep(0.0, 0.4, t)) : lerp(_Mid.rgb, _Zenith.rgb, smoothstep(0.4, 1.0, t));
                col = y >= 0 ? col : lerp(_Horizon.rgb, _Ground.rgb, smoothstep(0.0, 0.1, -y));

                // sun / moon: a soft disc with a smooth glow around it and a broad warm glow over the horizon
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float sd = dot(d, L);
                float ang = acos(clamp(sd, -1.0, 1.0));
                float disc = 1.0 - smoothstep(_SunSize * 0.6, _SunSize, ang);
                float glow = exp(-ang / (_SunSize * 2.5));
                col += _SunColor.rgb * (pow(saturate(sd), 6.0) * 0.2 * saturate(1.0 - y * 1.5) + glow * 0.18);

                // clouds: one soft layer projected on a dome, drifting slowly
                if (y > 0.0 && _CloudCover > 0.001)
                {
                    float2 uv = d.xz / (y + 0.14) * _CloudScale + _Time.x * float2(0.35, 0.12);
                    float n = Fbm(uv);
                    float th = 1.0 - _CloudCover * 0.75;
                    float body = smoothstep(th - 0.06, th + 0.14, n);
                    // brighter where the cloud thins out toward the sun, darker in the thick middle
                    float2 toSun = normalize(L.xz + 1e-4) * 0.09;
                    float lit = saturate(0.5 + (n - Fbm(uv + toSun)) * 6.0);
                    half3 cc = lerp(_CloudShade.rgb, _CloudLight.rgb, saturate(lit * 0.7 + 0.3 - smoothstep(th, th + 0.3, n) * 0.25));
                    float fade = smoothstep(0.0, 0.15, y);
                    col = lerp(col, cc, body * fade * 0.9);
                    disc *= 1.0 - body * fade;
                }

                col = lerp(col, _SunColor.rgb * 1.2 + 0.25, disc);

                // stars (night maps): sparse cells, a few brighter ones
                if (_Stars > 0.001 && y > 0.0)
                {
                    float3 p = d * 220.0;
                    float3 cell = floor(p);
                    float h = Hash3(cell);
                    float3 f = frac(p) - 0.5;
                    float star = step(0.992, h) * (1.0 - smoothstep(0.08, 0.2, length(f)));
                    col += star * _Stars * (0.5 + 0.8 * frac(h * 91.7)) * smoothstep(0.02, 0.25, y);
                }
                return half4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
