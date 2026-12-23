// Lumière des lieux disputés : bord de la zone, mur du cercle, drapeaux, repères. Sans éclairage, stéréo instancié.
Shader "VRFPS/MatchGlow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Rise ("S'efface vers le haut", Range(0, 1)) = 0
        _Lines ("Rayures", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _Test ("ZTest", Float) = 4
        [Toggle] _Write ("ZWrite", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "MatchGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_Write]
            ZTest [_Test]
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Rise, _Lines;
                float _Test, _Write;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half a = _Color.a * lerp(1, (1 - i.uv.y) * (1 - i.uv.y), _Rise);
                float band = abs(frac((i.world.y + _Time.y * 0.6) * 0.5) - 0.5) * 2;
                a *= lerp(1, 0.6 + 0.4 * smoothstep(0.35, 0.65, band), _Lines);
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
