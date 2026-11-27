Shader "Mergifence/LowPolyPropLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.34, 0.58, 0.25, 1)
        _ShadowColor ("Ambient Shadow Color", Color) = (0.14, 0.26, 0.17, 1)
        _RimColor ("Sun Rim Color", Color) = (0.78, 0.92, 0.56, 1)
        _SunDir ("Sun Direction", Vector) = (0.45, 0.84, -0.30, 0)
        _SwayAmount ("Foliage Wind Sway", Range(0, 0.25)) = 0.05
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        LOD 150
        Cull Back
        ZWrite On

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _BaseColor;
            fixed4 _ShadowColor;
            fixed4 _RimColor;
            float4 _SunDir;
            float _SwayAmount;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 worldNormal : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float heightFactor : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;

                if (_SwayAmount > 0.001)
                {
                    float h = saturate(v.vertex.y * 0.42);
                    float w = sin(_Time.y * 1.7 + wp.x * 0.31 + wp.z * 0.25) * _SwayAmount * h;
                    wp.x += w;
                    wp.z += w * 0.55;
                }

                o.worldPos = wp;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1.0));
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                o.heightFactor = saturate(v.vertex.y * 0.28);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.worldNormal);
                float3 sun = normalize(_SunDir.xyz);
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);

                // 따뜻한 햇빛 + 하늘/잔디 반구 라이팅
                float ndl = saturate(dot(n, sun));
                float wrap = saturate(dot(n, sun) * 0.55 + 0.45);
                float skyBounce = saturate(n.y * 0.5 + 0.5);

                fixed3 col = lerp(_ShadowColor.rgb, _BaseColor.rgb, wrap);
                col += _BaseColor.rgb * (ndl * 0.24);
                col *= (0.88 + skyBounce * 0.14 + i.heightFactor * 0.12);

                // 부드러운 햇빛 림라이트 (입체감 강화)
                float rim = pow(1.0 - saturate(dot(n, viewDir)), 3.2) * (0.35 + ndl * 0.65);
                col += _RimColor.rgb * (rim * 0.22);

                return fixed4(saturate(col), 1.0);
            }
            ENDCG
        }
    }
}
