// Combattant : éclairage standard d'URP, mais la couleur de la tenue (_BaseColor) ne teinte que le tissu.
// _MetallicGlossMap : R métal, G rugosité, B part de tissu.
Shader "VRFPS/Fighter"
{
    Properties
    {
        [MainTexture] _BaseMap ("Couleur", 2D) = "white" {}
        [MainColor] _BaseColor ("Tenue", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _BumpMap ("Relief", 2D) = "bump" {}
        _BumpScale ("Force du relief", Float) = 1
        [NoScaleOffset] _MetallicGlossMap ("Métal, rugosité, tissu", 2D) = "black" {}
        [HideInInspector] _Cutoff ("", Range(0, 1)) = 0.5
        [HideInInspector] _Smoothness ("", Range(0, 1)) = 1
        [HideInInspector] _Metallic ("", Range(0, 1)) = 1
        [HideInInspector] _Cull ("", Float) = 0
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
            Cull Off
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

            // Mêmes propriétés que Lit (donc mêmes passes d'ombre et de profondeur) ; seule la lecture de la matière change.
            #define InitializeStandardLitSurfaceData LitSurfaceFromUrp
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #undef InitializeStandardLitSurfaceData
            inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
            {
                s = (SurfaceData)0;
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv).rgb;
                s.albedo = c * lerp(half3(1, 1, 1), _BaseColor.rgb, m.b);
                s.alpha = 1;
                s.metallic = m.r;
                s.smoothness = (1 - m.g) * 0.7;
                s.occlusion = 1;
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
