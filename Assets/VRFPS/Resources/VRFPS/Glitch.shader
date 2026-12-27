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
            // Vitre de la caméra (tools/casses) : R, V, de combien elle dévie l'image ; B, éclat des tranches ; A, verre blanchi.
            TEXTURE2D(_Glass1); TEXTURE2D(_Glass2); SAMPLER(sampler_Glass1);
            float4 _Hit;    // points du premier et du second choc
            float4 _Front;  // jusqu'où vont les fissures de l'un et de l'autre, objectif déboîté, vitre fendue ou non
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            half3 look(float2 uv) { return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(uv), 0).rgb; }
            float reached(float2 g, float2 at, float front)
            {
                float2 d = (g - at) * float2(1, 0.5625);
                float r = length(d) * (1 + 0.16 * sin(5 * atan2(d.y, d.x + 1e-5) + 1));
                return saturate((front - r) / 0.044);
            }
            // Au casque, la vitre est vue tout droit par les deux yeux ; à l'écran, elle couvre l'image sans s'étirer.
            float2 onGlass(float2 uv)
            {
                #if defined(USING_STEREO_MATRICES)
                float2 ray = float2((uv.x * 2 - 1 + UNITY_MATRIX_P._m02) / UNITY_MATRIX_P._m00, (uv.y * 2 - 1 + UNITY_MATRIX_P._m12 * sign(UNITY_MATRIX_P._m11)) / abs(UNITY_MATRIX_P._m11));
                return 0.5 + ray * float2(0.36, 0.64);
                #else
                float wide = _ScreenParams.x / _ScreenParams.y / 1.7778;
                return 0.5 + (uv - 0.5) * float2(min(wide, 1), min(1 / wide, 1));
                #endif
            }
            half3 behind(float2 uv, float2 seen, half3 c)
            {
                float2 g = onGlass(seen);
                float one = reached(g, _Hit.xy, _Front.x), two = reached(g, _Hit.zw, _Front.y);
                float4 rest = float4(0.50196, 0.50196, 0, 0);
                float4 t = lerp(lerp(rest, SAMPLE_TEXTURE2D_LOD(_Glass1, sampler_Glass1, g, 0), one), SAMPLE_TEXTURE2D_LOD(_Glass2, sampler_Glass1, g, 0), two);
                float2 off = (t.rg - 0.50196) * float2(0.055, 0.098);
                c = dot(abs(off), 1) > 0.0004 ? look(uv + off) : c;
                // Objectif sorti de son logement : flou d'un côté, franges, bord noir du tube.
                float loose = _Front.z * two;
                float2 px = float2(g.x, 1 - g.y) * float2(1600, 900);
                float soft = saturate((px.x * 0.8 + px.y * 0.6 - 700) / 900) * loose;
                if (loose > 0)
                {
                    half3 s = 0;
                    for (int k = 0; k < 12; k++)
                    {
                        float a = k * 2.39996, r = sqrt((k + 0.5) / 12) * 0.022 * soft;
                        s += look(uv + off + float2(cos(a) * 0.5625, sin(a)) * r);
                    }
                    c = lerp(c, s / 12, saturate(soft * 6));
                    c.r = lerp(c.r, look(uv + off - float2(0.0044, -0.0044) * loose).r, 0.8);
                    c.b = lerp(c.b, look(uv + off + float2(0.0044, -0.0044) * loose).b, 0.8);
                }
                // La vitre prend la lumière du lieu : rien ne brille dans le noir.
                half3 near = (look(uv + float2(0.03, 0.02)) + look(uv - float2(0.03, 0.02)) + look(uv + float2(-0.02, 0.05)) + look(uv - float2(-0.02, 0.05))) * 0.25;
                half3 wide = (look(float2(0.2, 0.3)) + look(float2(0.8, 0.3)) + look(float2(0.5, 0.5)) + look(float2(0.2, 0.75)) + look(float2(0.8, 0.75))) * 0.2;
                half lit = saturate(dot(wide, half3(0.3, 0.6, 0.1)) * 2.6);
                half3 grey = dot(near, 0.333) * 0.55 + half3(0.18, 0.187, 0.198) * lit;
                c = c * (1 - 0.78 * t.a) + grey * 0.78 * t.a + t.b * half3(0.89, 0.92, 0.95) * lit;
                float tube = length(px - float2(590, 330));
                return lerp(c, 0.012 + 0.08 * exp(-pow((tube - 832) / 5, 2)) * lit, saturate((tube - 800) / 26) * loose);
            }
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
                if (_Front.w > 0) c = behind(uv, i.texcoord, c);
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
