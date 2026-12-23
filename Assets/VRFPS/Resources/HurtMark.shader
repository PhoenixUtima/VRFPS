// Tache de sang au bord de la vue : bavure pleine côté extérieur (haut du carré), gouttes vers le centre. Stéréo instancié.
Shader "VRFPS/HurtMark"
{
    Properties
    {
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Seed ("Seed", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+30" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "HurtMark"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Alpha;
                float _Seed;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7)) + _Seed * 17.0) * 43758.5453); }

            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = (i.uv - 0.5) * 2;                    // −1..1, y vers l'extérieur
                float rough = noise(p * float2(7, 3)) * 0.6 + noise(p * float2(17, 8)) * 0.4;
                // Corps : large et plat, bord déchiqueté.
                float body = 1 - length(float2(p.x * 1.05, (p.y - 0.15) * 1.5)) - (rough - 0.35) * 0.75;
                // Gouttes éparses autour.
                float2 g = p * float2(9, 4.5), cell = floor(g);
                float2 c = float2(hash(cell + 3.1), hash(cell + 8.7)) * 0.5 + 0.25;
                float drop = (hash(cell + 5.5) - 0.45) * 0.45 - length(frac(g) - c);
                drop *= step(length(p), 0.85);
                float edge = max(body * 2, drop * 3);
                half a = smoothstep(0, 0.16, edge) * (0.72 + 0.28 * saturate(body * 2));
                half3 col = lerp(half3(0.42, 0.012, 0.01), half3(0.16, 0.002, 0.003), saturate(body * 1.6) * rough * 1.4);
                return half4(col, a * _Alpha);
            }
            ENDHLSL
        }
    }
}
