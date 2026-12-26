// Lampe dans les yeux : cœur blanc autour d'elle, grand halo, le reste qui s'assombrit, comme une caméra débordée.
Shader "VRFPS/Dazzle"
{
    Properties { _Force ("Force", Float) = 0 _Wash ("Voile", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Overlay+10" "RenderPipeline"="UniversalPipeline" }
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
            float _Force, _Wash;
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
                float r = length(i.uv), k = _Force;
                float heart = exp(-r * r / (0.0006 + 0.03 * k * k));
                float halo = exp(-r * (9 - 5 * k)) * 0.8;
                float edge = saturate((1 - r) * 3);
                half3 c = half3(1, 0.95, 0.86) * (heart * 2.2 * k + halo * k + _Wash * 0.45 * k * k * k) * edge;
                return half4(c, saturate(0.75 * k * lerp(0.35, 1, _Wash)) * edge);
            }
            ENDHLSL
        }
    }
}
