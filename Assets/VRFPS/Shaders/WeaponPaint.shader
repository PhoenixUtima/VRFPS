// Peinture d'arme : redessine l'arme par-dessus elle-même, là où une zone est peinte. L'arme d'origine et ses matières ne changent pas.
// Tout se calcule dans le repère de l'arme (z vers la bouche) : zones coupées par _Cuts, motif projeté selon la face.
Shader "VRFPS/WeaponPaint"
{
    Properties
    {
        _Cuts ("Fin de crosse, début de l'avant", Vector) = (-0.1, 0.15, 0, 0)
        _Whole ("Zone imposée (chargeur : 3)", Float) = -1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+10" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest LEqual
            ZWrite Off
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Cuts;
                float _Whole;
                float4x4 _ToWeapon;   // du monde au repère de l'arme
                float4 _Paint0, _Paint1, _Paint2, _Paint3; // rgb : teinte ; a : 0 d'origine, sinon 1 + motif
                float4 _Metals;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 at : TEXCOORD2;
                float3 facing : TEXCOORD3;
                float fog : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.at = mul(_ToWeapon, float4(o.world, 1)).xyz;
                o.facing = mul((float3x3)_ToWeapon, o.normal);
                o.positionCS = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1.0), f.x), f.y);
            }
            float cloud(float2 p) { return noise(p) * 0.6 + noise(p * 2.1 + 7.3) * 0.28 + noise(p * 4.3 + 3.1) * 0.12; }

            // Teinte claire ou foncée du motif : −1 sombre, 0 la teinte, 1 claire ; w : ce qui reste peint.
            float2 pattern(float kind, float2 p)
            {
                if (kind < 0.5) return float2(0, 1);
                if (kind < 1.5) { float n = cloud(p * 22.0); return float2(n > 0.60 ? 1.0 : n < 0.42 ? -1.0 : 0.0, 1); }
                if (kind < 2.5) { float n = cloud(floor(p * 190.0) / 190.0 * 26.0); return float2(n > 0.58 ? 1.0 : n < 0.43 ? -1.0 : 0.0, 1); }
                if (kind < 3.5) { float n = sin((p.x * 1.0 + p.y * 0.45) * 105.0 + cloud(p * 16.0) * 9.0); return float2(n > 0.45 ? -1.0 : 0.0, 1); }
                if (kind < 4.5)
                {
                    float2 q = p * 24.0; q.x += q.y * 0.5;
                    float2 i = floor(q), f = frac(q);
                    float n = hash(i + (f.x + f.y > 1.0 ? 0.37 : 0.0));
                    return float2(n > 0.66 ? 1.0 : n < 0.33 ? -1.0 : 0.0, 1);
                }
                float worn = cloud(p * 45.0) * 0.65 + noise(p * 240.0) * 0.35;
                return float2(0, smoothstep(0.38, 0.44, worn));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float zone = _Whole >= 0.0 ? _Whole : i.at.z < _Cuts.x ? 2.0 : i.at.z > _Cuts.y ? 1.0 : 0.0;
                float4 paint = zone < 0.5 ? _Paint0 : zone < 1.5 ? _Paint1 : zone < 2.5 ? _Paint2 : _Paint3;
                clip(paint.a - 0.5);
                float metal = zone < 0.5 ? _Metals.x : zone < 1.5 ? _Metals.y : zone < 2.5 ? _Metals.z : _Metals.w;
                float3 face = abs(i.facing);
                float2 flat = face.x > face.y && face.x > face.z ? i.at.zy : face.y > face.z ? i.at.zx + 3.7 : i.at.xy + 7.1;
                float2 look = pattern(paint.a - 1.0, flat);
                clip(look.y - 0.02);
                float3 albedo = paint.rgb;
                albedo = look.x > 0.5 ? lerp(albedo, albedo * 1.5 + 0.10, 0.75) : look.x < -0.5 ? albedo * 0.38 : albedo;

                float3 n = normalize(i.normal), v = normalize(GetWorldSpaceViewDir(i.world));
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                float3 light = sun.color * (sun.shadowAttenuation * sun.distanceAttenuation);
                float3 h = normalize(sun.direction + v);
                float lit = saturate(dot(n, sun.direction));
                float gloss = lerp(24.0, 90.0, metal);
                float3 spec = lerp(float3(0.04, 0.04, 0.04), albedo, metal) * pow(saturate(dot(n, h)), gloss) * (gloss + 8.0) / 25.0;
                float3 around = GlossyEnvironmentReflection(reflect(-v, n), lerp(0.62, 0.22, metal), 1.0);
                float edge = pow(1.0 - saturate(dot(n, v)), 5.0);
                float3 c = albedo * (1.0 - metal * 0.85) * (light * lit + SampleSH(n)) + spec * light * lit + around * (lerp(0.04, albedo, metal) + edge * 0.12);
                return half4(MixFog(c, i.fog), look.y * 0.94);
            }
            ENDHLSL
        }
    }
}
