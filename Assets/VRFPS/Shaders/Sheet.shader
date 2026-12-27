// Feuille de papier posée sur sa planche (une photo), et ce qui est écrit dessus. Éclairée par le ciel et le soleil, jamais tout à fait noire la nuit.
// _Kind : 0 la photo, 1 texte (atlas de distances de TextMeshPro), 2 image découpée, 3 aplat, 4 la photo par-dessus l'encre, là où elle est usée.
Shader "VRFPS/Sheet"
{
    Properties
    {
        _MainTex ("Image ou police", 2D) = "white" {}
        [NoScaleOffset] _Photo ("Feuille", 2D) = "white" {}
        [NoScaleOffset] _Garde ("Emblème de la Garde", 2D) = "black" {}
        [NoScaleOffset] _Veilleurs ("Emblème des Veilleurs", 2D) = "black" {}
        [NoScaleOffset] _Pret ("Tampon Prêt", 2D) = "black" {}
        [NoScaleOffset] _Lancer ("Tampon Lancer", 2D) = "black" {}
        _Kind ("Sorte", Float) = 0
        _Color ("Encre", Color) = (1, 1, 1, 1)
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
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; half4 _Color;
                float _Kind, _FaceDilate, _OutlineWidth, _OutlineSoftness, _WeightNormal, _WeightBold, _ScaleRatioA, _TextureWidth, _TextureHeight, _GradientScale;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct A { float4 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; half3 light : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 w = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(w);
                o.uv = i.uv;
                o.c = _Kind > 0.5 && _Kind < 1.5 ? i.c * _Color : _Color;
                float3 n = -normalize(TransformObjectToWorldDir(float3(0, 0, 1)));
                Light sun = GetMainLight();
                half3 light = SampleSH(n) + sun.color * saturate(dot(n, sun.direction)) * 0.55;
                o.light = min(max(light, half3(0.46, 0.48, 0.50)), 1.0);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv), r;
                if (_Kind < 0.5) r = half4(t.rgb, 1);
                else if (_Kind < 1.5)
                {
                    float soft = max(fwidth(t.a), 0.02);
                    r = half4(i.c.rgb, i.c.a * smoothstep(0.5 - soft, 0.5 + soft, t.a));
                }
                else if (_Kind < 2.5) r = half4(i.c.rgb, i.c.a * t.a);
                else if (_Kind < 3.5) r = i.c;
                else r = t;
                r.rgb *= i.light;
                return r;
            }
            ENDHLSL
        }
    }
}
