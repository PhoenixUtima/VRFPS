// Bande transparente d'un chargeur : les balles qui restent, empilées sous le haut, puis la planchette et le ressort.
// uv.y compte les balles depuis le haut, en quinconce : la balle k est centrée en k + 1 et large de 2. uv.x : travers de la bande.
// uv.z : parité des balles qui sont devant, vues de ce flanc ; 2 : culots vus de derrière (tambour).
Shader "VRFPS/MagazineWindow"
{
    Properties
    {
        [HideInInspector] _Cutoff ("Vu par VRFPS/Heat", Float) = 0.5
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
            struct A { float4 p : POSITION; float3 n : NORMAL; float4 t : TANGENT; float3 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 uv : TEXCOORD0; float3 w : TEXCOORD1; half3 n : TEXCOORD2; half3 d : TEXCOORD3; half fog : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };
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
                float v = i.uv.y, par = i.uv.z > 0.5 && i.uv.z < 1.5 ? 1 : 0;
                half blur = saturate(fwidth(v) * 0.9);
                // La plus proche de ce flanc, et celle de l'autre colonne, au fond, dans le creux.
                float front_ = 2 * floor((v - par) * 0.5) + par, back_ = 2 * floor((v - 1 + par) * 0.5) + 1 - par;
                half yf = v - front_ - 1, yb = v - back_ - 1, y = 0, depth_ = 1;
                bool hasFront = front_ >= 0 && front_ < _Rounds, hasBack = back_ >= 0 && back_ < _Rounds, full = false;
                half3 albedo, n = normalize(i.n);
                half shine = 0;
                if (i.uv.z > 1.5)
                {
                    // Culots : deux rangs de disques, avec leur amorce.
                    half2 f = half2((i.uv.x - 0.5) * 1.9 + 0.42, yf), g = half2((i.uv.x - 0.5) * 1.9 - 0.42, yb);
                    half rf = length(f), rb = length(g), r = 2;
                    if (hasFront && rf < 0.98) { full = true; r = rf; }
                    else if (hasBack && rb < 0.98) { full = true; r = rb; }
                    half ring = lerp(smoothstep(0.98, 0.86, r) * (1 - 0.5 * smoothstep(0.05, 0.0, abs(r - 0.42))), 0.7, blur);
                    albedo = full ? _Case.rgb * ring : half3(0.02, 0.02, 0.022);
                    shine = full ? 0.5 * ring : 0;
                }
                else
                {
                    if (hasFront && abs(yf) < 0.90) { full = true; y = yf / 0.90; }
                    else if (hasBack) { full = true; y = yb; depth_ = 0.34; }
                    if (full)
                    {
                        half bulge = lerp(saturate(1 - y * y), 0.6, blur);
                        albedo = _Case.rgb * depth_ * (0.16 + 0.84 * sqrt(bulge));
                        n = normalize(n + normalize(i.d) * y * 0.75 * (1 - blur));
                        shine = depth_ * bulge;
                    }
                    else if (v < _Rounds + 2.2) albedo = half3(0.06, 0.06, 0.065); // planchette
                    else // ressort : un trait en zigzag, sur le noir
                    {
                        half z = abs(frac(v * 0.35) * 2 - 1), line_ = 1 - smoothstep(0.10, 0.22, abs(z - i.uv.x));
                        albedo = lerp(half3(0.018, 0.018, 0.02), half3(0.16, 0.16, 0.17), line_ * (1 - blur));
                    }
                }
                half edge = min(i.uv.x, 1 - i.uv.x);
                albedo *= _Smoke.rgb * smoothstep(0.0, 0.14, edge);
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
