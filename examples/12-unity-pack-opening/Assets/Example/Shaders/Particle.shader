// Additive particles: a texture's alpha times the particle's HDR colour.
Shader "Fortuitous/Particle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Boost ("HDR boost", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+10" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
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
                return half4(i.color.rgb * i.color.a * a * _Boost, 0);
            }
            ENDHLSL
        }
    }
}
