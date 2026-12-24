// Ciel photographié (panorama HDR). L'horizon se fond dans la brume de la scène, et sous l'horizon il n'y a que la brume : le lointain et le ciel se rejoignent.
Shader "VRFPS/SkyPhoto"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Panorama", 2D) = "grey" {}
        _Exposure ("Exposition", Range(0, 8)) = 1
        _Rotation ("Rotation", Range(0, 360)) = 0
        _Max ("Plafond (soleil)", Float) = 24
        _Haze ("Hauteur de brume", Range(0, 0.5)) = 0.12
        _Tint ("Teinte", Color) = (1, 1, 1, 1)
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

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Tint;
                float _Exposure, _Rotation, _Max, _Haze;
            CBUFFER_END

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

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 d = normalize(i.dir);
                float2 uv = float2(0.5 - (atan2(d.z, d.x) + _Rotation * (PI / 180.0)) / (2.0 * PI), 1.0 - acos(clamp(d.y, -1.0, 1.0)) / PI);
                uv.x = frac(uv.x);
                uv.y = max(uv.y, 0.502);
                // Niveau 0 imposé : la couture du panorama ne choisit pas une petite image.
                float3 c = min(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb, _Max) * _Exposure * _Tint.rgb;
                float haze = 1.0 - smoothstep(0.0, max(_Haze, 1e-3), d.y);
                return half4(lerp(c, unity_FogColor.rgb, haze * haze), 1);
            }
            ENDHLSL
        }
    }
}
