// Pluie autour de la tête. Tout le mouvement est calculé ici : un seul maillage, rien à envoyer à chaque image.
// La carte _VRFPS_RainRoof (une case par mètre, en boucle) dit où la pluie s'arrête : pas une goutte sous un toit.
// uv0.x : côté du trait, uv0.y : haut ou bas ; uv1 : place au hasard ; uv1.w > 0,5 : éclaboussure au sol.
Shader "VRFPS/Rain"
{
    Properties
    {
        _Alpha ("Force", Range(0, 1)) = 0.42
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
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
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define BOX 32.0
            #define TALL 14.0

            TEXTURE2D(_VRFPS_RainRoof); SAMPLER(sampler_VRFPS_RainRoof);
            float4 _VRFPS_RainEye; // xyz : tête ; w : force de la pluie
            CBUFFER_START(UnityPerMaterial)
                float _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0 : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 uv : TEXCOORD0; // xy : dans le trait ; z : éclaboussure
                float alpha : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }

            float roof(float2 xz)
            {
                return SAMPLE_TEXTURE2D_LOD(_VRFPS_RainRoof, sampler_VRFPS_RainRoof, (floor(xz) + 0.5) / BOX, 0).r;
            }

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 eye = _VRFPS_RainEye.xyz;
                float splash = step(0.5, v.uv1.w);
                float life = 0.22;
                float beat = _Time.y / life + v.uv1.z * 7.0;
                float2 base = v.uv1.xy;
                // Une éclaboussure change de place à chaque fois.
                if (splash > 0.5) base = float2(hash(base + floor(beat) * 0.017), hash(base.yx + floor(beat) * 0.031));
                // Le carré suit la tête, mais chaque goutte reste à sa place dans le monde.
                float2 xz = base * BOX;
                xz += floor((eye.xz - xz) / BOX + 0.5) * BOX;
                float ground = roof(xz);
                float shown = step(frac(v.uv1.z * 13.7 + v.uv1.x), _VRFPS_RainEye.w);
                float3 at, side, up;
                float away = distance(xz, eye.xz);
                if (splash > 0.5)
                {
                    float t = frac(beat);
                    at = float3(xz.x, ground + 0.015, xz.y);
                    float size = lerp(0.012, 0.055, sqrt(t));
                    side = float3(size, 0, 0);
                    up = float3(0, 0, size);
                    shown *= step(away, 13.0);
                    o.alpha = (1.0 - t) * 1.3;
                }
                else
                {
                    float speed = 8.5 + v.uv1.z * 2.0;
                    float y = v.uv1.w * 2.0 * TALL - _Time.y * speed;
                    y += floor((eye.y - y) / TALL + 0.5) * TALL;
                    float length = 0.42 + 0.30 * v.uv1.z;
                    at = float3(xz.x, y, xz.y);
                    float3 toEye = eye - at;
                    side = normalize(cross(float3(0, 1, 0), toEye) + float3(1e-4, 0, 0)) * max(0.0022, away * 0.0010);
                    up = float3(0.035, 0.5, 0.02) * length;
                    shown *= step(ground, y - length * 0.5);
                    o.alpha = smoothstep(0.5, 1.6, away) * (1.0 - smoothstep(BOX * 0.36, BOX * 0.5, away));
                }
                float3 world = at + side * v.uv0.x + up * v.uv0.y;
                o.uv = float3(v.uv0, splash);
                o.alpha *= _Alpha;
                o.positionCS = shown > 0.5 ? TransformWorldToHClip(world) : float4(0, 0, -10, 1);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float streak = (1.0 - abs(i.uv.x)) * (1.0 - i.uv.y * i.uv.y);
                float r = length(i.uv.xy);
                float ring = smoothstep(0.45, 0.8, r) * (1.0 - smoothstep(0.8, 1.0, r));
                float a = lerp(streak, ring, i.uv.z) * i.alpha;
                // L'eau renvoie la lumière du ciel : la couleur de la brume, un peu plus claire.
                return half4(unity_FogColor.rgb * 2.3 + 0.015, saturate(a));
            }
            ENDHLSL
        }
    }
}
