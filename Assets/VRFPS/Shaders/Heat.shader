// Matériau de remplacement du renderer thermique (URP_Thermal, passe RenderObjects) : chaleur 0 (froid) → 1 (corps)
// écrite en niveaux de gris, sans éclairage ni ombres. Chaleur = max(chaleur ambiante, _Heat du bloc de propriétés
// posé par HeatSource / PlayerHeat). Ambiante : surfaces tournées vers le ciel plus chaudes le jour (_VRFPS_Darkness,
// heure de la journée), léger relief selon l'angle de vue pour lire les formes.
Shader "VRFPS/Heat"
{
    Properties
    {
        _Heat ("Heat (0..1)", Float) = 0
        _AmbientNight ("Ambient Heat at Night", Float) = 0.1
        _AmbientDay ("Ambient Heat, Sunlit Ground", Float) = 0.35
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Heat"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Heat;
                float _AmbientNight;
                float _AmbientDay;
            CBUFFER_END
            float _VRFPS_Darkness;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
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
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 toEye = normalize(GetCameraPositionWS() - i.positionWS);
                float sun = saturate(1 - _VRFPS_Darkness) * saturate(n.y);
                float ambient = lerp(_AmbientNight, _AmbientDay, sun);
                float t = max(ambient, _Heat);
                t *= lerp(0.85, 1.0, saturate(dot(n, toEye)));
                return half4(t, t, t, 1);
            }
            ENDHLSL
        }
    }
}
