// God rays behind a big reveal, and the burst out of a torn pack.
Shader "Fortuitous/Rays"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Count ("Count", Float) = 9
        _Spin ("Spin", Float) = 0.3
        _Prismatic ("Prismatic", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }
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
                float4 _Color; float _Count; float _Spin; float _Prismatic;
            CBUFFER_END

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv - 0.5;
                float r = length(p) * 2;
                float a = atan2(p.y, p.x);
                float rays = pow(saturate(sin(a * _Count + _Time.y * _Spin) * 0.5 + 0.5), 5);
                rays += 0.5 * pow(saturate(sin(a * _Count * 1.7 - _Time.y * _Spin * 1.3) * 0.5 + 0.5), 8);
                float fall = saturate(1 - r);
                float3 c = lerp(_Color.rgb, Hue(frac(a / 6.2831853 + _Time.y * 0.2)) * 2, _Prismatic);
                return half4(c * (rays * fall * fall + fall * fall * fall * 0.6) * _Color.a, 0);
            }
            ENDHLSL
        }
    }
}
