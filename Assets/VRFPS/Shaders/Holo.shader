// Hologramme additif : teinte, lignes de balayage en espace monde, bord lumineux. Stéréo instancié.
Shader "VRFPS/Holo"
{
    Properties
    {
        _Color ("Color", Color) = (0.25, 0.85, 1, 0.55)
        _EdgeGlow ("Edge Glow", Float) = 1.5
        _ScanDensity ("Scanlines per meter", Float) = 220
        _ScanSpeed ("Scan Speed", Float) = 0.08
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Holo"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _EdgeGlow;
                float _ScanDensity;
                float _ScanSpeed;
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
                float3 positionWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 e = min(i.uv, 1 - i.uv);
                float edge = 1 - smoothstep(0, 0.06, min(e.x, e.y));
                float scan = 0.75 + 0.25 * sin((i.positionWS.y + _Time.y * _ScanSpeed) * _ScanDensity * 6.2832);
                half a = saturate(_Color.a * scan * 0.35 + edge * _Color.a * _EdgeGlow);
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
