// Écran du poste de l'opérateur : l'image de la caméra du joueur. Celui du menu la montre floue et sombre, avec ses lignes, pour qu'on lise dessus.
Shader "VRFPS/DeskScreen"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Image", 2D) = "black" {}
        _Power ("Force", Range(0, 1.5)) = 1
        _Blur ("Flou (niveau de l'image)", Range(0, 6)) = 0
        _Lines ("Lignes", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+1" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                half _Power, _Blur, _Lines;
            CBUFFER_END
            struct In { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Out { float4 at : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Out vert(In v)
            {
                Out o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.at = TransformObjectToHClip(v.at.xyz);
                o.uv = v.uv;
                return o;
            }
            half3 Take(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, _Blur).rgb; }
            half4 frag(Out i) : SV_Target
            {
                half3 c;
                if (_Blur > 0)
                {
                    float2 e = _MainTex_TexelSize.xy * exp2(_Blur) * 0.6; // quatre prises : les gros points de l'image réduite ne se voient pas
                    c = 0.25 * (Take(i.uv + e) + Take(i.uv - e) + Take(i.uv + float2(e.x, -e.y)) + Take(i.uv + float2(-e.x, e.y)));
                }
                else c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).rgb;
                float y = i.uv.y * 180, w = fwidth(y);
                c *= 1 - _Lines * step(frac(y), 0.34) * saturate(1.4 - w * 1.6); // trop loin pour les voir : plus de lignes, pas de scintillement
                float2 b = min(i.uv, 1 - i.uv);
                c *= saturate(b.x * 90) * saturate(b.y * 50);
                return half4(c * _Power + 0.012, 1);
            }
            ENDHLSL
        }
    }
}
