// Lumière des lampadaires et des fenêtres, la nuit : tout en un seul dessin. Ampoules, flaques au sol, halos tournés vers l'œil, rideaux éclairés.
// uv : −1 à 1 dans la forme. uv1 : numéro de lampe, sorte (0 flaque, 1 halo, 2 ampoule, 3 fenêtre, 4 affiche : uv2 dans leur image), taille d'un halo (m), force.
Shader "VRFPS/LampLight"
{
    Properties { [NoScaleOffset] _Posters ("Affiches", 2D) = "black" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-20" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float _LampLit[256], _LampNear[256];
            float _LampHaze;
            TEXTURE2D(_Posters); SAMPLER(sampler_Posters);
            struct A { float4 p : POSITION; float4 c : COLOR; float2 uv : TEXCOORD0; float4 k : TEXCOORD1; float2 sheet : TEXCOORD2; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half3 c : TEXCOORD1; nointerpolation float sort : TEXCOORD2; float2 sheet : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.p.xyz);
                int n = (int)(i.k.x + 0.5);
                half lit = _LampLit[n] * i.k.w;
                if (i.k.y > 0.5 && i.k.y < 1.5)
                {
                    // Tourné vers l'œil, debout ; plus large et plus fort dans la brume ou la pluie.
                    float3 to = normalize(_WorldSpaceCameraPos - w), right = normalize(cross(float3(0, 1, 0), to)), up = cross(to, right);
                    float size = i.k.z * (1 + _LampHaze * 2.5);
                    w += (right * i.uv.x + up * i.uv.y) * size + to * 0.12;
                    lit *= 0.35 + _LampHaze * 0.5;
                }
                else if (i.k.y < 0.5) lit *= 1 - _LampNear[n]; // là, une vraie lumière éclaire le sol
                o.p = TransformWorldToHClip(w);
                o.c = i.c.rgb * lit;
            #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                o.c *= lerp(1, saturate(ComputeFogIntensity(ComputeFogFactor(o.p.z))), 0.8); // une lampe perce la brume
            #endif
                if (lit < 0.004) o.p = float4(2, 2, 2, 1); // éteinte : rien à dessiner
                o.uv = i.uv;
                o.sort = i.k.y;
                o.sheet = i.sheet;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half d2 = dot(i.uv, i.uv), a;
                if (i.sort > 3.5)
                {
                    // La lampe est juste au-dessus : fort en haut, presque plus rien en bas, un peu moins sur les côtés.
                    half4 paper = SAMPLE_TEXTURE2D(_Posters, sampler_Posters, i.sheet);
                    half down = saturate((i.uv.y + 1.15) / 2.15);
                    return half4(i.c * paper.rgb * (step(0.45, paper.a) * down * down * (1 - 0.35 * i.uv.x * i.uv.x)), 0);
                }
                if (i.sort > 2.5) a = 0.75 + 0.25 * sin(i.uv.x * 26) * sin(i.uv.x * 9 + 1); // plis d'un rideau
                else if (i.sort > 1.5) a = 1;
                else if (i.sort > 0.5) { half k = saturate(1 - sqrt(d2)); a = k * k * k; }
                else { half k = saturate(1 - d2); a = k * k; }
                return half4(i.c * a, 0);
            }
            ENDHLSL
        }
    }
}
