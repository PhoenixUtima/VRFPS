// Écran de chargement : la télévision de la planque, dans le noir. _Room : la pièce photographiée sans image à l'écran ; _MainTex : ce que l'écran passe,
// abîmé comme une vieille cassette ; sa couleur moyenne éclaire le mur et le meuble. Recette de docs/preparation/visuels/tour2.py (image_tele).
Shader "VRFPS/Veillee"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Film", 2D) = "black" {}
        [NoScaleOffset] _Room ("Pièce", 2D) = "black" {}
        _Screen ("Écran dans la pièce (x, y, largeur, hauteur)", Vector) = (0.3, 0.3, 0.4, 0.4)
        _Alpha ("Présence", Float) = 1
        _Seen ("Film arrivé", Float) = 1
        _Soft ("Bords fondus dans le noir (casque)", Float) = 0
        _Clock ("Horloge (s)", Float) = 0
        _Jump ("Saut de bande", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Screen;
                float _Alpha, _Seen, _Soft, _Clock, _Jump;
            CBUFFER_END
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            TEXTURE2D(_Room); SAMPLER(sampler_Room);

            struct Attributes { float4 at : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 at : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.at = TransformObjectToHClip(v.at.xyz);
                o.uv = v.uv;
                return o;
            }

            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float3 Film(float2 uv, float level) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, level).rgb; }

            // Peu de détail, couleurs qui bavent, neige, une bande de défaut qui descend.
            float3 Tape(float2 s)
            {
                float line_ = floor((1 - s.y) * 569), beat = floor(_Clock * 25);
                float shift = 2.2 * sin(line_ / 23 + beat * 0.7) + 1.2 * (hash(float2(line_, beat)) - 0.5);
                float gone = (line_ - fmod(beat * 5, 729) + 60) / 15, band = exp(-gone * gone);
                shift += band * 26 * sin(line_ * 1.9) + _Jump * 70 * (hash(float2(line_, beat + 7)) - 0.5) * step(0.6, hash(float2(line_, beat + 3)));
                float2 at = float2(saturate(s.x + shift / 1049), s.y);
                float3 sharp = Film(at, 1), wide = Film(float2(at.x - 0.009, at.y), 4);
                const float3 eye = float3(0.299, 0.587, 0.114);
                float light = dot(sharp, eye);
                float3 o = (light - 0.5) * 1.12 + 0.48 + (wide - dot(wide, eye)) * 0.72;
                float2 grain = floor(float2(s.x * 350, s.y * 285));
                o += (hash(grain + beat * 17) - 0.5) * (0.12 + 0.7 * _Jump);
                o += band * 0.16 * step(0.45, hash(grain * 1.7 + beat * 5));
                return saturate(o * float3(0.94, 1, 1.05)) * (1 - 0.17 * step(fmod(line_, 3), 0.5));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 s = (i.uv - _Screen.xy) / _Screen.zw;
                // La couleur moyenne de l'image : son dernier niveau de réduction, adouci.
                float3 mean = (Film(float2(0.25, 0.5), 9) + Film(float2(0.75, 0.5), 9)) * 0.5 * _Seen + 0.02;
                float3 glow = mean * 0.6 + dot(mean, 0.3333) * 0.4;
                float2 far = float2((s.x - 0.5) * 1049 / 720, (s.y - 0.42) * 569 / 470);
                float3 room = SAMPLE_TEXTURE2D(_Room, sampler_Room, i.uv).rgb * (float3(0.40, 0.42, 0.47) + glow * (exp(-dot(far, far)) * 1.9));
                float2 inside = min(s, 1 - s) / max(fwidth(s), 1e-6);
                float on = saturate(min(inside.x, inside.y));
                float2 c = s * 2 - 1;
                float3 screen = Tape(s) * _Seen * (1 - 0.30 * saturate(length(c) - 0.7)) + 0.012;
                float3 o = lerp(room, screen, on) + glow * 0.05 * exp(-dot(far, far) * 1.4);
                float2 edge = abs(i.uv * 2 - 1);
                float away = max(edge.x, edge.y);
                float keep = lerp(1, 1 - smoothstep(0.55, 1, away), _Soft);
                o *= (1 - 0.35 * smoothstep(0.7, 1.4, length(edge))) * keep;
                return half4(o, _Alpha);
            }
            ENDHLSL
        }
    }
}
