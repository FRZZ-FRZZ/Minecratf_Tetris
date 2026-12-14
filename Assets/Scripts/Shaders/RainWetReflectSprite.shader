Shader "Tetris/Rain Wet Reflect Sprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("精灵纹理", 2D) = "white" {}
        _Color ("染色", Color) = (1, 1, 1, 1)
        _ReflectColor ("反光颜色", Color) = (0.75, 0.88, 1.0, 1)
        _Intensity ("反光强度", Range(0, 2)) = 0.85
        _ScrollSpeed ("滚动速度", Float) = 0.55
        _BandFrequency ("条带频率", Float) = 18
        _BandSharpness ("条带锐度", Float) = 4
        _SparkThreshold ("闪点阈值", Range(0.5, 0.999)) = 0.92
        _Seed ("随机种子", Float) = 0
        [HideInInspector] _NoiseTex ("噪波纹理", 2D) = "gray" {}
        [HideInInspector] _NoiseScale ("缩放倍数", Float) = 4
        [HideInInspector] _RevealProgress ("显现进度", Range(0, 1)) = 0
        [HideInInspector] _RevealSoftness ("显现软边", Range(0.001, 0.5)) = 0.06
        [HideInInspector] _BoardCells ("棋盘格数", Vector) = (10, 20, 0, 0)
        [MaterialToggle] PixelSnap ("像素对齐", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _Flip ("Flip", Vector) = (1, 1, 1, 1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #pragma multi_compile_instancing
            #pragma multi_compile _ PIXELSNAP_ON
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 localUv : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            sampler2D _NoiseTex;
            float4 _MainTex_ST;
            float4 _NoiseTex_ST;
            fixed4 _Color;
            fixed4 _ReflectColor;
            fixed4 _RendererColor;
            float _Intensity;
            float _ScrollSpeed;
            float _BandFrequency;
            float _BandSharpness;
            float _SparkThreshold;
            float _Seed;
            float _NoiseScale;
            float _RevealProgress;
            float _RevealSoftness;
            float4 _BoardCells;

            float Hash21(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // 整板连续 UV（按格密度缩放），避免 frac 造成一格一格重复。
            // 另混入格内高频：_NoiseScale 很小时 coarse 在一格内几乎常数，否则会整格同时满亮成白糊。
            float SampleRevealNoise(float2 uv)
            {
                float2 cells = max(_BoardCells.xy, float2(1.0, 1.0));
                float2 noiseUv = uv * cells * max(0.01, _NoiseScale)
                    + float2(_Seed * 12.9898, _Seed * 78.233);
                float texN = tex2D(_NoiseTex, TRANSFORM_TEX(noiseUv, _NoiseTex)).r;
                float procN = ValueNoise(noiseUv * 3.0);
                float coarse = saturate(lerp(procN, texN, 0.75));

                float2 perCell = uv * cells;
                float fine = ValueNoise(perCell * 5.0 + float2(_Seed * 3.1, _Seed * 5.7));
                fine = fine * 0.5 + ValueNoise(perCell * 11.0 + float2(_Seed * 7.3, _Seed * 2.9)) * 0.5;
                return saturate(coarse * 0.4 + fine * 0.6);
            }

            v2f vert(appdata_t input)
            {
                v2f output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.vertex = UnityObjectToClipPos(input.vertex);
                output.texcoord = TRANSFORM_TEX(input.texcoord, _MainTex);
                output.localUv = input.texcoord;
                output.color = input.color * _Color * _RendererColor;
                #ifdef PIXELSNAP_ON
                output.vertex = UnityPixelSnap(output.vertex);
                #endif
                return output;
            }

            fixed4 frag(v2f input) : SV_Target
            {
                fixed4 sample = tex2D(_MainTex, input.texcoord) * input.color;
                if (sample.a < 0.01)
                    return fixed4(0, 0, 0, 0);

                float seed = _Seed;
                float2 uv = input.localUv;
                float t = _Time.y * _ScrollSpeed + seed * 6.2831853;

                float bandPhase = uv.y * _BandFrequency + uv.x * (_BandFrequency * 0.35) - t * 2.2;
                float band = saturate(sin(bandPhase) * 0.5 + 0.5);
                band = pow(band, max(1.0, _BandSharpness));

                float band2Phase = uv.y * (_BandFrequency * 0.55) - uv.x * 7.0 + t * 1.1 + seed * 10.0;
                float band2 = pow(saturate(sin(band2Phase) * 0.5 + 0.5), max(1.0, _BandSharpness + 2.0));

                float2 cell = floor(uv * float2(10.0, 14.0) + float2(seed * 17.0, seed * 9.0));
                float sparkNoise = Hash21(cell + floor(_Time.y * 6.0 + seed * 30.0));
                float spark = step(_SparkThreshold, sparkNoise);

                float shine = saturate(band * 0.75 + band2 * 0.55 + spark * 0.9) * _Intensity;
                shine *= lerp(0.55, 1.15, saturate(uv.y));

                // 噪波溶解：抬高噪波黑位 + 硬阈值，避免开播早期整格糊亮
                float n = SampleRevealNoise(uv);
                n = saturate(n * 0.88 + 0.12);
                float soft = max(0.001, _RevealSoftness);
                float p = saturate(_RevealProgress);
                float pEff = p * p;
                float reveal = saturate((pEff - n) / soft);
                reveal = max(reveal, step(0.999, p));
                shine *= reveal;
                // 进度门控：与脚本侧 Intensity 拉起双保险
                shine *= smoothstep(0.0, 0.2, p);

                if (shine < 0.001)
                    return fixed4(0, 0, 0, 0);

                fixed3 rgb = _ReflectColor.rgb * shine * sample.a;
                return fixed4(rgb, sample.a * shine);
            }
            ENDCG
        }
    }

    Fallback "Sprites/Default"
    CustomEditor "RainWetReflectShaderGUI"
}
