// Éclats de vitre au sol : presque transparents, la tranche et les reflets prennent la lumière du lieu.
Shader "VRFPS/Shard"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            V vert(A i)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.w = TransformObjectToWorld(i.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 flat = normalize(cross(ddx(i.w), ddy(i.w)));
                float3 v = normalize(GetWorldSpaceViewDir(i.w)), n = normalize(lerp(flat * sign(dot(flat, v)), i.n * sign(dot(i.n, v)), 0.35));
                half rim = pow(1 - saturate(dot(n, v)), 3);
                Light sun = GetMainLight();
                half3 sky = SampleSH(reflect(-v, n) + float3(0, 0.6, 0));
                half shine = pow(saturate(dot(reflect(-v, n), sun.direction)), 24);
                half a = 0.26 + 0.45 * rim;
                half3 c = sky * half3(0.80, 0.95, 1.0) * (0.42 + 0.70 * rim) + sun.color * shine * 0.9;
                return half4(c, a);
            }
            ENDHLSL
        }
    }
}
