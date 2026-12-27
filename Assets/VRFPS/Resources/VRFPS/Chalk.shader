// Grand tableau du stand : ardoise peinte, et tout ce qu'on y écrit à la craie. Éclairé par le ciel et le soleil, jamais tout à fait noir la nuit.
// _Kind : 0 ardoise, 1 texte (atlas de distances de TextMeshPro), 2 image découpée, 3 trait.
Shader "VRFPS/Chalk"
{
    Properties
    {
        _MainTex ("Image ou police", 2D) = "white" {}
        [NoScaleOffset] _Garde ("Emblème de la Garde", 2D) = "black" {}
        [NoScaleOffset] _Veilleurs ("Emblème des Veilleurs", 2D) = "black" {}
        _Kind ("Sorte", Float) = 0
        _Color ("Craie", Color) = (1, 1, 1, 1)
        // Lus par TextMeshPro pour la marge des lettres.
        _FaceDilate ("", Float) = 0
        _OutlineWidth ("", Float) = 0
        _OutlineSoftness ("", Float) = 0
        _WeightNormal ("", Float) = 0
        _WeightBold ("", Float) = 0.5
        _ScaleRatioA ("", Float) = 1
        _TextureWidth ("", Float) = 512
        _TextureHeight ("", Float) = 512
        _GradientScale ("", Float) = 10
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-15" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _Color;
                float _Kind, _FaceDilate, _OutlineWidth, _OutlineSoftness, _WeightNormal, _WeightBold, _ScaleRatioA, _TextureWidth, _TextureHeight, _GradientScale;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float3 at : TEXCOORD1; half3 light : TEXCOORD2; half fog : TEXCOORD3; UNITY_VERTEX_OUTPUT_STEREO };
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(w);
                o.at = w;
                o.uv = i.uv;
                o.c = _Kind > 0.5 && _Kind < 1.5 ? i.c * _Color : _Color;
                float3 n = -normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                Light sun = GetMainLight();
                half3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * 0.55;
                o.light = min(max(light, half3(0.50, 0.53, 0.56)), 1.15);
                o.fog = ComputeFogFactor(o.p.z);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 at = i.at.xy;
                half4 r;
                if (_Kind < 0.5)
                {
                    // Six panneaux peints, essuyés mille fois dans le même sens.
                    float wipe = noise(at * float2(1.6, 26)) * 0.6 + noise(at * float2(4, 70) + 7) * 0.4;
                    float dust = noise(at * float2(0.9, 1.7) + 3);
                    half3 c = half3(0.105, 0.118, 0.112) + 0.10 * wipe * wipe + 0.05 * dust;
                    float seam = abs(frac(i.uv.x * 6 + 0.5) - 0.5), w = max(fwidth(i.uv.x * 6), 0.006);
                    if (i.uv.x > 0.05 && i.uv.x < 0.95) c *= 1 - 0.7 * saturate(1 - seam / w);
                    c *= 1 - 0.40 * exp(-(1 - i.uv.y) * 56) - 0.28 * exp(-i.uv.x * 216);
                    r = half4(c, 1);
                }
                else
                {
                    float a;
                    float2 shake = (float2(noise(at * 34), noise(at * 34 + 19)) - 0.5);
                    if (_Kind < 1.5)
                    {
                        float d = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + shake * 0.0016).a;
                        float soft = max(fwidth(d), 0.02);
                        a = smoothstep(0.5 - soft, 0.5 + soft, d);
                    }
                    else if (_Kind < 2.5) a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + shake * 0.008).a;
                    else a = saturate((1 - abs(i.uv.y * 2 - 1 + shake.x * 0.9)) * 3 - 0.8) * smoothstep(0, 0.01, i.uv.x) * smoothstep(1, 0.99, i.uv.x);
                    // La craie saute sur le grain ; de loin, le grain se fond au lieu de scintiller.
                    float px = fwidth(at.x) + fwidth(at.y), fine = lerp(noise(at * 190), 0.5, saturate(px * 95 - 0.3));
                    a *= saturate(1.28 - 0.85 * fine) * (0.72 + 0.38 * noise(at * 7 + 5)) * (0.85 + 0.2 * noise(at * float2(3, 40)));
                    r = half4(0.80, 0.80, 0.755, saturate(a) * i.c.a);
                }
                r.rgb = MixFog(r.rgb * i.light, i.fog);
                return r;
            }
            ENDHLSL
        }
    }
}
