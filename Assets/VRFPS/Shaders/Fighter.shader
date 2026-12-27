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
        [NoScaleOffset] _BandMap ("Place du brassard (rouge) et du pantalon (vert)", 2D) = "black" {}
        _BandColor ("Brassard (alpha 0 : aucun)", Color) = (0, 0, 0, 0)
        _LegColor ("Pantalon (alpha 0 : comme la tenue)", Color) = (0, 0, 0, 0)
        _GearColor ("Gilet et bottes (alpha 0 : d'origine)", Color) = (0, 0, 0, 0)
        [HideInInspector] _Fighter ("Lu par VRFPS/Heat", Float) = 1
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
            TEXTURE2D(_BandMap);
            half4 _GearColor;
            half4 _LegColor;
            half4 _BandColor; // posée par combattant (PlayerBody.Tint)
            inline void InitializeStandardLitSurfaceData(float2 uv, out SurfaceData s)
            {
                s = (SurfaceData)0;
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, uv).rgb;
                half light = dot(c, half3(0.3, 0.59, 0.11));
                c = lerp(c, light * _GearColor.rgb, (1 - m.b) * _GearColor.a);
                half2 places = SAMPLE_TEXTURE2D(_BandMap, sampler_BaseMap, uv).rg;
                half3 dye = lerp(_BaseColor.rgb, _LegColor.rgb, smoothstep(0.4, 0.6, places.g) * _LegColor.a);
                s.albedo = c * lerp(half3(1, 1, 1), dye, m.b);
                // Brassard : le tissu garde ses plis, pas son motif.
                half band = smoothstep(0.35, 0.65, places.r) * _BandColor.a;
                half folds = clamp(light * 2.2, 0.7, 1.15);
                s.albedo = lerp(s.albedo, _BandColor.rgb * folds, band);
                s.alpha = 1;
                s.metallic = m.r * (1 - band);
                s.smoothness = (1 - m.g) * 0.7;
                // Le visage (métal noir, voir tools/combattants_ombre.py) ne renvoie rien, même en plein soleil.
                half hidden = saturate((m.r - 0.6) * 4) * saturate(1 - dot(c, half3(1, 1, 1)) * 12) * (1 - m.b);
                s.albedo *= 1 - hidden;
                s.smoothness *= 1 - hidden;
                s.occlusion = 1 - hidden;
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
