// Lentille de lunette (oculaire). Affiche l'image de la caméra
// de lunette (_ScopeTex) en image fixe dans le disque de la lentille : pas d'ombre ni de décalage selon
// la position de l'œil (choix de l'utilisateur : visée plus simple). Léger assombrissement du bord.
// Masque par œil (sans décalage d'image) : l'œil qui n'est pas dans l'axe (à plus de _EyeMaskRadius sur le côté,
// l'autre œil en VR) voit la lentille noire, sinon les deux yeux fixent une image collée à 8 cm (diplopie).
// Seule la lunette grossit, quand on vise dans l'axe (choix de l'utilisateur).
// Réticule « duplex ».
// _Mode 1 = vision nocturne : luminance × gain automatique (luminance moyenne lue dans le dernier mipmap), halo des
// lumières (mipmap flou), grain animé, phosphore vert ou blanc (_Palette). _Mode 2 = thermique : l'image filmée par le
// renderer de chaleur porte la chaleur dans le rouge ; léger flou (mipmap 1), bruit, blanc-chaud ou noir-chaud (_Palette).
// _ScopeMips (bloc de propriétés, ScopeCamera) = nombre de mipmaps - 1.
Shader "VRFPS/ScopeLens"
{
    Properties
    {
        [NoScaleOffset] _ScopeTex ("Scope Image", 2D) = "black" {}
        _Active ("Active", Float) = 0
        _EyeRelief ("Eye Relief (m)", Float) = 0.08
        _ReliefTol ("Eye Relief Tolerance (m)", Float) = 0.04
        _EyeRadius ("Eye Box Radius (m)", Float) = 0.015
        _ImageShift ("Image Shift per Eye Box", Float) = 0.15
        _ShadowShift ("Shadow Shift per Eye Box", Float) = 0.6
        _EyeMaskRadius ("Eye Mask Radius (m)", Float) = 0.025
        _ReticleColor ("Reticle Color", Color) = (0, 0, 0, 1)
        _LineWidth ("Reticle Line Half Width (lens units)", Float) = 0.004
        _IdleColor ("Inactive Glass Color", Color) = (0.02, 0.03, 0.05, 1)
        _Mode ("Mode (0 scope, 1 night vision, 2 thermal)", Float) = 0
        _Palette ("Palette (NV: 0 green, 1 white; thermal: 0 white-hot, 1 black-hot)", Float) = 0
        _NvTarget ("NV Target Luminance", Float) = 0.35
        _GainMin ("NV Min Gain", Float) = 1.5
        _GainMax ("NV Max Gain", Float) = 30
        _HaloStrength ("NV Halo Strength", Float) = 0.6
        _GrainAmount ("Grain Amount", Float) = 0.12
        _ScopeMips ("Scope Texture Mip Count - 1", Float) = 0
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
                float _EyeRelief;
                float _ReliefTol;
                float _EyeRadius;
                float _ImageShift;
                float _ShadowShift;
                float _EyeMaskRadius;
                half4 _ReticleColor;
                float _LineWidth;
                half4 _IdleColor;
                float _Mode;
                float _Palette;
                float _NvTarget;
                float _GainMin;
                float _GainMax;
                float _HaloStrength;
                float _GrainAmount;
                float _ScopeMips;
            CBUFFER_END

            static const half3 LumW = half3(0.2126, 0.7152, 0.0722);

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half3 SampleLod(float2 uv, float lod) { return SAMPLE_TEXTURE2D_LOD(_ScopeTex, sampler_ScopeTex, uv, lod).rgb; }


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
                vis *= 1 - smoothstep(_EyeMaskRadius * 0.75, _EyeMaskRadius, lat);
                float2 q = p;
                float2 uv = q * 0.5 + 0.5;
                half3 img = _Active > 0.5
                    ? SAMPLE_TEXTURE2D(_ScopeTex, sampler_ScopeTex, uv).rgb
                    : _IdleColor.rgb;
                if (_Active > 0.5 && _Mode > 0.5)
                {
                    float noise = Hash(floor(uv * 256) + floor(_Time.y * 30) * float2(17.0, 31.0)) - 0.5;
                    if (_Mode < 1.5)
                    {
                        // Vision nocturne.
                        float avg = max(dot(SampleLod(float2(0.5, 0.5), _ScopeMips), LumW), 1e-4);
                        float gain = clamp(_NvTarget / avg, _GainMin, _GainMax);
                        float l = dot(img, LumW) * gain;
                        l += max(0, dot(SampleLod(uv, min(4, _ScopeMips)), LumW) * gain - 1) * _HaloStrength;
                        l = saturate(l + noise * _GrainAmount);
                        half3 phosphor = _Palette > 0.5 ? half3(0.85, 0.93, 1.0) : half3(0.3, 1.0, 0.4);
                        img = l * phosphor;
                    }
                    else
                    {
                        // Thermique.
                        float t = lerp(img.r, SampleLod(uv, min(1, _ScopeMips)).r, 0.5);
                        t = saturate(t + noise * _GrainAmount * 0.5);
                        if (_Palette > 0.5) t = 1 - t;
                        img = t * half3(1.0, 0.98, 0.94);
                    }
                }

                // Réticule « duplex » : croix fine au centre, épaississements vers le bord.
                float thick = _LineWidth * 3.5;
                float reticle = max(Band(q.y, _LineWidth), Band(q.x, _LineWidth));
                reticle = max(reticle, Band(q.y, thick) * step(0.45, abs(q.x)));
                reticle = max(reticle, Band(q.x, thick) * step(0.45, abs(q.y)));
                half3 col = lerp(img, _ReticleColor.rgb, reticle * _ReticleColor.a * step(0.5, _Active));
                return half4(col * vis, 1);
            }
            ENDHLSL
        }
    }
}
