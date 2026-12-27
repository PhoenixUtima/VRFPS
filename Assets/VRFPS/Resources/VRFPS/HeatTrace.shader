// Traces tièdes sur le décor (semelles, impacts), dessinées par HeatTraces dans l'image thermique seulement : un peu de chaleur en plus de ce qui est
// dessous. Les refroidir ne coûte rien au jeu : chaque sommet porte sa naissance, sa durée et sa force. Même calcul que HeatMarks.Left.
Shader "VRFPS/HeatTrace"
{
    Properties { _Now ("Heure", Float) = 0 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "HeatTrace"
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Now;
            CBUFFER_END
            struct Attributes { float3 positionWS : POSITION; float4 uv : TEXCOORD0; float4 life : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 uv : TEXCOORD0; half heat : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float age = (_Now - v.life.x) / max(v.life.y, 1e-3);
                o.heat = age < 0 || age >= 1 ? 0 : v.life.z * exp(-2.5 * age) * (1 - age);
                o.positionCS = o.heat > 0.002 ? TransformWorldToHClip(v.positionWS) : float4(2, 2, 2, 1);
                o.uv = v.uv.xyz;
                return o;
            }

            half Blob(float2 p, float2 at, float2 size) { return 1 - smoothstep(0.35, 1, length((p - at) / size)); }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv.xy;
                // Semelle : l'avant du pied appuie le plus, puis le talon, à peine le milieu.
                half sole = max(max(Blob(p, float2(0, 0.40), float2(0.95, 0.60)), Blob(p, float2(0, -0.62), float2(0.78, 0.38)) * 0.9), Blob(p, float2(0, -0.1), float2(0.6, 0.75)) * 0.45);
                half spot = 1 - smoothstep(0, 1, length(p));
                half t = i.heat * (i.uv.z > 0.5 ? sole : spot * spot);
                return half4(t, t, t, 0);
            }
            ENDHLSL
        }
    }
}
