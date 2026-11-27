Shader "Mergifence/StylizedUnitLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.75, 0.78, 0.84, 1)
        _Color ("Legacy Color", Color) = (0.75, 0.78, 0.84, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0.05
        _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _FlashColor ("Hit Flash Override", Color) = (0, 0, 0, 0)
        _SunDir ("Sun Direction", Vector) = (0.45, 0.84, -0.30, 0)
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
            float _Smoothness;
            float _Metallic;
            fixed4 _EmissionColor;
            float4 _SunDir;

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(fixed4, _FlashColor)
            UNITY_INSTANCING_BUFFER_END(Props)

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
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            v2f vert(appdata v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                v2f o;
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.worldPos = wp;
                o.pos = mul(UNITY_MATRIX_VP, float4(wp, 1.0));
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.worldNormal);
                float3 sun = normalize(_SunDir.xyz);
                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float3 halfVec = normalize(sun + viewDir);

                // 부드러운 3D TABS 스타일 투톤 + 반구 음영
                float ndl = saturate(dot(n, sun));
                float wrap = saturate(dot(n, sun) * 0.58 + 0.42);
                float skyFill = saturate(n.y * 0.5 + 0.5);

                fixed3 shadowTint = _BaseColor.rgb * fixed3(0.46, 0.50, 0.60);
                fixed3 litCol = lerp(shadowTint, _BaseColor.rgb * 1.08, wrap);
                litCol += _BaseColor.rgb * (ndl * 0.22);
                litCol *= (0.90 + skyFill * 0.14);

                // 금속/무기 하이라이트 스페큘러
                float specPow = lerp(10.0, 56.0, _Smoothness);
                float spec = pow(saturate(dot(n, halfVec)), specPow) * (0.14 + _Smoothness * 0.48 + _Metallic * 0.35);
                litCol += lerp(fixed3(1.0, 0.97, 0.90), _BaseColor.rgb, _Metallic * 0.6) * spec;

                // 실루엣 림라이트 (다수 난전에서도 캐릭터 구분이 또렷하게!)
                float rim = pow(1.0 - saturate(dot(n, viewDir)), 2.8);
                litCol += lerp(_BaseColor.rgb, fixed3(1.0, 0.98, 0.92), 0.55) * (rim * 0.28);

                // 발광 오라/무기 추가
                litCol += _EmissionColor.rgb * 0.85;

                // 피격 플래시 (MaterialPropertyBlock 인스턴스별 적용 — 머티리얼 복제 제로!)
                fixed4 flash = UNITY_ACCESS_INSTANCED_PROP(Props, _FlashColor);
                litCol = lerp(litCol, flash.rgb, saturate(flash.a));

                return fixed4(saturate(litCol), 1.0);
            }
            ENDCG
        }
    }
}
