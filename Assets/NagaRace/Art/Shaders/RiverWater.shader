// 川の水面（06 §13【Q-17】）。流れの地図を頂点データで受け取り、見た目と内部の流れを一致させる。
//   uv0 = (横位置 m, 流れ方向の距離 m)
//   uv1 = (流速 m/s, 泡の強さ 0〜1)
//   color = (流心への近さ, 渦の強さ, 深さ, 荒れ)
// 物理演算は使わない。手続き的なノイズを流速で流して見せる。
Shader "NagaRace/RiverWater"
{
    Properties
    {
        _ShallowColor ("Shallow", Color) = (0.36, 0.80, 0.80, 1)
        _DeepColor ("Deep", Color) = (0.10, 0.38, 0.66, 1)
        _FoamColor ("Foam", Color) = (0.97, 0.99, 1.0, 1)
        _SkyColor ("Sky Reflection", Color) = (0.78, 0.90, 1.0, 1)
        _FlowScroll ("Flow Scroll", Float) = 0.35
        _RippleScale ("Ripple Scale", Float) = 0.45
        _Specular ("Specular", Range(0, 2)) = 0.9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half4 _FoamColor;
                half4 _SkyColor;
                float _FlowScroll;
                float _RippleScale;
                half _Specular;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv0 : TEXCOORD1;
                float2 uv1 : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fogFactor : TEXCOORD4;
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
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 4; k++)
                {
                    v += Noise(p) * amp;
                    p = p * 2.03 + float2(17.1, 9.7);
                    amp *= 0.5;
                }
                return v;
            }

            // 流れ方向（uv.y）に引き伸ばした波。速い流れほど速く流れる
            float Ripple(float2 uv, float scroll)
            {
                float2 p = float2(uv.x * 0.8, (uv.y - scroll) * 0.3) * _RippleScale;
                float2 q = float2(uv.x * 1.5 + 3.1, (uv.y - scroll * 1.35) * 0.6) * _RippleScale;
                return Fbm(p) * 0.65 + Fbm(q) * 0.35;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                // 荒れた所と渦は水面をわずかに揺らす
                float t = _Time.y;
                float wobble = (sin(positionWS.x * 0.9 + t * 2.3) + sin(positionWS.z * 0.7 - t * 3.1)) * 0.025;
                positionWS.y += wobble * (0.4 + input.color.a * 1.6 + input.color.g * 2.0);
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.uv0 = input.uv0;
                o.uv1 = input.uv1;
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float speed = i.uv1.x;
                float scroll = t * speed * _FlowScroll;
                float2 uv = i.uv0;
                half core = i.color.r;
                half whirl = i.color.g;
                half depth = i.color.b;
                half rough = i.color.a;

                // 渦は中心まわりに回して見せる（局所的に座標をねじる）
                float swirl = whirl * (t * 2.0 + Noise(uv * 0.3) * 6.0);
                float2 suv = uv + float2(sin(swirl), cos(swirl)) * whirl * 1.5;

                // 波の高さ → 法線（有限差分）
                float h = Ripple(suv, scroll);
                float hx = Ripple(suv + float2(0.15, 0), scroll);
                float hy = Ripple(suv + float2(0, 0.15), scroll);
                float bump = 0.55 + rough * 1.1 + whirl * 0.8;
                float3 n = normalize(float3((h - hx) * bump * 6.0, 1.0, (h - hy) * bump * 6.0));

                // 水の色: 浅い所は明るい青緑、深い所は濃い青。流心は少し明るい
                half3 water = lerp(_ShallowColor.rgb, _DeepColor.rgb, saturate(depth));
                water = lerp(water, water * 1.12 + 0.03, core * 0.6);
                water *= lerp(1.0, 0.82, whirl);

                // 流心の白い筋: 流れ方向に長く伸びた明るい線
                float streakNoise = Noise(float2(uv.x * 1.8 + 7.0, (uv.y - scroll * 1.6) * 0.07));
                float streak = smoothstep(0.7, 0.86, streakNoise) * core;
                // 細かい白波（荒れ・速さで増える）
                float chop = smoothstep(0.74, 0.9, Fbm(float2(uv.x * 0.9, (uv.y - scroll * 1.8) * 0.35))) * saturate(rough * 1.2 + core * 0.25);

                // 泡: 岩まわり・岸際・渦で、流れに乗って崩れていく
                float foamField = Fbm(float2(uv.x * 2.2, (uv.y - scroll * 1.2) * 1.4) + t * 0.15);
                // 泡の縁はやわらかく（切り絵のような硬い縁にしない）
                float foam = smoothstep(1.05 - i.uv1.y * 0.85, 1.35 - i.uv1.y * 0.85, foamField + i.uv1.y * 0.3) * 0.85;
                foam = max(foam, smoothstep(0.55, 0.75, foamField) * whirl * 0.8);

                // 光: 太陽の照り返しと空の映り込み
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(n, halfDir)), 96.0) * _Specular;
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), 4.0);
                half shadow = lerp(0.65, 1.0, mainLight.shadowAttenuation);
                half diffuse = saturate(dot(n, mainLight.direction)) * 0.35 + 0.65;

                half3 color = water * diffuse * shadow * mainLight.color;
                color = lerp(color, _SkyColor.rgb, fresnel * 0.35);
                color += (streak * 0.22 + chop * 0.18) * _FoamColor.rgb;
                color = lerp(color, _FoamColor.rgb * (0.85 + 0.15 * shadow), saturate(foam));
                color += spec * mainLight.color * shadow;

                color = MixFog(color, i.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };

            V DepthVert(A input)
            {
                V o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }

    FallBack Off
}
