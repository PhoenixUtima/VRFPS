// Le dehors de l'accueil : deux photos en fondu, et une lueur de combat au ras de l'horizon.
Shader "VRFPS/MenuOutside"
{
    Properties
    {
        [NoScaleOffset] _From ("Vue", 2D) = "grey" {}
        [NoScaleOffset] _To ("Vue suivante", 2D) = "grey" {}
        _Mix ("Fondu", Range(0, 1)) = 0
        _Flash ("Lueur : place (0 à 1), force", Vector) = (0.5, 0.5, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+600" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            // Dessinée après le ciel, et fondue dedans en haut et sur les côtés : le bord de la photo ne se voit pas.
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_From); TEXTURE2D(_To); SAMPLER(sampler_From);
            CBUFFER_START(UnityPerMaterial)
                float4 _Flash;
                half _Mix;
            CBUFFER_END
            half _HideoutDim; // devant la télévision, la pièce s'éteint (ScreenGlow)
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half3 c = SAMPLE_TEXTURE2D(_From, sampler_From, i.uv).rgb;
                c = lerp(c, SAMPLE_TEXTURE2D(_To, sampler_From, i.uv).rgb, _Mix);
                float2 d = (i.uv - _Flash.xy) * float2(7.0, 11.0);
                c += half3(1.0, 0.62, 0.30) * _Flash.z * exp(-dot(d, d)) * (0.25 + c); // le ciel et les façades la renvoient
                float2 rim = min(i.uv.x, 1.0 - i.uv.x) * float2(12.0, 0.0) + float2(0.0, (1.0 - i.uv.y) * 5.0);
                return half4(c * (1.0 - _HideoutDim), smoothstep(0.0, 1.0, saturate(rim.x)) * smoothstep(0.0, 1.0, saturate(rim.y)));
            }
            ENDHLSL
        }
    }
}
