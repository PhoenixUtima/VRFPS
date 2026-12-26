// Langues de feu : des panneaux debout, tournés vers l'œil, dessinés en une fois. Bord déchiqueté qui monte, cœur clair, bout rouge.
// uv : −1 à 1 en travers, 0 à 1 en hauteur. uv1 : numéro au hasard, largeur, hauteur (m).
Shader "VRFPS/Flames"
{
    Properties { _Strong ("Force", Float) = 1 _Size ("Taille", Vector) = (1, 1, 0, 0) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Strong;
            float4 _Size;
            CBUFFER_END
            struct A { float4 p : POSITION; float2 uv : TEXCOORD0; float3 k : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float seed : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.p.xyz);
                float2 to = _WorldSpaceCameraPos.xz - w.xz;
                to /= max(length(to), 0.01);
                float dance = 0.8 + 0.35 * Noise(float2(_Time.y * 2.6, i.k.x * 9));
                w.xz += float2(-to.y, to.x) * i.uv.x * i.k.y * _Size.x * (0.7 + 0.3 * _Strong);
                w.y += (i.uv.y * i.k.z * dance * _Strong - 0.05) * _Size.y;
                w.x += i.uv.y * i.uv.y * 0.12 * _Size.y * sin(_Time.y * 3 + i.k.x * 20); // elle penche au vent
                o.p = TransformWorldToHClip(w);
                o.uv = i.uv;
                o.seed = i.k.x * 37;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float t = _Time.y * 2.3 + i.seed;
                float2 q = float2(i.uv.x * 1.7 + i.seed, i.uv.y * 2.1 - t);
                float n = Noise(q) * 0.6 + Noise(q * 2.3 + 7) * 0.28 + Noise(q * 4.9) * 0.12;
                float side = abs(i.uv.x + (n - 0.5) * 1.1 * i.uv.y);
                float body = 1 - side / (0.95 - 0.6 * i.uv.y);   // large en bas, pointue en haut
                float f = body * 0.75 + n * 1.9 - 0.95 - i.uv.y * 0.95;
                f = saturate(f * 1.05) * smoothstep(0, 0.35, i.uv.y) * smoothstep(0, 0.45, 1 - abs(i.uv.x));
                half3 c = lerp(half3(0.55, 0.05, 0.01), half3(1.25, 0.36, 0.04), smoothstep(0.05, 0.45, f));
                c = lerp(c, half3(1.7, 1.0, 0.3), smoothstep(0.45, 1, f));
                half a = smoothstep(0, 0.55, f) * saturate(_Strong * 2);
                return half4(c * a, a * 0.45);
            }
            ENDHLSL
        }
    }
}
