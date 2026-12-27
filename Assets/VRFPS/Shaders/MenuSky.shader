// Ciel de l'accueil : deux panoramas en fondu (mêmes réglages que SkyPhoto, sans brume ni nuages mobiles).
Shader "VRFPS/MenuSky"
{
    Properties
    {
        [NoScaleOffset] _From ("Ciel", 2D) = "grey" {}
        [NoScaleOffset] _To ("Ciel suivant", 2D) = "grey" {}
        _FromSet ("Exposition, rotation, plafond, couleur", Vector) = (1, 0, 24, 1)
        _ToSet ("Exposition, rotation, plafond, couleur", Vector) = (1, 0, 24, 1)
        _Mix ("Fondu", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_From); TEXTURE2D(_To); SAMPLER(sampler_From);
            CBUFFER_START(UnityPerMaterial)
                float4 _FromSet, _ToSet;
                half _Mix;
            CBUFFER_END
            half _HideoutDim; // devant la télévision, la pièce s'éteint (ScreenGlow)
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings Vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.dir = i.positionOS.xyz;
                return o;
            }
            float2 Place(float3 d, float turn)
            {
                float2 uv = float2(0.5 - (atan2(d.z, d.x) + turn * (PI / 180.0)) / (2.0 * PI), 1.0 - acos(clamp(d.y, -1.0, 1.0)) / PI);
                return float2(frac(uv.x), max(uv.y, 0.502));
            }
            float3 Dose(float3 c, float4 set)
            {
                c = min(c, set.z) * set.x;
                return lerp(dot(c, float3(0.3, 0.59, 0.11)).xxx, c, set.w);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float3 c = Dose(SAMPLE_TEXTURE2D_LOD(_From, sampler_From, Place(d, _FromSet.y), 0).rgb, _FromSet);
                if (_Mix > 0.0) c = lerp(c, Dose(SAMPLE_TEXTURE2D_LOD(_To, sampler_From, Place(d, _ToSet.y), 0).rgb, _ToSet), _Mix);
                return half4(c * (1.0 - _HideoutDim) * lerp(0.12, 1.0, smoothstep(-0.12, 0.0, d.y)), 1); // sous l'horizon : le sol, pas un ciel étiré
            }
            ENDHLSL
        }
    }
}
