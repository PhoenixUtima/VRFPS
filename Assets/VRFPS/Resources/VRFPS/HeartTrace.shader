// Tracé du cœur : une ligne lumineuse lue dans une liste de points ; elle s'efface devant la tête qui avance. À l'écran comme au poignet.
Shader "VRFPS/HeartTrace"
{
    Properties
    {
        _MainTex ("", 2D) = "white" {}
        _Color ("Couleur", Color) = (1, 1, 1, 1)
        _Head ("Tête", Float) = 0
        _Aspect ("Largeur sur hauteur", Float) = 5
        _Thick ("Trait (part de la hauteur)", Float) = 0.05
        _Back ("Fond", Float) = 0.4
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #define COUNT 192
            float _Points[COUNT];
            float4 _Color;
            float _Head, _Aspect, _Thick, _Back;
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(appdata_img v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.p = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }
            float2 At(int i) { return float2(i / (COUNT - 1.0) * _Aspect, 0.3 + _Points[clamp(i, 0, COUNT - 1)] * 0.58); }
            fixed4 frag(V i) : SV_Target
            {
                float2 q = float2(i.uv.x * _Aspect, i.uv.y);
                int mid = (int)(i.uv.x * (COUNT - 1));
                float best = 10;
                for (int k = -3; k <= 3; k++)
                {
                    int n = mid + k;
                    if (n < 0 || n >= COUNT - 1) continue;
                    float2 a = At(n), b = At(n + 1) - a, d = q - a;
                    best = min(best, length(d - b * saturate(dot(d, b) / dot(b, b))));
                }
                // Derrière la tête, le tracé est frais ; juste devant, il n'y a rien.
                float age = frac((_Head - i.uv.x * COUNT) / COUNT);
                float fresh = smoothstep(1.0, 0.86, age) * (0.45 + 0.55 * (1 - age));
                float soft = max(fwidth(q.y), 0.001);
                float lineA = smoothstep(_Thick + soft, _Thick - soft, best) * fresh;
                float glow = exp(-best / (_Thick * 2.5)) * 0.35 * fresh;
                float edge = saturate(min(i.uv.x, 1 - i.uv.x) * 8) * saturate(min(i.uv.y, 1 - i.uv.y) * 5);
                float a = max(lineA, glow) * _Color.a, back = _Back * edge * _Color.a;
                float all = a + back * (1 - a);
                return fixed4(_Color.rgb * a / max(all, 0.001), all);
            }
            ENDCG
        }
    }
}
