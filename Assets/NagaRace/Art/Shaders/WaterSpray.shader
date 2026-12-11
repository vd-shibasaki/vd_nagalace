// 水しぶき・泡の粒（パーティクル用）。テクスチャを使わず、uv から「縁が崩れた白い泡のかたまり」を描く。
// 上側は日なたの白、下側は水色の陰にして立体感を出す。色とアルファは _BaseColor × 頂点カラー（粒の色・寿命での薄まり）。
// 縁の崩れはワールド座標のノイズなので、粒ごとに形が少しずつ違って見える。
Shader "NagaRace/WaterSpray"
{
    Properties
    {
        _BaseColor ("Light Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Color", Color) = (0.62, 0.84, 0.94, 1)
        _Breakup ("Edge Breakup", Range(0, 1)) = 0.55
        _NoiseScale ("Noise Scale", Float) = 3.0
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadeColor;
                half _Breakup;
                float _NoiseScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), u.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), u.x), u.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                // 縁の崩れ: 粗いノイズ + 細かいノイズ。ワールド座標なので粒ごとに違う形になる
                float2 w = i.positionWS.xz * _NoiseScale + i.positionWS.y * 1.7;
                float n = Noise(w + p * 2.3) * 0.65 + Noise(w * 2.1 + p * 4.7 + 11.3) * 0.35;
                float edge = r + (n - 0.5) * _Breakup;
                // 縁はくっきり（アニメ調の水しぶき）。霧のようにぼかさない
                half body = 1.0 - smoothstep(0.6, 0.68, edge);
                // まわりに飛び散る小さな水滴（かたまりの外側にだけ、点々と）
                float2 dp = p * 5.0 + w * 0.7;
                float drop = Noise(dp);
                half droplets = smoothstep(0.8, 0.86, drop) * smoothstep(1.0, 0.75, r) * (1.0 - body);
                half alpha = saturate(body + droplets);

                // 上が明るく、下と縁が水色の陰（立体のかたまりに見せる）
                half light = saturate(0.6 + p.y * 0.55 + (n - 0.5) * 0.6 - r * 0.35);
                light = smoothstep(0.25, 0.55, light);
                half3 rgb = lerp(_ShadeColor.rgb, _BaseColor.rgb, max(light, droplets));
                half4 c = half4(rgb, alpha) * i.color;
                c.rgb = MixFog(c.rgb, i.fogFactor);
                return c;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
