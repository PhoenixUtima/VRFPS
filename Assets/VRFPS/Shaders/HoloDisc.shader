// Disque holographique additif (menus en rond) : remplissage léger, anneau lumineux, balayage. Stéréo instancié.
Shader "VRFPS/HoloDisc"
{
    Properties
    {
        _Color ("Color", Color) = (0.25, 0.85, 1, 0.6)
        _Fill ("Fill", Range(0, 1)) = 0.18
        _Ring ("Ring Width", Range(0.005, 0.3)) = 0.08
        _InnerHole ("Inner Hole", Range(0, 0.95)) = 0
        _Glow ("Glow", Float) = 1.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "HoloDisc"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Fill;
                half _Ring;
                half _InnerHole;
                half _Glow;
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
                float r = length(i.uv - 0.5) * 2.0;             // 0 au centre, 1 au bord
                float aa = fwidth(r) * 1.5;
                float inside = 1 - smoothstep(1 - aa, 1, r);
                float hole = smoothstep(_InnerHole - aa, _InnerHole, r);
                float ring = smoothstep(1 - _Ring - aa, 1 - _Ring, r) * inside;
                float grad = lerp(0.6, 1.0, r);                 // plus dense vers le bord
                float scan = 0.85 + 0.15 * sin((i.uv.y + _Time.y * 0.15) * 90.0);
                half a = (_Fill * grad * scan * inside + ring * _Glow) * hole * _Color.a;
                return half4(_Color.rgb, saturate(a));
            }
            ENDHLSL
        }
    }
}
