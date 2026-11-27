Shader "Mergifence/PlacementZoneOverlay"
{
    Properties
    {
        _FillColor ("Zone Fill Color", Color) = (0.05, 0.07, 0.05, 0.16)
        _BorderColor ("Zone Border Color", Color) = (0.08, 0.10, 0.08, 0.38)
        _BorderWidth ("Border Thickness (UV)", Range(0.001, 0.03)) = 0.0032
        _GridScale ("Subtle Grid Density", Float) = 14.0
        _GridOpacity ("Subtle Grid Opacity", Range(0, 0.25)) = 0.035
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        LOD 100
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _FillColor;
            fixed4 _BorderColor;
            float _BorderWidth;
            float _GridScale;
            float _GridOpacity;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // 얇고 은은한 테두리 (잔디와 과하게 대비되지 않는 깔끔한 경계)
                float edgeX = min(uv.x, 1.0 - uv.x);
                float edgeY = min(uv.y, 1.0 - uv.y);
                float edgeDist = min(edgeX, edgeY);

                float border = 1.0 - smoothstep(_BorderWidth * 0.45, _BorderWidth, edgeDist);

                float2 g = abs(frac(uv * _GridScale - 0.5) - 0.5);
                float gridLine = 1.0 - smoothstep(0.47, 0.496, max(g.x, g.y));

                fixed3 col = lerp(_FillColor.rgb, _BorderColor.rgb, border);
                float alpha = _FillColor.a + gridLine * _GridOpacity;
                alpha = max(alpha, border * _BorderColor.a);

                return fixed4(col, saturate(alpha));
            }
            ENDCG
        }
    }
}
