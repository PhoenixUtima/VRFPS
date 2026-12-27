// Tôle d'une voiture abandonnée : sa teinte passée, la poussière, puis la rouille qui la mange. Éclairage standard d'URP.
// Les quatre réglages prennent des places inutilisées de Lit : mêmes propriétés, donc mêmes passes d'ombre et de profondeur, et un seul lot de dessin.
Shader "VRFPS/CarBody"
{
    Properties
    {
        [MainTexture] _BaseMap ("Couleur", 2D) = "white" {}
        [MainColor] _BaseColor ("Teinte", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Force du relief", Float) = 1
        [NoScaleOffset] _MetallicGlossMap ("Métal, ombre, _, brillance", 2D) = "white" {}
        [NoScaleOffset] _RustMap ("Rouille, poussière, grain", 2D) = "gray" {}
        _DetailAlbedoMapScale ("Poussière", Range(0, 1)) = 0.25
        _DetailNormalMapScale ("Rouille (−2 : aucune, 0 : moitié)", Range(-3, 1)) = -2
        _ClearCoatMask ("Décalage des taches", Range(0, 1)) = 0
        _ClearCoatSmoothness ("Décalage des taches, l'autre sens", Range(0, 1)) = 0
        [HideInInspector] _Cutoff ("", Range(0, 1)) = 0.5
        [HideInInspector] _Smoothness ("", Range(0, 1)) = 1
        [HideInInspector] _Metallic ("", Range(0, 1)) = 1
        [HideInInspector] _Cull ("", Float) = 2
        [HideInInspector] _Surface ("", Float) = 0
        [HideInInspector] _ZWrite ("", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit" "IgnoreProjector" = "True" }
        LOD 300
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #define _NORMALMAP 1
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer

            #define InitializeStandardLitSurfaceData LitSurfaceFromUrp
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #undef InitializeStandardLitSurfaceData
            TEXTURE2D(_RustMap); SAMPLER(sampler_RustMap);
            inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
            {
                s = (SurfaceData)0;
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                half4 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv);
                half3 n = SAMPLE_TEXTURE2D(_RustMap, sampler_RustMap, uv + float2(_ClearCoatMask, _ClearCoatSmoothness)).rgb - 0.5;
                half dust = clamp(_DetailAlbedoMapScale + n.g * 2, 0.04, 0.88);
                half eat = n.r * 8 + _DetailNormalMapScale;
                half rust = saturate(eat * 1.6), edge = saturate((eat + 0.45) * 1.6) - rust;
                c = lerp(c, half3(0.523, 0.497, 0.453), dust);
                c *= 1 - 0.30 * edge;                       // la peinture cloque et brunit autour
                c = lerp(c, half3(0.389, 0.261, 0.184) * (1 + 1.3 * n.b), rust);
                s.albedo = c * lerp(0.75, 1, m.g);
                s.alpha = 1;
                s.metallic = m.r * 0.3 * (1 - rust) * (1 - dust);
                s.smoothness = m.a * (1 - rust) * (1 - 0.75 * dust) * 0.75 + 0.08;
                s.occlusion = m.g;
                s.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
            }
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
    FallBack "Universal Render Pipeline/Lit"
}
