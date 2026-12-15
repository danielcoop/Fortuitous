// A card face or back. Alpha of the texture is the holo mask: where the foil rainbow and the
// sweeping sheen may show. Corners are rounded here rather than in the mesh.
Shader "Fortuitous/Card"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Holo ("Holo", Float) = 0
        _Sheen ("Sheen", Float) = 0
        _Flash ("Flash", Float) = 0
        _Prismatic ("Prismatic", Float) = 0
        _Dim ("Dim", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Holo; float _Sheen; float _Flash; float _Prismatic; float _Dim;
            CBUFFER_END

            half4 Frag(Varyings i) : SV_Target
            {
                float2 q = abs(i.uv - 0.5) * float2(63, 88) - (float2(31.5, 44) - 3.2);
                clip(3.2 - (length(max(q, 0)) + min(max(q.x, q.y), 0)));

                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                float3 n = normalize(i.normalWS);
                float3 c = t.rgb;
                float tilt = dot(v, float3(1, 0.6, 0)) - dot(n, float3(1, 0.6, 0));

                float h = i.uv.x * 0.9 + i.uv.y * 0.7 + tilt * 1.6 + _Time.y * 0.04;
                float3 rainbow = Hue(frac(h));
                float holo = saturate(_Holo) * t.a;
                float grain = 0.85 + 0.3 * Noise(i.uv * 180);
                c = lerp(c, c * 0.55 + rainbow * 0.75 * grain, holo * 0.6);
                c += rainbow * _Prismatic * 0.35 * t.a * (0.6 + 0.4 * sin(_Time.y * 2 + i.uv.y * 8));

                float band = (i.uv.x + i.uv.y * 0.6) - (frac(_Time.y * 0.22) * 3.2 - 0.6) - tilt * 0.8;
                c += exp(-band * band * 90) * _Sheen * t.a * (1.2 + rainbow);

                c = c * _Dim + _Flash;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
