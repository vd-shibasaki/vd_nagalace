// 川の水面（06 §13【Q-17】）。流れの地図を頂点データで受け取り、見た目と内部の流れを一致させる。
//   uv0 = (横位置 m, 流れ方向の距離 m)
//   uv1 = (流速 m/s, 泡の強さ 0〜1)
//   uv2 = (川幅の端から外へ何 m か, 岸の泡の線の位置 m + 2)。池など uv2 の無いメッシュは 0（泡の線なし）
//   uv3 = (流れの遅さ 0〜1, 未使用)。岸の遅い帯・岩の裏のよどみ。遅い所は緑がかった濁った色と、ゆっくり漂う泡の粒で見せる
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
        _SlowColor ("Slow Water", Color) = (0.2, 0.44, 0.32, 1)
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
                half4 _SlowColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;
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
                float2 uv2 : TEXCOORD5;
                float2 uv3 : TEXCOORD6;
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
                float2 p = float2(uv.x * 0.8, (uv.y - scroll) * 0.45) * _RippleScale;
                float2 q = float2(uv.x * 1.5 + 3.1, (uv.y - scroll * 1.35) * 0.6) * _RippleScale;
                return Fbm(p) * 0.65 + Fbm(q) * 0.35;
            }

            // 水底のゆらめく光の網目（コースティクス）。ノイズの「谷の線」を2枚重ねて網目にする
            float Caustics(float2 p, float t)
            {
                float a = 1.0 - abs(Noise(p + float2(t * 0.31, t * 0.17)) * 2.0 - 1.0);
                float b = 1.0 - abs(Noise(p * 1.37 + float2(-t * 0.23, t * 0.29) + 4.7) * 2.0 - 1.0);
                return pow(saturate(a), 6.0) + pow(saturate(b), 6.0) * 0.8;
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
                o.uv2 = input.uv2;
                o.uv3 = input.uv3;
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
                // 流れの遅い所: 緑がかった濁った色（遠くからでも「ここは遅い」と分かるように）
                half slow = sqrt(saturate(i.uv3.x));
                water = lerp(water, _SlowColor.rgb, slow * 0.72);

                // 流心の白い筋: 流れ方向に長く伸びた明るい線
                float streakNoise = Noise(float2(uv.x * 1.8 + 7.0, (uv.y - scroll * 1.6) * 0.07));
                float streak = smoothstep(0.78, 0.9, streakNoise) * core * 0.6;
                // 細かい白波（荒れ・速さで増える）
                float chop = smoothstep(0.72, 0.88, Fbm(float2(uv.x * 0.9, (uv.y - scroll * 1.8) * 0.6))) * saturate(rough * 1.2 + core * 0.25);

                // 泡: 岩まわり・岸際・渦で、流れに乗って崩れていく
                float foamField = Fbm(float2(uv.x * 2.2, (uv.y - scroll * 1.2) * 1.4) + t * 0.15);
                // 泡の縁はやわらかく（切り絵のような硬い縁にしない）
                float foam = smoothstep(1.05 - i.uv1.y * 0.85, 1.35 - i.uv1.y * 0.85, foamField + i.uv1.y * 0.3) * 0.85;
                foam = max(foam, smoothstep(0.55, 0.75, foamField) * whirl * 0.8);

                // 浅い所（岸寄り・浅い瀬）ほど、水底のゆらめく光の網目が見える
                half shallow = saturate(1.0 - depth * 1.4);
                float caustic = Caustics(float2(uv.x * 0.9, (uv.y - scroll * 0.25) * 0.55), t);
                water += caustic * (0.05 + shallow * 0.16) * half3(0.85, 1.0, 1.0);

                // 岸の白い泡の線（岸に寄せては返す）。uv2.x = 川幅の端から外へ何 m か、uv2.y − 2 = 線の位置（石垣の足元 / 砂の岸の水際）
                half shoreOn = step(1.0, i.uv2.y);
                float shoreDist = (i.uv2.y - 2.0) - i.uv2.x;
                float lap = sin(t * 1.3 + uv.y * 0.21) * 0.16 + sin(t * 0.7 - uv.y * 0.53) * 0.08;
                float breakup = Noise(float2(uv.y * 0.9 - t * 0.4, uv.x * 0.5));
                float shoreLine = smoothstep(0.02, 0.12, shoreDist + lap) * (1.0 - smoothstep(0.28, 0.5, shoreDist + lap));
                float shoreLine2 = smoothstep(0.75, 0.85, shoreDist + lap * 1.6) * (1.0 - smoothstep(0.9, 1.05, shoreDist + lap * 1.6)) * step(0.45, breakup);
                float shoreFoam = saturate(shoreLine * (0.75 + breakup * 0.5) + shoreLine2 * 0.55) * shoreOn;
                foam = max(foam, shoreFoam);

                // 光: 太陽の照り返しと空の映り込み
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float3 halfDir = normalize(mainLight.direction + viewDir);
                float spec = pow(saturate(dot(n, halfDir)), 96.0) * _Specular;
                float fresnel = pow(1.0 - saturate(dot(n, viewDir)), 4.0);
                half shadow = lerp(0.65, 1.0, mainLight.shadowAttenuation);
                half diffuse = saturate(dot(n, mainLight.direction)) * 0.35 + 0.65;

                half3 color = water * diffuse * shadow * mainLight.color;
                // 空の映り込み: 反射の向きで上の濃い青〜地平の白っぽい青。水面寄りのカメラ（リザルト）でも波の濃淡が出る
                float3 r = reflect(-viewDir, n);
                half3 skyRefl = lerp(_SkyColor.rgb, _SkyColor.rgb * half3(0.62, 0.8, 1.0), saturate(r.y * 2.2));
                color = lerp(color, skyRefl, fresnel * 0.42);
                // 太陽のきらめき（反射の向きが日に近い所。ブルームで光る）
                float glintSun = pow(saturate(dot(r, mainLight.direction)), 220.0) * (0.6 + fresnel);
                color += glintSun * mainLight.color * 2.2 * shadow * (1.0 - foam);
                color += (streak * 0.22 + chop * 0.18) * _FoamColor.rgb;
                color = lerp(color, _FoamColor.rgb * (0.85 + 0.15 * shadow), saturate(foam));
                color += spec * mainLight.color * shadow;

                // 波の山の明るい縁（アニメ調の水。art_reference の明るくきらめく川）
                color += smoothstep(0.56, 0.62, h) * (1.0 - smoothstep(0.66, 0.76, h)) * 0.13 * shadow * half3(0.8, 1.0, 1.0);
                // きらめき: 細かい点が流れに乗って光っては消える（日の当たる所だけ）
                float2 sp = float2(uv.x * 3.1, (uv.y - scroll * 1.1) * 1.3);
                float glint = Noise(sp * 2.0 + float2(0, t * 0.7)) * Noise(sp * 3.7 - float2(t * 0.5, 0));
                float sparkle = smoothstep(0.7, 0.86, glint) * (0.5 + fresnel * 1.5) * shadow * (1.0 - foam);
                color += sparkle * mainLight.color * 0.8;

                // 遅い所に漂う泡の粒（流れに乗らず、ゆっくりその場で揺れる）
                float2 dp = float2(uv.x * 1.6, uv.y * 0.9 - t * 0.25);
                float dots = smoothstep(0.82, 0.9, Noise(dp * 2.3)) * smoothstep(0.3, 0.7, Noise(dp * 0.7 + 5.0));
                color = lerp(color, _FoamColor.rgb * 0.92, dots * slow * 0.7);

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
