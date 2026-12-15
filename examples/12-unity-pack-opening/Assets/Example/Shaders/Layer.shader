// A silhouette layer of scenery: tinted, fogged towards the sky, swaying or drifting.
Shader "Fortuitous/Layer"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Rim ("Rim light", Color) = (0, 0, 0, 0)
        _Drift ("Drift", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float4 _Tint; float4 _Rim; float _Drift;
            CBUFFER_END

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                uv.x += sin(_Time.y * 0.1 + _Drift * 3) * 0.02 * _Drift;
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                float above = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, 0.02)).a;
                float3 c = t.rgb * _Tint.rgb + _Rim.rgb * saturate(t.a - above) * _Rim.a;
                return half4(c, t.a * _Tint.a);
            }
            ENDHLSL
        }
    }
}
