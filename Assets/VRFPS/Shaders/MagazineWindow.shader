// Bande transparente d'un chargeur : les balles qui restent, empilées sous le haut, puis la planchette et le ressort.
// uv.y compte les balles depuis le haut (une rangée = une balle) ; uv.x va du dos (0) vers la pointe (1).
Shader "VRFPS/MagazineWindow"
{
    Properties
    {
        _Rounds ("Balles", Float) = 999
        _Case ("Étui", Color) = (0.78, 0.56, 0.24, 1)
        _Smoke ("Matière fumée", Color) = (0.62, 0.60, 0.55, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _Case, _Smoke;
            float _Rounds;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; half3 d : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n);
                o.d = TransformObjectToWorldDir(i.t.xyz); // vers le bas de la bande
                o.uv = i.uv;
                o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float row = floor(i.uv.y);
                half y = (i.uv.y - row) * 2 - 1, blur = saturate(fwidth(i.uv.y) * 1.2);
                bool full = i.uv.y < _Rounds, plate = !full && i.uv.y < _Rounds + 0.8;
                half near = 1 - fmod(row, 2) * 0.28; // un rang sur deux est plus au fond
                half bulge = lerp(saturate(1 - y * y * 1.12), 0.55, blur);
                half3 albedo, n = normalize(i.n);
                half shine = 0;
                if (full)
                {
                    albedo = lerp(_Case.rgb, half3(0.62, 0.30, 0.16), smoothstep(0.80, 0.84, i.uv.x)) * near * (0.16 + 0.84 * sqrt(bulge));
                    n = normalize(n + normalize(i.d) * y * 0.75 * (1 - blur));
                    shine = near * bulge;
                }
                else if (plate) albedo = half3(0.06, 0.06, 0.065);
                else // ressort : un trait en zigzag, sur le noir
                {
                    half z = abs(frac(i.uv.y * 0.5) * 2 - 1), line_ = 1 - smoothstep(0.08, 0.16, abs(z - i.uv.x));
                    albedo = lerp(half3(0.018, 0.018, 0.02), half3(0.16, 0.16, 0.17), line_ * (1 - blur));
                }
                half2 e = min(i.uv.x, 1 - i.uv.x);
                albedo *= _Smoke.rgb * smoothstep(0.0, 0.10, e.x);
                half3 view = GetWorldSpaceNormalizeViewDir(i.w), light = SampleSH(n);
                half4 sc = TransformWorldToShadowCoord(i.w);
                Light m = GetMainLight(sc);
                half3 sun = m.color * m.shadowAttenuation;
                light += sun * saturate(dot(n, m.direction));
                half3 spec = sun * pow(saturate(dot(n, normalize(m.direction + view))), 40) * shine * 0.35;
                spec += sun * pow(saturate(dot(normalize(i.n), normalize(m.direction + view))), 160) * 0.25; // reflet du plastique
            #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.w;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.p);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light a = GetAdditionalLight(lightIndex, i.w);
                    light += a.color * a.distanceAttenuation * saturate(dot(n, a.direction));
                LIGHT_LOOP_END
            #endif
                return half4(MixFog(albedo * light + spec, i.fog), 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
