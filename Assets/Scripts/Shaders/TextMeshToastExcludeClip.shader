Shader "Tetris/TextMesh Toast Exclude Clip"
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
            int _ExcludeCount;
            float4 _ExcludeMin0;
            float4 _ExcludeMax0;
            float4 _ExcludeMin1;
            float4 _ExcludeMax1;
            float4 _ExcludeMin2;
            float4 _ExcludeMax2;
            float4 _ExcludeMin3;
            float4 _ExcludeMax3;
            float4 _ExcludeMin4;
            float4 _ExcludeMax4;
            float4 _ExcludeMin5;
            float4 _ExcludeMax5;
            float4 _ExcludeMin6;
            float4 _ExcludeMax6;
            float4 _ExcludeMin7;
            float4 _ExcludeMax7;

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

            bool IsInsideRect(float3 worldPos, float4 clipMin, float4 clipMax)
            {
                return worldPos.x >= clipMin.x && worldPos.x <= clipMax.x &&
                       worldPos.y >= clipMin.y && worldPos.y <= clipMax.y;
            }

            bool IsExcluded(float3 worldPos)
            {
                if (_ExcludeCount <= 0)
                    return false;

                if (_ExcludeCount > 0 && IsInsideRect(worldPos, _ExcludeMin0, _ExcludeMax0))
                    return true;
                if (_ExcludeCount > 1 && IsInsideRect(worldPos, _ExcludeMin1, _ExcludeMax1))
                    return true;
                if (_ExcludeCount > 2 && IsInsideRect(worldPos, _ExcludeMin2, _ExcludeMax2))
                    return true;
                if (_ExcludeCount > 3 && IsInsideRect(worldPos, _ExcludeMin3, _ExcludeMax3))
                    return true;
                if (_ExcludeCount > 4 && IsInsideRect(worldPos, _ExcludeMin4, _ExcludeMax4))
                    return true;
                if (_ExcludeCount > 5 && IsInsideRect(worldPos, _ExcludeMin5, _ExcludeMax5))
                    return true;
                if (_ExcludeCount > 6 && IsInsideRect(worldPos, _ExcludeMin6, _ExcludeMax6))
                    return true;
                if (_ExcludeCount > 7 && IsInsideRect(worldPos, _ExcludeMin7, _ExcludeMax7))
                    return true;

                return false;
            }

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
                if (dot(tex.rgb, fixed3(1, 1, 1)) < 0.05)
                {
                    fixed4 col = vertexColor;
                    col.a *= tex.a;
                    return col;
                }

                return tex * vertexColor;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                if (IsExcluded(i.worldPos))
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
