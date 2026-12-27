// Image infrarouge de la lunette thermique (URP_Thermal, passes Heat et HeatGlass) : ce shader remplace celui de chaque matière, dont il garde les
// textures et les réglages. Sortie : température apparente, 0 (froid) à 1 (peau), sans éclairage ni ombres.
// Un corps chaud (_Heat du bloc de propriétés posé par HeatSource / PlayerHeat) l'emporte. Le décor se devine de sa matière, comme en vrai :
//  - sombre et face au soleil : chaud ; clair ou à l'ombre : moins ; la nuit, route et murs rendent la chaleur du jour, ce qui regarde le ciel la perd ;
//  - végétation : à la température de l'air ; métal nu : miroir, il montre surtout le ciel froid ; vitre : opaque, presque unie.
// Une propriété absente de la matière d'origine vaut 0 ou la valeur par défaut d'ici. _Cutoff en profite : une matière qui n'en a pas (texte, laser,
// halo, flammes) n'est pas dessinée. Sans rang écrit dans la matière, Unity la range en effet ici parmi les opaques, celui de ce shader.
Shader "VRFPS/Heat"
{
    Properties
    {
        [MainTexture] _BaseMap ("Couleur", 2D) = "white" {}
        [MainColor] _BaseColor ("Teinte", Color) = (0.5, 0.5, 0.5, 1)
        [NoScaleOffset] _MetallicGlossMap ("Métal", 2D) = "white" {}
        _Heat ("Heat (0..1)", Float) = 0
        _Metallic ("Métal", Float) = 0
        _Smoothness ("Poli", Float) = 0
        _AlphaClip ("Découpe", Float) = 0
        _Cutoff ("Seuil", Float) = -1
        _Fighter ("Combattant", Float) = 0
        _Cull ("", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_MetallicGlossMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Heat;
            half _Metallic;
            half _Smoothness;
            half _AlphaClip;
            half _Cutoff;
            half _Fighter;
        CBUFFER_END
        float _VRFPS_Darkness;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 normalWS : TEXCOORD0;
            float3 positionWS : TEXCOORD1;
            float2 uv : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
            o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(v.normalOS);
            o.uv = v.uv * _BaseMap_ST.xy + _BaseMap_ST.zw;
            return o;
        }

        // Ciel vu dans une surface polie : froid en haut, à la température de l'air vers l'horizon et le sol.
        half Mirrored(half up, half air) { return lerp(air, 0.03, saturate(up * 1.6 + 0.15)); }

        half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
        {
            clip(_Cutoff - 0.001);
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
            if (_AlphaClip > 0.5) clip(c.a * _BaseColor.a - _Cutoff);
            half3 m = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_BaseMap, i.uv).rgb;
            half3 n = normalize(i.normalWS) * (front ? 1 : -1);
            float3 way = i.positionWS - GetCameraPositionWS();
            float far = length(way);
            way /= far;
            half facing = saturate(-dot(n, way));
            half light = dot(c.rgb, half3(0.3, 0.59, 0.11));
            half day = saturate(1 - _VRFPS_Darkness);
            half t;
            if (_Heat > 0.05)
            {
                half skin = 1;
                if (_Fighter > 0.5)
                {
                    // Visage (métal noir dans la matière) : peau. Tissu : la chaleur passe, moins dans les plis. Gilet, casque, bottes : bien moins.
                    half face = saturate((m.r - 0.45) * 4) * saturate(1.7 - dot(c.rgb, half3(1, 1, 1)) * 5) * (1 - m.b);
                    half worn = lerp(0.62, 0.80, m.b) + (light - 0.2) * 0.18;
                    skin = lerp(worn, 1, face);
                }
                t = _Heat * skin * lerp(0.86, 1.0, facing);
            }
            else
            {
                half3 albedo = c.rgb * _BaseColor.rgb;
                half lum = dot(albedo, half3(0.3, 0.59, 0.11));
                half air = lerp(0.13, 0.25, day), dark = 1 - sqrt(saturate(lum));
                half sun = saturate(dot(n, normalize(_MainLightPosition.xyz))) * day;
                t = air + sun * (0.06 + 0.24 * dark) + (1 - day) * (0.05 * dark + 0.035 * (1 - abs(n.y))) - 0.045 * saturate(n.y) * (1 - day);
                // Taches lentes, d'un pan à l'autre, puis le grain de la matière.
                float3 p = i.positionWS * 0.55;
                t += 0.018 * sin(p.x + 1.7 * sin(p.z * 0.6)) * sin(p.z * 0.9 + p.y * 1.3);
                t *= 1 + (0.45 - sqrt(saturate(light))) * 0.30;
                half green = saturate((albedo.g - max(albedo.r, albedo.b)) * 14);
                t = lerp(t, air + 0.02 * (1 - facing) + (sqrt(saturate(light)) - 0.4) * 0.08, green * 0.8);
                half3 back = reflect(way, n);
                half metal = saturate(_Metallic * m.r);
                t = lerp(t, Mirrored(back.y, air), metal * 0.65);
                half glass = saturate((_Smoothness - 0.85) * 20) * (1 - metal) * (m.r > 0.99);
                t = lerp(t, Mirrored(back.y, air + 0.03), glass * (0.25 + 0.6 * pow(1 - facing, 3)));
                t *= lerp(0.93, 1.0, facing);
            }
            // L'air entre deux : au loin, tout tend vers sa température.
            t = lerp(t, lerp(0.12, 0.22, day), 1 - exp(-far / 1400));
            return half4(t, t, t, 1);
        }
        ENDHLSL
        Pass
        {
            Name "Heat"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            ENDHLSL
        }
    }
}
