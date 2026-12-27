// Écritures de l'écran passées par la même petite caméra que l'image : courbure, franges de couleur, bavement, grain, coins sombres.
// _MainTex : les écritures seules, déjà multipliées par leur transparence.
Shader "VRFPS/OverlayFilm"
{
    Properties { _MainTex ("", 2D) = "black" {} _Weight ("Force", Float) = 1 _Tear ("Image déchirée", Float) = 0 _Beat ("Hasard", Float) = 0 _Lens ("Vraie courbure de l'objectif : angle, pente, échelle, force", Vector) = (1, 1, 1, 0) }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Overlay" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _Weight, _Tear, _Beat;
            float4 _Lens;
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            // Un trait lu sur la pellicule : le milieu, ses voisins, et une traînée vers la droite.
            float4 read(float2 uv)
            {
                float2 px = float2(_MainTex_TexelSize.x * max(1, _MainTex_TexelSize.w / 900.0) * 0.8, 0);
                float4 c = tex2D(_MainTex, uv) * 0.72 + (tex2D(_MainTex, uv + px * 1.2) + tex2D(_MainTex, uv - px * 1.2)) * 0.14;
                return c + (tex2D(_MainTex, uv - px * 4) * 0.10 + tex2D(_MainTex, uv - px * 7) * 0.06);
            }
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 c = i.uv - 0.5;
                float r2 = dot(c, c);
                float r = max(sqrt(r2), 1e-4);
                float bent = atan(r / _Lens.z * _Lens.y) / (_Lens.x * r); // la même formule que l'image
                float2 uv = 0.5 + c * lerp(1 + 0.20 * _Weight * (0.5 - r2), lerp(1, bent, _Weight), _Lens.w);
                float band = floor(i.uv.y * 34 + _Beat * 7);
                uv.x += _Tear * 0.09 * (hash(float2(band, _Beat)) - 0.5) * step(0.45, hash(float2(band + 9, _Beat)));
                float2 split = c * r2 * 0.0045 * _Weight + float2((0.0004 + 0.0008 * _Lens.w) * _Weight + 0.006 * _Tear, 0);
                float4 g = read(uv), r = read(uv + split), b = read(uv - split);
                float4 o = float4(r.r, g.g, b.b, max(g.a, max(r.a, b.a) * 0.8));
                float2 cell = floor(i.uv * _MainTex_TexelSize.zw / max(1, _MainTex_TexelSize.w / 620.0));
                float grain = hash(cell + floor(_Time.y * 24) * 17.0);
                o.rgb *= lerp(1, 0.92 + 0.26 * grain, _Weight);
                o.rgb *= lerp(1, lerp(1.06, 0.84, saturate(r2 * 2.0)), _Weight);
                o.a = saturate(o.a);
                return o;
            }
            ENDCG
        }
    }
}
