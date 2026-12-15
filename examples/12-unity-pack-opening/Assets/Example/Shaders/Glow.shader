// Additive light around a rectangle: card halos, the pack's charge glow. HDR colour feeds bloom.
Shader "Fortuitous/Glow"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Inner ("Inner half size (uv)", Vector) = (0.3, 0.4, 0, 0)
        _Falloff ("Falloff", Float) = 12
        _Prismatic ("Prismatic", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Color; float4 _Inner; float _Falloff; float _Prismatic;
            CBUFFER_END

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float2 q = abs(p) - _Inner.xy;
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0);
                float g = exp(-max(d, 0) * _Falloff) * saturate(1 - max(abs(p.x), abs(p.y)) * 2);
                g *= saturate(d * 60 + 1);
                float3 c = _Color.rgb;
                float ang = atan2(p.y, p.x) / 6.2831853;
                c = lerp(c, Hue(frac(ang + _Time.y * 0.3)) * max(max(c.r, c.g), c.b), _Prismatic);
                return half4(c * g * _Color.a, 0);
            }
            ENDHLSL
        }
    }
}
