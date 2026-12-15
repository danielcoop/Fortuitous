// The backdrop: a gradient sky with stars, a moon or sun, and drifting mist.
Shader "Fortuitous/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0, 0, 0, 1)
        _Bottom ("Bottom", Color) = (0, 0, 0, 1)
        _Mist ("Mist", Color) = (0, 0, 0, 0)
        _Orb ("Orb colour", Color) = (1, 1, 1, 1)
        _OrbPos ("Orb position (uv) and radius", Vector) = (0.7, 0.75, 0.06, 0)
        _Stars ("Stars", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry-100" }
        Pass
        {
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Top; float4 _Bottom; float4 _Mist; float4 _Orb; float4 _OrbPos; float _Stars;
            CBUFFER_END

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float3 c = lerp(_Bottom.rgb, _Top.rgb, smoothstep(0.0, 1.0, uv.y));
                float2 sp = uv * float2(160, 90);
                float s = Hash21(floor(sp));
                float tw = 0.5 + 0.5 * sin(_Time.y * (1.5 + s * 3) + s * 40);
                float2 f = frac(sp) - 0.5;
                c += step(0.985, s) * tw * saturate(1 - length(f) * 3) * 2.5 * _Stars * smoothstep(0.35, 0.8, uv.y);

                float2 o = (uv - _OrbPos.xy) * float2(1.78, 1);
                float d = length(o);
                c += _Orb.rgb * (exp(-d * 9) * 0.6 + smoothstep(_OrbPos.z, _OrbPos.z - 0.004, d) * 1.5) * _Orb.a;

                float m = Noise(uv * float2(4, 10) + float2(_Time.y * 0.02, 0)) * Noise(uv * float2(9, 20) - float2(_Time.y * 0.035, 0));
                c += _Mist.rgb * m * _Mist.a * smoothstep(0.7, 0.1, uv.y);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
