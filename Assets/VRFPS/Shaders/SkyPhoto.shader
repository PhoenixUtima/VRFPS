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

            float _VRFPS_SkyGrey; // 0 : la photo telle quelle
            float4 _VRFPS_Clouds; // vent (xy), vitesse des nuages (z), 0 : ciel immobile

            float3 Photo(float3 d)
            {
                float2 uv = float2(0.5 - (atan2(d.z, d.x) + _Rotation * (PI / 180.0)) / (2.0 * PI), 1.0 - acos(clamp(d.y, -1.0, 1.0)) / PI);
                uv.x = frac(uv.x);
                uv.y = max(uv.y, 0.502);
                // Niveau 0 imposé : la couture du panorama ne choisit pas une petite image.
                return min(SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).rgb, _Max);
            }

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
                float3 c;
                float still = smoothstep(0.90, 0.985, dot(d, _MainLightPosition.xyz)); // le soleil, lui, ne bouge pas
                if (_VRFPS_Clouds.z > 0.0 && d.y > 0.005 && still < 0.999)
                {
                    // Les nuages glissent sur un plafond plat, dans le sens du vent. Deux passages décalés se relaient en fondu : la photo n'a pas de suite.
                    float t = _Time.y * _VRFPS_Clouds.z;
                    float a = frac(t), b = frac(t + 0.5);
                    float3 slide = float3(_VRFPS_Clouds.x, 0.0, _VRFPS_Clouds.y) * (d.y + 0.05) * (1.0 - still);
                    c = lerp(Photo(normalize(d - slide * (a - 0.5))), Photo(normalize(d - slide * (b - 0.5))), abs(2.0 * a - 1.0));
                }
                else c = Photo(d);
                c *= _Exposure * _Tint.rgb;
                c = lerp(c, dot(c, float3(0.3, 0.59, 0.11)) * float3(0.94, 1.0, 1.05), _VRFPS_SkyGrey);
                // Vu par la sonde de reflets (image carrée de 90 degrés), le soleil est plafonné : il piquait de points blancs chaque arête peinte.
                if (abs(unity_CameraProjection._m00) > 0.999 && abs(unity_CameraProjection._m00) < 1.001 && abs(abs(unity_CameraProjection._m11) - 1.0) < 0.001) c = min(c, 1.6);
                float haze = 1.0 - smoothstep(0.0, max(_Haze, 1e-3), d.y);
                return half4(lerp(c, unity_FogColor.rgb, haze * haze), 1);
            }
            ENDHLSL
        }
    }
}
