// Point rouge / holo collimaté : le réticule est dessiné là où la direction œil → fragment
// fait un angle inférieur à son rayon angulaire avec l'axe du viseur. Calculé par œil
// (GetCameraPositionWS en stéréo instancié), donc le réticule reste sur la cible quand la tête bouge.
Shader "VRFPS/ReflexSight"
{
    Properties
    {
        _ReticleColor ("Reticle Color", Color) = (1, 0.12, 0.06, 1)
        _Intensity ("Reticle Intensity", Float) = 3
        _GlassTint ("Glass Tint (alpha = opacity)", Color) = (0.55, 0.75, 1, 0.07)
        _DotRadiusDeg ("Dot Radius (deg)", Float) = 0.1
        _RingRadiusDeg ("Ring Radius (deg, 0 = none)", Float) = 0
        _RingWidthDeg ("Ring Width (deg)", Float) = 0.07
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ReflexSight"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ReticleColor;
                half _Intensity;
                half4 _GlassTint;
                float _DotRadiusDeg;
                float _RingRadiusDeg;
                float _RingWidthDeg;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 axisWS : TEXCOORD1;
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
                o.axisWS = TransformObjectToWorldDir(float3(0, 0, 1));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 viewDir = normalize(i.positionWS - GetCameraPositionWS());
                float3 axis = normalize(i.axisWS);
                // atan2 plutôt qu'acos : précis aux très petits angles.
                float angDeg = degrees(atan2(length(cross(viewDir, axis)), dot(viewDir, axis)));
                float aa = max(fwidth(angDeg), 1e-4);

                float reticle = 1 - smoothstep(_DotRadiusDeg - aa, _DotRadiusDeg + aa, angDeg);
                if (_RingRadiusDeg > 0)
                {
                    float halfW = _RingWidthDeg * 0.5;
                    reticle = max(reticle, 1 - smoothstep(halfW - aa, halfW + aa, abs(angDeg - _RingRadiusDeg)));
                }
                half3 col = lerp(_GlassTint.rgb, _ReticleColor.rgb * _Intensity, reticle);
                return half4(col, max(_GlassTint.a, reticle));
            }
            ENDHLSL
        }
    }
}
