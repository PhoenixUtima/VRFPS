// Panneau de menu (tablette ≡) : rectangle translucide, bord lumineux réglable (survol). Dessiné avant les textes.
Shader "VRFPS/Panel"
{
    Properties
    {
        _Color ("Color", Color) = (0.08, 0.14, 0.2, 0.85)
        _EdgeColor ("Edge Color", Color) = (0.3, 0.8, 1, 1)
        _Edge ("Edge Width (uv)", Range(0, 0.5)) = 0.06
        _EdgeGlow ("Edge Glow", Range(0, 1)) = 0.35
        _Aspect ("Width / Height (bord aussi fin sur les quatre côtés)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Panel"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _EdgeColor;
                half _Edge;
                half _EdgeGlow;
                half _Aspect;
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

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float d = min(min(i.uv.x, 1 - i.uv.x) * _Aspect, min(i.uv.y, 1 - i.uv.y));
                float aa = fwidth(d) * 1.5;
                float edge = (1 - smoothstep(_Edge - aa, _Edge, d)) * _EdgeGlow;
                half3 rgb = lerp(_Color.rgb, _EdgeColor.rgb, edge);
                return half4(rgb, saturate(_Color.a + edge * _EdgeColor.a));
            }
            ENDHLSL
        }
    }
}
