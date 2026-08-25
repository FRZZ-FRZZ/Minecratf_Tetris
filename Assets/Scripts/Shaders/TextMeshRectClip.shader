Shader "Tetris/TextMesh Rect Clip"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _Color ("Color", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
        }

        Lighting Off
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipMin;
            float4 _ClipMax;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
                float3 worldPos : TEXCOORD1;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 SampleFontColor(fixed4 tex, fixed4 vertexColor)
            {
                // Unity 动态字体：RGB 常为黑，字形在 Alpha 通道 → 用顶点色作字色
                if (dot(tex.rgb, fixed3(1, 1, 1)) < 0.05)
                {
                    fixed4 col = vertexColor;
                    col.a *= tex.a;
                    return col;
                }

                // 像素字体贴图自带颜色
                return tex * vertexColor;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (i.worldPos.x < _ClipMin.x || i.worldPos.x > _ClipMax.x ||
                    i.worldPos.y < _ClipMin.y || i.worldPos.y > _ClipMax.y)
                    discard;

                fixed4 tex = tex2D(_MainTex, i.uv);
                fixed4 col = SampleFontColor(tex, i.color);
                clip(col.a - 0.001);
                return col;
            }
            ENDCG
        }
    }

    Fallback "Mobile/Particles/Alpha Blended"
}
