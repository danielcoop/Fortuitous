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

            // The font atlas has no mipmaps, so small text would alias. Average a 4 x 4 grid of
            // samples across the pixel's footprint in the atlas instead: a box filter that is
            // as sharp as the screen allows at every size.
            half4 Frag(Varyings i) : SV_Target
            {
                float2 dx = ddx(i.uv), dy = ddy(i.uv);
                float a = 0;
                [unroll] for (int y = 0; y < 4; y++)
                {
                    [unroll] for (int x = 0; x < 4; x++)
                    {
                        float2 o = (float2(x, y) + 0.5) / 4 - 0.5;
                        a += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + dx * o.x + dy * o.y).a;
                    }
                }

                a /= 16;
                return half4(i.color.rgb * _Boost, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
