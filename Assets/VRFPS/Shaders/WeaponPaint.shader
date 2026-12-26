// Peinture d'arme : redessine l'arme par-dessus elle-même, là où une zone est peinte. L'arme d'origine et ses matières ne changent pas.
// La peinture suit la matière cuite de l'arme : même relief, mêmes creux. Son masque (bleu, tools/blender « PAINTED ») dit ce qui se peint :
// canon, vis, commandes, caoutchouc, marquages et arêtes usées restent nus, comme sur une arme peinte au pistolet.
// Le motif se calcule dans le repère de l'arme (z vers la bouche) : zones coupées par _Cuts, projeté selon la face.
Shader "VRFPS/WeaponPaint"
{
    Properties
    {
        _BaseMap ("Couleur d'origine", 2D) = "white" {}
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _MetallicGlossMap ("Métal, ombre, ce qui se peint, brillance", 2D) = "white" {}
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Cuts;
                float _Whole;
                float4x4 _ToWeapon;   // du monde au repère de l'arme
                float4 _Paint0, _Paint1, _Paint2, _Paint3, _Paint4; // rgb : teinte ; a : 0 d'origine, sinon 1 + motif
                float4 _Metals;
                float _GripMetal;
            CBUFFER_END
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap); SAMPLER(sampler_MetallicGlossMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float4 tangent : TEXCOORD2;
                float3 at : TEXCOORD3;
                float3 facing : TEXCOORD4;
                float3 uvFog : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.world = TransformObjectToWorld(v.positionOS.xyz);
                o.normal = TransformObjectToWorldNormal(v.normalOS);
                o.tangent = float4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.at = mul(_ToWeapon, float4(o.world, 1)).xyz;
                o.facing = mul((float3x3)_ToWeapon, o.normal);
                o.positionCS = TransformWorldToHClip(o.world);
                o.uvFog = float3(v.uv, ComputeFogFactor(o.positionCS.z));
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
            float above(float v, float limit) { float w = max(fwidth(v), 0.004); return smoothstep(limit - w, limit + w, v); }

            // Part claire et part foncée du motif ; z : ce qui reste peint.
            float3 pattern(float kind, float2 p)
            {
                if (kind < 0.5) return float3(0, 0, 1);
                if (kind < 1.5) { float n = cloud(p * 22.0); return float3(above(n, 0.60), 1.0 - above(n, 0.42), 1); }
                if (kind < 2.5) { float n = cloud(floor(p * 190.0) / 190.0 * 26.0); return float3(n > 0.58, n < 0.43, 1); }
                if (kind < 3.5) { float n = sin((p.x + p.y * 0.45) * 105.0 + cloud(p * 16.0) * 9.0); return float3(0, above(n, 0.45), 1); }
                if (kind < 4.5)
                {
                    float2 q = p * 24.0; q.x += q.y * 0.5;
                    float2 i = floor(q), f = frac(q);
                    float n = hash(i + (f.x + f.y > 1.0 ? 0.37 : 0.0));
                    return float3(n > 0.66, n < 0.33, 1);
                }
                float worn = cloud(p * 45.0) * 0.65 + noise(p * 240.0) * 0.35;
                return float3(0, 0, smoothstep(0.38, 0.44, worn));
            }

            // Poignée : la même place sur toutes les armes, l'origine de l'arme est dans la paume (tools/blender/armes.py, pistol_grip).
            bool onGrip(float3 at) { return at.y < 0.024 && at.z > -0.060 && at.z < 0.0150 + at.y * 0.25; }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float zone = _Whole >= 0.0 ? _Whole : onGrip(i.at) ? 4.0 : i.at.z < _Cuts.x ? 2.0 : i.at.z > _Cuts.y ? 1.0 : 0.0;
                float4 paint = zone < 0.5 ? _Paint0 : zone < 1.5 ? _Paint1 : zone < 2.5 ? _Paint2 : zone < 3.5 ? _Paint3 : _Paint4;
                float metal = zone < 0.5 ? _Metals.x : zone < 1.5 ? _Metals.y : zone < 2.5 ? _Metals.z : zone < 3.5 ? _Metals.w : _GripMetal;
                half4 mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uvFog.xy);
                float3 face = abs(i.facing);
                float2 flat = face.x > face.y && face.x > face.z ? i.at.zy : face.y > face.z ? i.at.zx + 3.7 : i.at.xy + 7.1;
                float3 look = pattern(paint.a - 1.0, flat);
                float cover = mask.b * look.z;
                clip(min(paint.a - 0.5, cover - 0.02));

                // Couche fine : passée à la main, un peu inégale, salie dans les creux comme le reste de l'arme.
                float3 albedo = lerp(paint.rgb, paint.rgb * 1.5 + 0.06, 0.7 * look.x);
                albedo = lerp(albedo, paint.rgb * 0.38, look.y);
                albedo *= (0.86 + 0.28 * cloud(flat * 34.0)) * lerp(0.72, 1.0, mask.g);

                float3 n = normalize(i.normal), t = normalize(i.tangent.xyz);
                half3 bump = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uvFog.xy), 1.0);
                n = normalize(TransformTangentToWorld(bump, half3x3(t, cross(n, t) * i.tangent.w, n)));

                InputData seen = (InputData)0;
                seen.positionWS = i.world;
                seen.positionCS = i.positionCS;
                seen.normalWS = n;
                seen.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.world);
                seen.shadowCoord = TransformWorldToShadowCoord(i.world);
                seen.bakedGI = SampleSH(n);
                seen.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                seen.shadowMask = half4(1, 1, 1, 1);
                SurfaceData coat = (SurfaceData)0;
                coat.albedo = albedo;
                coat.metallic = metal * 0.9;
                // Mate, façon peinture cuite ; les teintes métal brillent. Les variations de l'arme dessous s'y devinent.
                coat.smoothness = saturate(lerp(0.36, 0.64, metal) + (mask.a - 0.5) * 0.35);
                coat.occlusion = mask.g;
                coat.normalTS = bump;
                coat.alpha = 1;
                half4 c = UniversalFragmentPBR(seen, coat);
                return half4(MixFog(c.rgb, i.uvFog.z), cover);
            }
            ENDHLSL
        }
    }
}
