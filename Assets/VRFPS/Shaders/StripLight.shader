// Lumière d'une réglette à néon sur le panneau et le mur derrière elle : un voile qui multiplie ce qu'il couvre (éclaire près du tube, assombrit loin).
// Le tube est une ligne, son éclairage se calcule d'un coup : aucune vraie lampe, le même prix au casque et au téléphone.
Shader "VRFPS/StripLight"
{
    Properties
    {
        _Size ("Taille du voile (m)", Vector) = (2, 2, 0, 0)
        _Tube ("Tube : demi-longueur, hauteur depuis le milieu du voile, distance", Vector) = (0.6, 0.5, 0.2, 0)
        _Gain ("Force", Float) = 1.6
        _Low ("Ce qui reste loin du tube", Range(0, 2)) = 0.5
        _Level ("Le tube, là", Range(0, 1.2)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+500" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Blend DstColor SrcColor, Zero One
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Size, _Tube;
                float _Gain, _Low, _Level;
            CBUFFER_END
            struct In { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 at : SV_POSITION; float2 p : TEXCOORD0; float2 uv : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            Out vert(In v)
            {
                Out o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.at = TransformObjectToHClip(v.at.xyz);
                o.uv = v.uv;
                o.p = (v.uv - 0.5) * _Size.xy - float2(0, _Tube.y);
                return o;
            }
            float Arm(float u, float d2) { return u / (d2 * sqrt(d2 + u * u)); }
            float Lit(float2 p) { float d2 = p.y * p.y + _Tube.z * _Tube.z; return Arm(p.x + _Tube.x, d2) - Arm(p.x - _Tube.x, d2); }
            half4 frag(Out i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float e = Lit(i.p) / Lit(float2(0, -0.16));
                // La tôle arrête ce qui monterait ; un peu de lumière déborde quand même sur le mur.
                e *= lerp(0.10, 1, smoothstep(0.09, -0.05, i.p.y));
                float2 edge = 1 - abs(i.uv * 2 - 1);
                float inside = smoothstep(0, 0.34, edge.x) * smoothstep(0, 0.30, edge.y);
                float glow = min(_Gain * e, 1.9) * _Level;
                half3 m = lerp(half3(1, 1, 1), _Low + glow * half3(1.0, 0.965, 0.80), inside);
                return half4(m * 0.5, 1);
            }
            ENDHLSL
        }
    }
}
