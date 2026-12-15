// TextMesh text that is depth-tested like everything else, and may glow (HDR vertex colour).
Shader "Fortuitous/Text"
{
    Properties
    {
        _MainTex ("Font texture", 2D) = "white" {}
        _Boost ("HDR boost", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Boost;
            CBUFFER_END

            half4 Frag(Varyings i) : SV_Target
            {
                float a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                return half4(i.color.rgb * _Boost, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
