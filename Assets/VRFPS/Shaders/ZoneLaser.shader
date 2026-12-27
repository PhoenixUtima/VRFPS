// Trait de laser rouge autour de la partie de l'arme choisie à l'établi : la partie redessinée un peu plus grande, vue par l'intérieur, ne dépasse
// que sur son contour ; là où elle touche une autre partie, un trait est tiré sur l'arme elle-même.
Shader "VRFPS/ZoneLaser"
{
    Properties
    {
        _Cuts ("Fin de crosse, début de l'avant", Vector) = (-0.1, 0.15, 0, 0)
        _Whole ("Zone imposée (chargeur : 3)", Float) = -1
        _Zone ("Zone entourée", Float) = 1
        _Wide ("Largeur du trait (m)", Float) = 0.0022
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "WeaponZones.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Cuts;
            float4x4 _ToWeapon;
            float _Whole, _Zone, _Wide;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

        Varyings swollen(Attributes v, float by)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            float3 world = TransformObjectToWorld(v.positionOS.xyz);
            o.at = mul(_ToWeapon, float4(world, 1)).xyz;
            o.positionCS = TransformWorldToHClip(world + TransformObjectToWorldNormal(v.normalOS) * by);
            return o;
        }
        bool mine(float3 at) { return abs(weaponZone(at, _Cuts.xy, _Whole) - _Zone) < 0.5; }
        ENDHLSL

        Pass
        {
            Name "Contour"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            Varyings vert(Attributes v) { return swollen(v, _Wide); }
            half4 frag(Varyings i) : SV_Target { clip(mine(i.at) ? 1 : -1); return half4(1.35, 0.045, 0.02, 1); }
            ENDHLSL
        }
        Pass
        {
            Name "Trait"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Back
            ZWrite Off
            Offset -2, -2
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            Varyings vert(Attributes v) { return swollen(v, 0); }
            half4 frag(Varyings i) : SV_Target
            {
                const float w = 0.0011;
                bool edge = !mine(i.at + float3(0, 0, w)) || !mine(i.at - float3(0, 0, w)) || !mine(i.at + float3(0, w, 0));
                clip(mine(i.at) && edge ? 1 : -1);
                return half4(1.35, 0.045, 0.02, 1);
            }
            ENDHLSL
        }
    }
}
