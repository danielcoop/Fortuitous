// The booster wrapper: printed art under crinkled, iridescent foil that answers the camera.
Shader "Fortuitous/Foil"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Charge ("Charge", Float) = 0
        _Tint ("Edge tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Common.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST; float _Charge; float4 _Tint;
            CBUFFER_END

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);
                float2 crinkle = float2(Noise(i.uv * float2(30, 45)), Noise(i.uv * float2(45, 30) + 7)) - 0.5;
                n = normalize(n + float3(crinkle * 0.35, 0));
                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                float3 l = normalize(float3(-0.4, 0.7, -0.6));
                float ndv = saturate(dot(n, v));
                float spec = pow(saturate(dot(reflect(-l, n), v)), 24);
                float3 rainbow = Hue(frac(ndv * 2.2 + i.uv.y * 0.6 + _Time.y * 0.03));
                float3 c = t.rgb * (0.55 + 0.55 * ndv);
                c = lerp(c, c * 0.6 + rainbow * 0.5, t.a * 0.22);
                c += spec * (0.8 + rainbow * 0.6) * (0.3 + t.a * 0.6);
                c += _Tint.rgb * pow(1 - ndv, 3) * 0.6;
                c += _Tint.rgb * _Charge * (0.5 + 0.5 * sin(_Time.y * 30)) * 0.6;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
