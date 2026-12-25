// Point rouge / holo collimaté : la direction œil → fragment donne des coordonnées angulaires 2D
// (degrés, sur les axes droite / haut du viseur) où l'on dessine le réticule. Calculé par œil
// (GetCameraPositionWS en stéréo instancié), donc le réticule reste sur la cible quand la tête bouge.
// _ReticleType (Core.Reticle) : 0 point, 1 point + cercle, 2 chevron, 3 cercle + point, 4 cercle + croix,
// 5 triangle, 6 fer à cheval. Couleur et forme propres à chaque exemplaire (MaterialPropertyBlock).
Shader "VRFPS/ReflexSight"
{
    Properties
    {
        _ReticleColor ("Reticle Color", Color) = (1, 0.12, 0.06, 1)
        _Intensity ("Reticle Intensity", Float) = 3
        _GlassTint ("Glass Tint (alpha = opacity)", Color) = (0.55, 0.75, 1, 0.07)
        _DotRadiusDeg ("Dot Radius (deg)", Float) = 0.1
        _RingRadiusDeg ("Ring Radius (deg, 0 = none)", Float) = 0
        _RingWidthDeg ("Ring Width (deg)", Float) = 0.07
        _ReticleType ("Reticle Type (Core.Reticle)", Float) = 0
        _LineWidthDeg ("Line Width (deg)", Float) = 0.07
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "ReflexSight"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ReticleColor;
                half _Intensity;
                half4 _GlassTint;
                float _DotRadiusDeg;
                float _RingRadiusDeg;
                float _RingWidthDeg;
                float _ReticleType;
                float _LineWidthDeg;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 axisWS : TEXCOORD1;
                float3 rightWS : TEXCOORD2;
                float3 upWS : TEXCOORD3;
                float2 glass : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.glass = v.positionOS.xy;
                o.axisWS = TransformObjectToWorldDir(float3(0, 0, 1));
                o.rightWS = TransformObjectToWorldDir(float3(1, 0, 0));
                o.upWS = TransformObjectToWorldDir(float3(0, 1, 0));
                return o;
            }

            // Distances (degrés) aux formes, dans le plan angulaire du viseur.
            float SegDist(float2 p, float2 a, float2 b)
            {
                float2 ab = b - a;
                float t = saturate(dot(p - a, ab) / dot(ab, ab));
                return length(p - a - ab * t);
            }

            float Fill(float d, float halfW, float aa) { return 1 - smoothstep(halfW - aa, halfW + aa, d); }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 viewDir = normalize(i.positionWS - GetCameraPositionWS());
                float3 axis = normalize(i.axisWS);
                float fwd = dot(viewDir, axis);
                // Coordonnées angulaires (degrés) : atan2 précis aux très petits angles.
                float2 p = degrees(float2(atan2(dot(viewDir, normalize(i.rightWS)), fwd),
                                          atan2(dot(viewDir, normalize(i.upWS)), fwd)));
                float r = length(p);
                float aa = max(max(fwidth(p.x), fwidth(p.y)), 1e-4);
                int type = (int)round(_ReticleType);
                float lineW = _LineWidthDeg * 0.5;
                float ringW = _RingWidthDeg * 0.5;
                float R = _RingRadiusDeg;

                // Point central (tous sauf chevron et croix, qui marquent le centre eux-mêmes).
                float reticle = (type == 2 || type == 4) ? 0 : Fill(r, _DotRadiusDeg, aa);
                // Cercle : point + cercle, cercle + point, cercle + croix ; fer à cheval = cercle ouvert en bas.
                bool ring = R > 0 && (type == 1 || type == 3 || type == 4 || type == 6 || type == 0);
                if (ring)
                {
                    float ringD = abs(r - R);
                    if (type == 6)
                    {
                        // Ouverture de ±40° autour du bas : on mesure la distance aux extrémités de l'arc.
                        float ang = degrees(atan2(p.x, -p.y));
                        if (abs(ang) < 40)
                        {
                            float2 e = R * float2(sin(radians(40)), -cos(radians(40)));
                            ringD = min(length(p - e), length(p - float2(-e.x, e.y)));
                        }
                    }
                    reticle = max(reticle, Fill(ringD, ringW, aa));
                }
                if (type == 2)
                {
                    // Chevron : V renversé, la pointe sur le point visé.
                    float c = 0.55;
                    float d = min(SegDist(p, float2(0, 0), float2(-c, -c)), SegDist(p, float2(0, 0), float2(c, -c)));
                    reticle = max(reticle, Fill(d, lineW, aa));
                }
                else if (type == 4)
                {
                    // Croix dans le cercle, centre dégagé.
                    float g = 0.18, e = R * 0.82;
                    float d = min(min(SegDist(p, float2(g, 0), float2(e, 0)), SegDist(p, float2(-g, 0), float2(-e, 0))),
                                  min(SegDist(p, float2(0, g), float2(0, e)), SegDist(p, float2(0, -g), float2(0, -e))));
                    reticle = max(reticle, Fill(d, lineW, aa));
                }
                else if (type == 5)
                {
                    // Triangle pointe en haut, centré sur le point visé.
                    float t = 0.95;
                    float2 a0 = float2(0, t), a1 = float2(-t * 0.866, -t * 0.5), a2 = float2(t * 0.866, -t * 0.5);
                    float d = min(SegDist(p, a0, a1), min(SegDist(p, a1, a2), SegDist(p, a2, a0)));
                    reticle = max(reticle, Fill(d, lineW, aa));
                }

                // Halo de la diode autour du point : il se trouve d'un coup d'œil, même sur un petit écran.
                float glow = (type == 2 || type == 4) ? 0 : 0.42 * exp(-max(0, r - _DotRadiusDeg) / 0.11);
                float lit = max(reticle, glow);
                // Traitement de la vitre : reflet bleuté en haut, ambré en bas, bord plus dense.
                float2 g = i.glass;
                float edge = smoothstep(0.36, 0.5, max(abs(g.x), abs(g.y)));
                half3 coat = lerp(half3(1.0, 0.72, 0.42), half3(0.42, 0.66, 1.0), saturate(g.y + 0.5));
                half3 glassCol = lerp(_GlassTint.rgb, coat, 0.6) * (0.35 + 0.65 * saturate(unity_AmbientSky.rgb * 1.6));
                float glassA = saturate(_GlassTint.a + 0.16 * edge + 0.05 * saturate(g.y + g.x));
                half3 col = lerp(glassCol, _ReticleColor.rgb * _Intensity, lit);
                return half4(col, max(glassA, lit));
            }
            ENDHLSL
        }
    }
}
