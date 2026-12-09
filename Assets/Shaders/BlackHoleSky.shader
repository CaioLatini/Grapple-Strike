// Horizonte do Lapso Temporal: um buraco negro com disco de acreção, visto de perto, sobre um céu de estrelas.
// Cada pixel segue um raio de luz que é curvado pela gravidade (aproximação de Schwarzschild), então o disco aparece
// por cima e por baixo da sombra e as estrelas em volta ficam distorcidas, como numa lente.
Shader "GrappleStrike/BlackHoleSky"
{
    Properties
    {
        _BHDir ("Direção do buraco negro", Vector) = (0.75, 0.05, 0.66, 0)
        _Distance ("Distância até ele (em raios do horizonte)", Float) = 17
        _DiskInner ("Borda interna do disco (raios)", Float) = 2.6
        _DiskOuter ("Borda externa do disco (raios)", Float) = 13
        _DiskTilt ("Inclinação do disco", Range(0, 0.6)) = 0.16
        _DiskHot ("Cor do disco perto do centro", Color) = (1, 0.93, 0.78, 1)
        _DiskCool ("Cor do disco na borda", Color) = (1, 0.36, 0.12, 1)
        _DiskBrightness ("Brilho do disco", Float) = 2.4
        _DiskSpeed ("Velocidade de rotação do disco", Float) = 1
        _NebulaA ("Nebulosa 1", Color) = (0.32, 0.12, 0.55, 1)
        _NebulaB ("Nebulosa 2", Color) = (0.05, 0.32, 0.45, 1)
        _NebulaStrength ("Intensidade das nebulosas", Range(0, 1)) = 0.28
        _StarBrightness ("Brilho das estrelas", Float) = 1.2
        _Exposure ("Exposição", Float) = 1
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
            #pragma target 3.5
            #include "UnityCG.cginc"

            float4 _BHDir;
            float _Distance, _DiskInner, _DiskOuter, _DiskTilt, _DiskBrightness, _DiskSpeed;
            float4 _DiskHot, _DiskCool, _NebulaA, _NebulaB;
            float _NebulaStrength, _StarBrightness, _Exposure;

            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            float hash13(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float3 hash33(float3 p)
            {
                p = frac(p * float3(0.1031, 0.1030, 0.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.xxy + p.yxx) * p.zyx);
            }

            float noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash13(i), hash13(i + float3(1,0,0)), f.x), lerp(hash13(i + float3(0,1,0)), hash13(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash13(i + float3(0,0,1)), hash13(i + float3(1,0,1)), f.x), lerp(hash13(i + float3(0,1,1)), hash13(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            float fbm(float3 p)
            {
                float a = 0.5, s = 0;
                for (int i = 0; i < 5; i++) { s += a * noise3(p); p = p * 2.03 + 1.7; a *= 0.5; }
                return s;
            }

            float3 starLayer(float3 d, float scale, float threshold)
            {
                float3 p = d * scale;
                float3 cell = floor(p);
                float3 h = hash33(cell);
                if (h.x < threshold) return 0;
                float3 c = cell + 0.2 + 0.6 * h;
                float dist = length(p - c);
                float b = smoothstep(0.35, 0.0, dist) * pow(h.y, 6) * 3;
                float3 tint = lerp(float3(0.7, 0.8, 1), float3(1, 0.85, 0.6), h.z);
                return tint * b;
            }

            float3 background(float3 d)
            {
                float3 col = 0;
                float n = fbm(d * 2.2 + 3.1);
                float m = fbm(d * 4.5 - 7.3);
                float band = exp(-pow(dot(d, normalize(float3(0.3, 0.9, -0.3))) * 3.2, 2)); // a faint galactic band
                col += _NebulaA.rgb * pow(saturate(n * 1.35 - 0.35), 2.2) * _NebulaStrength * 2;
                col += _NebulaB.rgb * pow(saturate(m * 1.4 - 0.45), 2) * _NebulaStrength * 1.6;
                col += float3(0.55, 0.5, 0.7) * band * 0.06 * (0.5 + n);
                col += (starLayer(d, 140, 0.55) + starLayer(d, 320, 0.35) * 0.6 + starLayer(d, 60, 0.92) * 2) * _StarBrightness * (0.6 + band);
                return col;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 v = normalize(i.dir);
                float3 f = normalize(_BHDir.xyz);
                float3 up = float3(0, 1, 0);
                float3 n = normalize(up - f * _DiskTilt); // disk normal: we look at the disk slightly from above
                float3 t1 = normalize(cross(n, f));
                float3 t2 = cross(n, t1);

                // black hole at the origin, Schwarzschild radius = 1, camera far away on the -f side
                float3 p = -f * _Distance;
                float3 vel = v;
                float3 hv = cross(p, vel);
                float h2 = dot(hv, hv);
                float3 col = 0;
                float alpha = 0;
                float rmin = 1e5;
                bool captured = false;

                [loop]
                for (int s = 0; s < 120; s++)
                {
                    float r2 = dot(p, p);
                    float r = sqrt(r2);
                    rmin = min(rmin, r);
                    if (r < 1.0) { captured = true; break; }
                    float dt = clamp(0.07 * r, 0.025, 1.5);
                    vel += -1.5 * h2 * p / (r2 * r2 * r) * dt; // bending of light
                    float3 np = p + vel * dt;
                    float s0 = dot(p, n), s1 = dot(np, n);
                    if (s0 * s1 < 0)
                    {
                        float3 hit = lerp(p, np, s0 / (s0 - s1));
                        float rr = length(hit);
                        if (rr > _DiskInner && rr < _DiskOuter)
                        {
                            float u = (rr - _DiskInner) / (_DiskOuter - _DiskInner);
                            float phi = atan2(dot(hit, t2), dot(hit, t1));
                            float spin = phi + _Time.y * _DiskSpeed * 2.2 / (rr * sqrt(rr));
                            float turb = fbm(float3(rr * 1.6, cos(spin) * 2.4, sin(spin) * 2.4));
                            float rings = 0.65 + 0.35 * sin(rr * 9 + turb * 6);
                            float temp = pow(_DiskInner / rr, 0.85);
                            float3 c = lerp(_DiskCool.rgb, _DiskHot.rgb, saturate(temp * 1.2));
                            float3 orbit = normalize(cross(n, hit));
                            float doppler = 1 + 0.6 * dot(orbit, -normalize(vel)); // the side spinning toward us is brighter
                            float dens = smoothstep(0, 0.07, u) * (1 - smoothstep(0.55, 1, u)) * (0.45 + 0.9 * turb) * rings;
                            float3 e = c * dens * temp * 1.8 * doppler * doppler * _DiskBrightness;
                            float a = saturate(dens * 0.95);
                            col += e * (1 - alpha);
                            alpha += a * (1 - alpha);
                        }
                    }
                    p = np;
                    if (r > _Distance * 1.6 && dot(p, vel) > 0) break;
                }

                if (!captured) col += background(normalize(vel)) * (1 - alpha);
                // photon ring: light that orbited close to 1.5 radii
                col += _DiskHot.rgb * exp(-max(0, rmin - 1.5) * 9) * 0.5 * (captured ? 0 : 1);
                col *= _Exposure;
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
