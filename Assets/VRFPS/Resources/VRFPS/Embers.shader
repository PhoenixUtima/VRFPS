// Terre brûlée de l'épave : assombrit ce qui est déjà dessiné (suie par plaques) et y ajoute des braises qui couvent. Une seule passe, sans texture.
Shader "VRFPS/Embers"
{
    Properties { _Heat ("Chaleur", Range(0, 1)) = 1 }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+480" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Embers"
            Tags { "LightMode" = "UniversalForward" }
            Blend One SrcAlpha, Zero One
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Heat;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 at : TEXCOORD0; float fog : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            float Hash(float2 p) { p = frac(p * float2(0.1031, 0.1173)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = p - i;
                f *= f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            // Un charbon au plus par case : place, taille, forme et souffle à lui.
            float Coals(float2 p, float share, float near)
            {
                float2 cell = floor(p), in_ = p - cell;
                float a = Hash(cell + 7.3), b = Hash(cell + 41.7), c = Hash(cell + 93.1);
                if (c > share * near) return 0;
                float2 d = in_ - (0.3 + 0.4 * float2(a, b));
                float jag = 0.6 + 0.8 * Noise(p * 9);
                float r = length(d * float2(0.7 + a, 0.7 + b)) / (0.05 + 0.13 * frac(a * 7.1)) * jag;
                float breath = 0.65 + 0.35 * sin(_Time.y * (0.7 + 1.6 * b) + a * 40);
                return saturate(1.15 - r) * breath;
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.at = v.positionOS.xyz;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.at.xz;
                float far = length(p), patchy = Noise(p * 1.1) * 0.6 + Noise(p * 3.7) * 0.4;
                float burnt = saturate(1.35 - far / 5.2 + (patchy - 0.5) * 1.3);
                half dark = lerp(1, 0.30 + 0.16 * Noise(p * 14), burnt);
                float near = saturate(1.25 - far / 5.6) * smoothstep(0.30, 0.62, patchy + 0.12);
                float coal = max(Coals(p * 4.2, 0.55, near), 0.8 * Coals(p * 9.1 + 17.3, 0.38, near)) * _Heat;
                half3 glow = coal * half3(1.5, 0.42, 0.06) + coal * coal * half3(0.4, 0.55, 0.12);
                // Terre rougie autour des foyers.
                glow += near * burnt * _Heat * Noise(p * 2.3 + _Time.y * 0.15) * half3(0.10, 0.022, 0.004);
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                float clear = ComputeFogIntensity(i.fog);
                glow *= clear;
                dark = lerp(1, dark, clear);
                #endif
                return half4(glow, dark);
            }
            ENDHLSL
        }
    }
}
