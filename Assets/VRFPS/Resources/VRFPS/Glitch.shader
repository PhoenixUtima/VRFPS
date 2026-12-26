// Défaut d'image d'une caméra secouée : bandes décalées, couleurs séparées, lignes perdues. Rien ne s'éclaircit.
Shader "Hidden/VRFPS/Glitch"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZWrite Off ZTest Always Cull Off Blend Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            float _Tear, _Beat, _Lost;
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            half3 look(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(uv), 0).rgb; }
            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 uv = i.texcoord;
                // Bandes larges puis fines, chacune tirée de côté ; le milieu bouge moins : on peut encore viser.
                float wide = floor(uv.y * 11 + _Beat * 3.7), thin = floor(uv.y * 90 + _Beat * 11);
                float calm = lerp(0.45, 1, smoothstep(0.02, 0.22, abs(uv.y - 0.5)));
                float push = (hash(float2(wide, _Beat)) - 0.5) * step(0.5, hash(float2(wide + 5, _Beat))) * 0.16
                           + (hash(float2(thin, _Beat + 3)) - 0.5) * step(0.72, hash(float2(thin + 7, _Beat))) * 0.07;
                uv.x += push * _Tear * calm;
                uv.y += (hash(float2(_Beat, 2)) - 0.5) * 0.03 * _Tear * _Tear;
                float split = 0.010 * _Tear;
                half3 c = half3(look(uv + float2(split, 0)).r, look(uv).g, look(uv - float2(split, 0)).b);
                // Petits pavés mal reçus : couleur d'à côté, plus terne.
                float2 cell = floor(float2(uv.x * 26, uv.y * 20));
                float bad = step(1 - 0.13 * _Tear, hash(cell + _Beat * 13));
                half3 near = look((cell + 0.5) / float2(26, 20));
                c = lerp(c, lerp(dot(near, 0.33).xxx, near, 0.5) * 0.8, bad);
                // Caméra perdue : neige grise, sombre, sur le noir.
                float snow = hash(floor(float2(uv.x * 320, uv.y * 240)) + _Beat * 31);
                c += _Lost * (0.02 + 0.10 * snow * snow) * step(0.35, hash(float2(thin, _Beat + 1)));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
