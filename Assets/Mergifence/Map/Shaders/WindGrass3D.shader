Shader "Mergifence/WindGrass3D"
{
    Properties
    {
        _RootColor ("Grass Root Color", Color) = (0.31, 0.50, 0.18, 1)
        _TipColor ("Grass Tip Color", Color) = (0.68, 0.85, 0.33, 1)
        _TipWarm ("Sunlit Tip Tint", Color) = (0.87, 0.94, 0.42, 1)
        _FlowerColorA ("Wildflower Yellow", Color) = (1.0, 0.94, 0.52, 1)
        _FlowerColorB ("Wildflower White", Color) = (0.98, 0.98, 0.94, 1)
        _WindSpeed ("Wind Speed", Float) = 2.15
        _WindStrength ("Wind Sway Strength", Float) = 0.25
        _GustScale ("Wind Wave Scale", Float) = 0.15
        _WindDir ("Wind Direction (XZ)", Vector) = (0.86, 0.0, 0.51, 0.0)
    }

    SubShader
    {
        Tags { "Queue"="Geometry+5" "RenderType"="Opaque" }
        LOD 150
        Cull Off
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _RootColor;
            fixed4 _TipColor;
            fixed4 _TipWarm;
            fixed4 _FlowerColorA;
            fixed4 _FlowerColorB;
            float _WindSpeed;
            float _WindStrength;
            float _GustScale;
            float4 _WindDir;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR; // r = height (0..1), g = hue seed, b = wildflower flag (0..1)
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
                float3 grassData : TEXCOORD1; // x = height, y = seed, z = flower
                float windFactor : TEXCOORD2;
            };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float valueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(hash21(i), hash21(i + float2(1, 0)), u.x),
                    lerp(hash21(i + float2(0, 1)), hash21(i + float2(1, 1)), u.x),
                    u.y);
            }

            v2f vert(appdata v)
            {
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;

                float h = v.color.r;
                float seed = v.color.g;
                float bend = h * h;

                float2 dir = normalize(_WindDir.xz + float2(0.0001, 0.0));
                float wavePhase = dot(wp.xz, dir) * _GustScale - _Time.y * _WindSpeed;
                float gust = sin(wavePhase) * 0.62 + sin(wavePhase * 1.85 + seed * 6.2831) * 0.38;
                float flutter = cos(_Time.y * (_WindSpeed * 1.8) + wp.x * 0.72 - wp.z * 0.54 + seed * 12.0) * 0.20;

                float sway = (gust * 0.52 + 0.52 + flutter) * _WindStrength * bend;
                wp.xz += dir * sway;
                wp.y -= abs(sway) * 0.18 * bend;

                o.worldPos = wp;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1.0));
                o.grassData = float3(h, seed, v.color.b);
                o.windFactor = saturate(gust * 0.5 + 0.5);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float h = i.grassData.x;
                float seed = i.grassData.y;
                float flower = i.grassData.z;

                float patch = valueNoise(i.worldPos.xz * 0.045);
                fixed3 tipCol = lerp(_TipColor.rgb, _TipWarm.rgb, saturate(patch * 0.72 + seed * 0.35));

                fixed3 col = lerp(_RootColor.rgb, tipCol, smoothstep(0.0, 0.90, h));

                // 간간이 섞인 작은 들꽃 포인트 (잎 끝부분만 은은하게 꽃빛)
                if (flower > 0.5 && h > 0.72)
                {
                    fixed3 fCol = seed > 0.5 ? _FlowerColorA.rgb : _FlowerColorB.rgb;
                    col = lerp(col, fCol, smoothstep(0.72, 0.95, h) * 0.92);
                }

                // 햇빛 투과 반짝임 (Subsurface Tip Glow)
                col += fixed3(0.08, 0.10, 0.025) * (h * h) * (0.35 + i.windFactor * 0.65);

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
}
