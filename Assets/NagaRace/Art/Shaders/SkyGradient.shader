// 空（スカイボックス）。地平線は白っぽく、天頂は澄んだ青。太陽のまわりはやわらかく明るい。
Shader "NagaRace/SkyGradient"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.36, 0.62, 0.92, 1)
        _HorizonColor ("Horizon", Color) = (0.86, 0.93, 0.98, 1)
        _BottomColor ("Bottom", Color) = (0.74, 0.83, 0.80, 1)
        _SunColor ("Sun Glow", Color) = (1.0, 0.95, 0.82, 1)
        _SunSize ("Sun Glow Size", Range(1, 64)) = 10
        _CloudColor ("Cloud", Color) = (1, 1, 1, 1)
        _CloudAmount ("Cloud Amount", Range(0, 1)) = 0.45
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _HorizonColor;
                half4 _BottomColor;
                half4 _SunColor;
                half _SunSize;
                half4 _CloudColor;
                half _CloudAmount;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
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

            float Fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int k = 0; k < 5; k++)
                {
                    v += Noise(p) * a;
                    p = p * 2.07 + 13.1;
                    a *= 0.5;
                }
                return v;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.dir = input.positionOS.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.dir);
                float up = d.y;
                half3 sky = up >= 0
                    ? lerp(_HorizonColor.rgb, _TopColor.rgb, pow(saturate(up), 0.55))
                    : lerp(_HorizonColor.rgb, _BottomColor.rgb, saturate(-up * 4.0));

                Light sun = GetMainLight();
                float sunDot = saturate(dot(d, sun.direction));
                sky += _SunColor.rgb * (pow(sunDot, _SunSize) * 0.35 + pow(sunDot, 600.0) * 1.5);

                // やわらかい雲（上空だけ）。ゆっくり流れる
                if (up > 0.02)
                {
                    float2 uv = d.xz / (up + 0.15) * 0.9 + float2(_Time.y * 0.004, _Time.y * 0.002);
                    float c = Fbm(uv);
                    float cloud = smoothstep(1.0 - _CloudAmount, 1.0 - _CloudAmount + 0.25, c) * saturate(up * 6.0);
                    half3 cloudColor = lerp(_CloudColor.rgb * 0.86, _CloudColor.rgb, saturate(c * 1.4));
                    sky = lerp(sky, cloudColor, cloud * 0.85);
                }

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
