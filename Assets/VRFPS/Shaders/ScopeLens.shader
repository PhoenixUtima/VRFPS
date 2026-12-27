// Lentille de lunette (oculaire). Affiche l'image de la caméra de lunette (_ScopeTex) dans le disque de la lentille.
// Comme dans un vrai verre : image à peine déformée et frangée de couleur vers le bord, bague noire (diaphragme) au bord franc,
// reflet du traitement. Le milieu n'est jamais déplacé : le réticule dit vrai.
// À l'écran (_FlatScreen = 1), l'ombre de pupille glisse quand l'arme sort de l'axe (recul, mise en joue). Au casque, jamais (choix de
// l'utilisateur : visée plus simple).
// Masque par œil : l'œil qui n'est pas dans l'axe (à plus de _EyeMaskRadius sur le côté, l'autre œil en VR) voit la lentille noire, sinon les
// deux yeux fixent une image collée à 8 cm (diplopie). Seule la lunette grossit, quand on vise dans l'axe (choix de l'utilisateur).
// _ReticleStyle : 0 = croix à repères de chute (×4), 1 = croix graduée en millièmes (×8) ; centre rouge éclairé. _MilUnits (ScopeCamera) = un
// millième en rayons de lentille : les graduations sont justes.
// _Mode 1 = vision nocturne : luminance × gain automatique (luminance moyenne lue dans le dernier mipmap), halo des
// lumières (mipmap flou), grain animé, phosphore vert ou blanc (_Palette). _Mode 2 = thermique : l'image filmée par le
// renderer de chaleur porte la chaleur dans le rouge ; points du capteur, bruit, blanc-chaud ou noir-chaud (_Palette), croix claire cernée.
// _ScopeMips (bloc de propriétés, ScopeCamera) = nombre de mipmaps - 1.
Shader "VRFPS/ScopeLens"
{
    Properties
    {
        [HideInInspector] _Cutoff ("Vu par VRFPS/Heat", Float) = 0.5
        [NoScaleOffset] _ScopeTex ("Scope Image", 2D) = "black" {}
        _Active ("Active", Float) = 0
        _EyeRelief ("Eye Relief (m)", Float) = 0.08
        _ReliefTol ("Eye Relief Tolerance (m)", Float) = 0.04
        _EyeRadius ("Eye Box Radius (m)", Float) = 0.015
        _ImageShift ("Image Shift per Eye Box", Float) = 0.15
        _ShadowShift ("Shadow Shift per Eye Box", Float) = 0.6
        _EyeMaskRadius ("Eye Mask Radius (m)", Float) = 0.025
        _ReticleColor ("Reticle Color", Color) = (0, 0, 0, 1)
        _LineWidth ("Reticle Line Half Width (lens units)", Float) = 0.004
        _IdleColor ("Inactive Glass Color", Color) = (0.02, 0.03, 0.05, 1)
        _Mode ("Mode (0 scope, 1 night vision, 2 thermal)", Float) = 0
        _Palette ("Palette (NV: 0 green, 1 white; thermal: 0 white-hot, 1 black-hot)", Float) = 0
        _NvTarget ("NV Target Luminance", Float) = 0.35
        _GainMin ("NV Min Gain", Float) = 1.5
        _GainMax ("NV Max Gain", Float) = 30
        _HaloStrength ("NV Halo Strength", Float) = 0.6
        _GrainAmount ("Grain Amount", Float) = 0.12
        _ScopeMips ("Scope Texture Mip Count - 1", Float) = 0
        _MilUnits ("One Mil (lens units)", Float) = 0.0188
        _ReticleStyle ("Reticle (0 drop marks, 1 mil scale)", Float) = 0
        _FlatScreen ("On A Flat Screen", Float) = 0
        [NoScaleOffset] _InfoTex ("Thermal Readout (ScopeScreen)", 2D) = "black" {}
        _Info ("Show Readout", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ScopeLens"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ScopeTex);
            SAMPLER(sampler_ScopeTex);
            TEXTURE2D(_InfoTex);
            SAMPLER(sampler_InfoTex);

            CBUFFER_START(UnityPerMaterial)
                float _Active;
                float _EyeRelief;
                float _ReliefTol;
                float _EyeRadius;
                float _ImageShift;
                float _ShadowShift;
                float _EyeMaskRadius;
                half4 _ReticleColor;
                float _LineWidth;
                half4 _IdleColor;
                float _Mode;
                float _Palette;
                float _NvTarget;
                float _GainMin;
                float _GainMax;
                float _HaloStrength;
                float _GrainAmount;
                float _ScopeMips;
                float _MilUnits;
                float _ReticleStyle;
                float _FlatScreen;
                float _Info;
            CBUFFER_END

            static const half3 LumW = half3(0.2126, 0.7152, 0.0722);

            // Sans rayures ni quadrillage, même avec de grands nombres entiers.
            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half3 SampleLod(float2 uv, float lod) { return SAMPLE_TEXTURE2D_LOD(_ScopeTex, sampler_ScopeTex, uv, lod).rgb; }


            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            float Band(float x, float halfWidth)
            {
                float aa = max(fwidth(x), 1e-5);
                return 1 - smoothstep(halfWidth - aa, halfWidth + aa, abs(x));
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 p = i.uv * 2 - 1;             // disque de la lentille, rayon 1
                if (dot(p, p) > 1) discard;

                float r = length(p);

                // Écart latéral de cet œil à l'axe de la lentille (par œil en stéréo instanciée).
                float3 d = GetCameraPositionWS() - TransformObjectToWorld(float3(0, 0, 0));
                float3 right = normalize(TransformObjectToWorldDir(float3(1, 0, 0)));
                float3 up = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float2 off = float2(dot(d, right), dot(d, up));

                // Bague noire au bord net, puis l'ombre de pupille : douce, décalée du côté où l'œil sort.
                float aa = max(fwidth(r), 1e-4);
                float vis = 1 - smoothstep(0.955 - aa, 0.955 + aa, r);
                vis *= 1 - 0.45 * smoothstep(0.70, 0.96, r);
                float2 slip = off / _EyeRadius * _ShadowShift * _FlatScreen;
                vis *= 1 - smoothstep(0.88, 1.12, length(p + slip)) * _FlatScreen;
                vis *= 1 - smoothstep(_EyeMaskRadius * 0.75, _EyeMaskRadius, length(off));

                float2 q = p;
                float r2 = r * r;
                float2 bent = q * (1 - 0.045 * r2);
                float2 uv = bent * 0.5 + 0.5;
                half3 img = _IdleColor.rgb;
                if (_Active > 0.5 && _Mode < 0.5)
                {
                    float2 split = bent * r2 * 0.0035;
                    img.r = SAMPLE_TEXTURE2D(_ScopeTex, sampler_ScopeTex, uv + split).r;
                    img.g = SAMPLE_TEXTURE2D(_ScopeTex, sampler_ScopeTex, uv).g;
                    img.b = SAMPLE_TEXTURE2D(_ScopeTex, sampler_ScopeTex, uv - split).b;
                    // Traitement des verres : un voile bleu-vert au bord, aussi clair que le ciel (rien la nuit).
                    img = img * half3(0.98, 1.0, 0.97) + unity_AmbientSky.rgb * half3(0.05, 0.11, 0.12) * smoothstep(0.45, 1.0, r) * saturate(0.6 + 0.6 * q.y);
                }
                else if (_Active > 0.5)
                {
                    float2 tick = floor(_Time.y * 30 % 97) * float2(17.0, 31.0);
                    float noise = Hash(floor(uv * 300) + tick) - 0.5;
                    if (_Mode < 1.5)
                    {
                        // Vision nocturne : nette au milieu, plus molle et plus sombre au bord.
                        img = SampleLod(uv, min(r2 * 1.8, _ScopeMips));
                        float avg = max(dot(SampleLod(float2(0.5, 0.5), _ScopeMips), LumW), 1e-4);
                        float gain = clamp(_NvTarget / avg, _GainMin, _GainMax);
                        float l = dot(img, LumW) * gain;
                        l += max(0, dot(SampleLod(uv, min(4, _ScopeMips)), LumW) * gain - 1) * _HaloStrength;
                        float dark = saturate(gain / _GainMax);
                        l += noise * _GrainAmount * (0.6 + 1.6 * dark);
                        l += step(0.9985 - 0.002 * dark, Hash(floor(uv * 150) + tick * 1.7)) * 0.5; // étincelles du tube
                        l = saturate(l) * (1 - 0.35 * r2);
                        half3 deep = _Palette > 0.5 ? half3(0.42, 0.55, 0.72) : half3(0.06, 0.62, 0.16);
                        half3 bright = _Palette > 0.5 ? half3(0.92, 0.97, 1.0) : half3(0.62, 1.0, 0.60);
                        img = l * lerp(deep, bright, l);
                    }
                    else
                    {
                        // Thermique : les points du capteur, une trame à peine visible.
                        const float cells = 300;
                        float2 cell = (floor(uv * cells) + 0.5) / cells;
                        float t = lerp(SampleLod(cell, 0).r, SampleLod(uv, min(1.5, _ScopeMips)).r, 0.45);
                        // Contraste réglé tout seul : la moyenne au tiers de l'échelle, le décor étalé autour ; le très chaud plafonne en douceur.
                        half avg = SampleLod(float2(0.5, 0.5), _ScopeMips).r;
                        half lo = 1, hi = 0;
                        for (int g = 0; g < 9; g++)
                        {
                            half at = SampleLod(0.2 + 0.3 * float2(g % 3, g / 3), max(_ScopeMips - 3, 0)).r;
                            lo = min(lo, at);
                            hi = max(hi, at);
                        }
                        t = 0.36 + (t - avg) * clamp(0.42 / (hi - lo + 0.02), 1.3, 3.2);
                        t = t > 0.6 ? 0.6 + 0.4 * (1 - exp(-(t - 0.6) * 2.4)) : t;
                        t = saturate(t + noise * _GrainAmount * 0.45);
                        t += (Hash(float2(floor(uv.x * cells), 7)) - 0.5) * 0.018;
                        if (_Palette > 0.5) t = 1 - t;
                        img = saturate(t) * half3(0.97, 0.99, 1.0);
                    }
                }

                if (_Active > 0.5)
                {
                    float2 aq = abs(q);
                    float line_ = _LineWidth;
                    if (_Mode > 1.5)
                    {
                        // Croix de l'écran : claire, cernée de noir, le milieu libre autour d'un point.
                        float arm = step(0.07, max(aq.x, aq.y)) * step(max(aq.x, aq.y), 0.5);
                        float cross_ = max(max(Band(q.x, line_ * 1.3), Band(q.y, line_ * 1.3)) * arm, 1 - smoothstep(0.010, 0.016, r));
                        float rim = max(max(Band(q.x, line_ * 3.2), Band(q.y, line_ * 3.2)) * arm, 1 - smoothstep(0.022, 0.030, r));
                        img = lerp(lerp(img, half3(0, 0, 0), rim * 0.8), half3(1, 1, 1), cross_);
                        if (_Info > 0.5)
                        {
                            // Écrit par la lunette (ScopeScreen) : cap, distance, grossissement ; l'échelle de chaleur suit la palette.
                            half4 said = SAMPLE_TEXTURE2D_LOD(_InfoTex, sampler_InfoTex, q * 0.5 + 0.5, 0);
                            half ink = lerp(said.r, _Palette > 0.5 ? 1 - said.r : said.r, saturate(said.b));
                            img = lerp(img, ink.xxx * 0.92, said.a);
                        }
                    }
                    else
                    {
                        // Croix gravée : fils fins, branches épaisses à gauche, à droite et en bas.
                        float thick = line_ * 4;
                        float reticle = max(Band(q.y, line_), Band(q.x, line_));
                        reticle = max(reticle, Band(q.y, thick) * step(0.52, aq.x));
                        reticle = max(reticle, Band(q.x, thick) * step(0.52, -q.y));
                        float mil = _MilUnits;
                        if (_ReticleStyle > 0.5)
                        {
                            // Un trait par millième, plus long tous les cinq.
                            float2 n = round(q / mil);
                            float2 far = step(0.5, abs(n)) * step(aq, 0.5);
                            float2 len = lerp(0.010, 0.026, step(abs(fmod(abs(n), 5)), 0.5));
                            float2 at = abs(q - n * mil);
                            float w = max(fwidth(q.x), 1e-5);
                            float2 tickm = 1 - smoothstep(line_ * 0.8 - w, line_ * 0.8 + w, at);
                            reticle = max(reticle, tickm.x * far.x * step(aq.y, len.x));
                            reticle = max(reticle, tickm.y * far.y * step(aq.x, len.y));
                        }
                        else
                        {
                            // Repères de chute sous le centre, de plus en plus étroits.
                            for (int k = 1; k <= 4; k++)
                                reticle = max(reticle, Band(q.y + mil * 5 * k, line_) * step(aq.x, 0.075 - 0.013 * k));
                        }
                        img = lerp(img, _ReticleColor.rgb, reticle * _ReticleColor.a);
                        // Centre éclairé.
                        float lit = max(Band(q.x, line_ * 1.4) * step(aq.y, 0.05), Band(q.y, line_ * 1.4) * step(aq.x, 0.05));
                        if (_Mode < 0.5) img = lerp(img, half3(1.6, 0.10, 0.05), lit) + half3(0.35, 0.02, 0.01) * exp(-r / 0.022);
                    }
                }
                return half4(img * vis, 1);
            }
            ENDHLSL
        }
    }
}
