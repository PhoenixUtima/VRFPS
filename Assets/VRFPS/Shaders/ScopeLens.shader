// Lentille de lunette (oculaire, ou objectif quand on regarde à l'envers). Affiche l'image de la caméra
// de lunette (_ScopeTex) en image fixe dans le disque de la lentille : pas d'ombre ni de décalage selon
// la position de l'œil (choix de l'utilisateur : visée plus simple). Léger assombrissement du bord.
// Masque par œil (sans décalage d'image) : l'œil qui n'est pas dans l'axe (à plus de _EyeMaskRadius sur le côté,
// l'autre œil en VR) voit la lentille noire, sinon les deux yeux fixent une image collée à 8 cm (diplopie).
// Seulement sur l'oculaire : seule la lunette grossit, quand on vise dans l'axe (choix de l'utilisateur).
// _ShowReticle : réticule « duplex » (oculaire) ou non (objectif).
Shader "VRFPS/ScopeLens"
{
    Properties
    {
        [NoScaleOffset] _ScopeTex ("Scope Image", 2D) = "black" {}
        _Active ("Active", Float) = 0
        _ShowReticle ("Show Reticle", Float) = 1
        _EyeRelief ("Eye Relief (m)", Float) = 0.08
        _ReliefTol ("Eye Relief Tolerance (m)", Float) = 0.04
        _EyeRadius ("Eye Box Radius (m)", Float) = 0.015
        _ImageShift ("Image Shift per Eye Box", Float) = 0.15
        _ShadowShift ("Shadow Shift per Eye Box", Float) = 0.6
        _EyeMaskRadius ("Eye Mask Radius (m)", Float) = 0.025
        _ReticleColor ("Reticle Color", Color) = (0, 0, 0, 1)
        _LineWidth ("Reticle Line Half Width (lens units)", Float) = 0.004
        _IdleColor ("Inactive Glass Color", Color) = (0.02, 0.03, 0.05, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ScopeLens"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ScopeTex);
            SAMPLER(sampler_ScopeTex);

            CBUFFER_START(UnityPerMaterial)
                float _Active;
                float _ShowReticle;
                float _EyeRelief;
                float _ReliefTol;
                float _EyeRadius;
                float _ImageShift;
                float _ShadowShift;
                float _EyeMaskRadius;
                half4 _ReticleColor;
                float _LineWidth;
                half4 _IdleColor;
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

            float Band(float x, float halfWidth)
            {
                float aa = max(fwidth(x), 1e-5);
                return 1 - smoothstep(halfWidth - aa, halfWidth + aa, abs(x));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv * 2 - 1;             // disque de la lentille, rayon 1
                if (dot(p, p) > 1) discard;

                // Image fixe, bord légèrement assombri.
                float vis = 1 - 0.55 * smoothstep(0.82, 1.0, length(p));

                // Écart latéral de cet œil à l'axe de la lentille (par œil en stéréo instanciée).
                float3 d = GetCameraPositionWS() - TransformObjectToWorld(float3(0, 0, 0));
                float3 right = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                float3 up = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float lat = length(float2(dot(d, right), dot(d, up)));
                // Oculaire seulement (_ShowReticle = 1) : l'objectif (dézoom) se regarde de loin, avec les deux yeux.
                vis *= 1 - step(0.5, _ShowReticle) * smoothstep(_EyeMaskRadius * 0.75, _EyeMaskRadius, lat);
                float2 q = p;
                half3 img = _Active > 0.5
                    ? SAMPLE_TEXTURE2D(_ScopeTex, sampler_ScopeTex, q * 0.5 + 0.5).rgb
                    : _IdleColor.rgb;

                // Réticule « duplex » : croix fine au centre, épaississements vers le bord.
                float thick = _LineWidth * 3.5;
                float reticle = max(Band(q.y, _LineWidth), Band(q.x, _LineWidth));
                reticle = max(reticle, Band(q.y, thick) * step(0.45, abs(q.x)));
                reticle = max(reticle, Band(q.x, thick) * step(0.45, abs(q.y)));
                half3 col = lerp(img, _ReticleColor.rgb, reticle * _ReticleColor.a * step(0.5, _ShowReticle) * step(0.5, _Active));
                return half4(col * vis, 1);
            }
            ENDHLSL
        }
    }
}
