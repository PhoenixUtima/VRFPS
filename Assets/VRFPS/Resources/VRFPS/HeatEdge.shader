// Chaleur au bord de la vue : un anneau autour du regard, orange, qui danse un peu. Rien au milieu, et la vue ne bouge pas.
Shader "VRFPS/HeatEdge"
{
    Properties { _Heat ("Heat", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Overlay" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Heat;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = TransformObjectToHClip(i.p.xyz);
                o.uv = i.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float a = i.uv.x * 6.2832;
                half lick = 0.5 + 0.22 * sin(a * 7 + _Time.y * 5) + 0.16 * sin(a * 13 - _Time.y * 8.3) + 0.12 * sin(a * 23 + _Time.y * 13);
                half k = saturate((i.uv.y - 0.16 - (1 - _Heat) * 0.4 - (1 - lick) * 0.22) * 1.25);
                k *= k * _Heat;
                return half4(half3(1, 0.42, 0.1) * k * 0.55, k * 0.3);
            }
            ENDHLSL
        }
    }
}
