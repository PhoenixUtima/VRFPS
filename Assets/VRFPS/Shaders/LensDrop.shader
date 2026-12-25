// Goutte d'eau sur l'objectif : une petite lentille. On y voit l'image à l'envers et en plus grand angle, le bord est sombre, un reflet la fait briller.
// _DropsView : copie de l'image, plus petite. uv0 : dans la goutte (−1 à 1, y vers le haut) ; uv1 : centre dans l'image (0 à 1), rapport des côtés, hasard.
Shader "Hidden/VRFPS/LensDrop"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_X(_DropsView); SAMPLER(sampler_DropsView);
            float _Worn; // au casque : hauteur du carré des gouttes (tangente) ; 0 : à l'écran

            struct Attributes { float3 positionOS : POSITION; float4 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Place dans l'image de cet œil. Au casque, une même direction pour les deux yeux : la goutte ne se dédouble pas.
            float2 place(float2 p)
            {
                if (_Worn <= 0.0) return float2(p.x * 2.0 - 1.0, (p.y * 2.0 - 1.0) * _ProjectionParams.x);
                float4 c = mul(UNITY_MATRIX_P, float4((p - 0.5) * _Worn, -1.0, 1.0));
                return c.xy / c.w;
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = float4(place(v.positionOS.xy), 0.5, 1.0);
                o.uv0 = v.uv0;
                // Image à l'envers dans la goutte : le haut du monde dépend du sens de l'image.
                o.uv0.w *= _Worn > 0.0 ? sign(UNITY_MATRIX_P._m11) : _ProjectionParams.x;
                o.uv1 = v.uv1;
                o.uv1.xy = place(v.uv1.xy) * 0.5 + 0.5;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 q = i.uv0.xy;
                float seed = i.uv1.w * 6.2832;
                // Contour jamais tout à fait rond.
                float a = atan2(q.y, q.x);
                q *= 1.0 + 0.09 * sin(a * 2.0 + seed) + 0.05 * sin(a * 3.0 + seed * 2.7);
                float r2 = dot(q, q);
                float edge = 1.0 - smoothstep(0.80, 1.0, r2);
                clip(edge - 0.004);
                float dome = sqrt(saturate(1.0 - r2));
                // Image retournée, vue en grand angle : plus on est au bord, plus on voit loin sur le côté.
                float wide = lerp(0.34, 0.12, dome);
                float2 to = i.uv1.xy - i.uv0.zw * wide * float2(1.0 / i.uv1.z, 1.0);
                to = saturate(to);
                #if UNITY_UV_STARTS_AT_TOP
                to.y = 1.0 - to.y;
                #endif
                half3 c = SAMPLE_TEXTURE2D_X_LOD(_DropsView, sampler_DropsView, to, 0).rgb;
                float rim = smoothstep(0.45, 1.0, r2);
                c *= lerp(1.06, 0.5, rim);
                float2 shine = q - float2(-0.34, 0.42);
                c += (0.25 + dot(c, 0.33)) * 0.55 * (1.0 - smoothstep(0.0, 0.05, dot(shine, shine)));
                return half4(c, edge * 0.96);
            }
            ENDHLSL
        }
    }
}
