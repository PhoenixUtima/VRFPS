// Invisible à l'œil : seule la lunette thermique, qui remplace les matières, le dessine. Pour les flammes, transparentes.
Shader "VRFPS/HeatOnly"
{
    Properties { [HideInInspector] _Cutoff ("Vu par VRFPS/Heat", Float) = 0.5 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ColorMask 0
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 p : POSITION) : SV_POSITION { return float4(2, 2, 2, 1); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
