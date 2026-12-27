// Ombre de l'arme sur le tapis de l'établi : ses pièces écrasées sur ce plan, en noir transparent, une seule fois par point (pochoir).
Shader "VRFPS/FlatShadow"
{
    Properties { _Dark ("Force", Range(0, 1)) = 0.5 }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" "RenderType" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            Stencil { Ref 7 Comp NotEqual Pass Replace }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Plane;   // normale vers le joueur, et distance
                float4 _Slide;   // décalage de l'ombre par mètre de hauteur
                float4 _Ends;    // direction du tapis, et sa demi-longueur visible
                float4 _Middle;
                float _Dark;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float along : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float high = max(0, dot(p, _Plane.xyz) - _Plane.w);
                p += (_Slide.xyz - _Plane.xyz) * high;
                o.along = abs(dot(p - _Middle.xyz, _Ends.xyz)) - _Ends.w;
                o.positionCS = TransformWorldToHClip(p);
                return o;
            }
            half4 frag(Varyings i) : SV_Target { clip(-i.along); return half4(0, 0, 0, _Dark); }
            ENDHLSL
        }
    }
}
