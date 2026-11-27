Shader "Mergifence/GrassGroundDetail"
{
    Properties
    {
        _MainTex ("Simple Grass Texture", 2D) = "white" {}
        _TexScale ("Texture World Scale", Float) = 0.20
        _ColorBase ("Base Grass Color", Color) = (0.50, 0.72, 0.28, 1)
        _ColorWarm ("Sunlit Grass Color", Color) = (0.68, 0.83, 0.34, 1)
        _ColorCool ("Deep Meadow Color", Color) = (0.34, 0.56, 0.22, 1)
        _ColorSoil ("Subtle Warm Earth Tint", Color) = (0.56, 0.58, 0.30, 1)
        _HorizonColor ("Atmospheric Horizon Mist", Color) = (0.68, 0.84, 0.88, 1)
        _MacroScale ("Macro Patch Scale", Float) = 0.036
        _MidScale ("Mid Patch Scale", Float) = 0.125
        _MicroScale ("Micro Detail Scale", Float) = 1.75
        _VariationStrength ("Color Variation Strength", Range(0, 1)) = 0.88
        _CloudSpeed ("Sun Dapple Drift Speed", Float) = 0.22
        _CloudStrength ("Sun Dapple Strength", Range(0, 0.35)) = 0.13
        _VignetteRadius ("Outer Forest Shade Radius", Float) = 48.0
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        LOD 200
        Cull Back
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _TexScale;
            fixed4 _ColorBase;
            fixed4 _ColorWarm;
            fixed4 _ColorCool;
            fixed4 _ColorSoil;
            fixed4 _HorizonColor;
            float _MacroScale;
            float _MidScale;
            float _MicroScale;
            float _VariationStrength;
            float _CloudSpeed;
            float _CloudStrength;
            float _VignetteRadius;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldPos : TEXCOORD0;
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
                    lerp(hash21(i), hash21(i + float2(1.0, 0.0)), u.x),
                    lerp(hash21(i + float2(0.0, 1.0)), hash21(i + float2(1.0, 1.0)), u.x),
                    u.y);
            }

            float fbm3(float2 p)
            {
                float v = 0.54 * valueNoise(p);
                p = p * 2.03 + float2(17.3, 9.2);
                v += 0.30 * valueNoise(p);
                p = p * 2.09 + float2(-8.7, 14.1);
                v += 0.16 * valueNoise(p);
                return v;
            }

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 wp = i.worldPos.xz;

                // 1. 최대한 단순한 잔디 텍스처를 이중 스케일로 부드럽게 샘플링 (반복감 제거)
                fixed texA = tex2D(_MainTex, wp * _TexScale).g;
                fixed texB = tex2D(_MainTex, wp * (_TexScale * 0.43) + float2(0.37, 0.61)).g;
                fixed texShade = lerp(texA, texB, 0.45);

                // 2. 자리마다 미세하게 다른 생동감 있는 초원 색감 (3옥타브 FBM + 햇살/클로버/흙톤)
                float macroPatch = fbm3(wp * _MacroScale);
                float midPatch = valueNoise(wp * _MidScale + float2(4.2, -7.1));
                float cloverPatch = smoothstep(0.58, 0.86, valueNoise(wp * 0.085 + float2(-13.4, 8.2)));
                float warmPatch = smoothstep(0.38, 0.82, macroPatch * 0.65 + midPatch * 0.35);

                fixed3 col = lerp(_ColorCool.rgb, _ColorBase.rgb, smoothstep(0.18, 0.66, macroPatch));
                col = lerp(col, _ColorWarm.rgb, warmPatch * _VariationStrength * 0.85);
                col = lerp(col, _ColorSoil.rgb, cloverPatch * 0.24 * _VariationStrength);

                // 중앙 격전선 부근 살짝 밝은 햇빛 포커스 (시선 집중)
                float centerFocus = exp(-dot(wp * float2(0.035, 0.055), wp * float2(0.035, 0.055)));
                col *= (0.96 + centerFocus * 0.08);

                // 3. 근거리 풀결 마이크로 디테일 (멀어지면 자연스럽게 페이드되어 모아레 방지)
                float camDist = length(_WorldSpaceCameraPos.xyz - i.worldPos);
                float microFade = 1.0 - smoothstep(24.0, 68.0, camDist);
                float micro = valueNoise(wp * _MicroScale);
                float microFine = valueNoise(wp * (_MicroScale * 2.9) + float2(3.1, 8.7));
                float detail = (micro * 0.62 + microFine * 0.38 - 0.5) * 0.13 * microFade;
                col *= (0.90 + texShade * 0.20 + detail);

                // 4. 흐르는 구름 햇살 얼룩 (Sun Dapple)
                float2 cloudUv = wp * 0.028 + float2(_Time.y * _CloudSpeed * 0.15, _Time.y * _CloudSpeed * 0.08);
                float cloud = smoothstep(0.28, 0.78, valueNoise(cloudUv));
                col *= (1.0 - _CloudStrength * 0.52 + cloud * _CloudStrength);

                // 5. 외곽 숲 깊이감 + 원거리 부드러운 하늘 안개 (Atmospheric Haze)
                float arenaDist = length(wp * float2(0.72, 1.0));
                float outerShade = smoothstep(_VignetteRadius * 0.62, _VignetteRadius * 1.40, arenaDist);
                col = lerp(col, col * fixed3(0.84, 0.91, 0.83), outerShade * 0.55);

                float fogFactor = smoothstep(58.0, 125.0, camDist);
                col = lerp(col, _HorizonColor.rgb, fogFactor * 0.68);

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
}
