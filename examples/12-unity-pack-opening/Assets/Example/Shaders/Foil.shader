// The booster wrapper: printed art under metallic foil. Lit by one key light with a sharp
// highlight, a soft rim in the set's colour, and a glint that sweeps across now and then. The
// texture's alpha says how metallic each part of the print is.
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
                float metal = t.a;
                float3 n = normalize(i.normalWS) * (front ? 1 : -1);

                // Gentle, smooth wrinkles: a few long sine ridges, never noise.
                float2 w = float2(
                    sin(i.uv.y * 23 + sin(i.uv.x * 7) * 1.5) + 0.5 * sin(i.uv.y * 51 + i.uv.x * 13),
                    sin(i.uv.x * 19 + sin(i.uv.y * 5) * 1.2));
                n = normalize(n + float3(w * 0.035, 0));

                float3 v = normalize(GetCameraPositionWS() - i.positionWS);
                float3 l = normalize(float3(-0.45, 0.65, -0.6));
                float ndl = saturate(dot(n, l));
                float ndv = saturate(dot(n, v));
                float3 h = normalize(l + v);
                float spec = pow(saturate(dot(n, h)), lerp(18, 90, metal));

                float3 albedo = t.rgb;
                float3 c = albedo * (0.38 + 0.75 * ndl);
                c += spec * lerp(0.15, 1.4, metal) * lerp(float3(1, 1, 1), albedo * 1.6 + 0.2, metal * 0.6);
                c += _Tint.rgb * pow(1 - ndv, 4) * 0.35;

                // A diagonal glint that sweeps across the wrapper every few seconds.
                float band = (i.uv.x * 0.7 + i.uv.y) - (frac(_Time.y * 0.18) * 3.0 - 0.8) - dot(v, float3(0.4, 0.2, 0));
                c += exp(-band * band * 160) * (0.35 + metal * 0.9);

                c += _Tint.rgb * _Charge * (0.55 + 0.45 * sin(_Time.y * 30)) * 0.55;
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
