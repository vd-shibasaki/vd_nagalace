// 地形・岩・草木・遠景に使う、頂点カラーのやわらかいライティング（06 §1 の「ゆるい・まるい」に合わせ、陰影は柔らかく）。
// 半ランバート＋空と地面の環境光＋影＋接地の陰（SSAO）＋霧。テクスチャは使わない。
// 地形の頂点は uv1 = (1, 川からの距離 m) を持つ。そのときだけ、ワールド座標のノイズで草地の色むら・細かな粒・
// 川沿いの土の道・斜面の陰を画素ごとに描く（頂点カラーだけだと 3m の格子の単色に見え、作りかけに見える）。
Shader "NagaRace/VertexColorLit"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _SkyAmbient ("Sky Ambient", Color) = (0.62, 0.72, 0.85, 1)
        _GroundAmbient ("Ground Ambient", Color) = (0.42, 0.40, 0.32, 1)
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0.45
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.45
        _RimColor ("Rim", Color) = (1, 1, 1, 0.12)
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _SkyAmbient;
                half4 _GroundAmbient;
                half _Wrap;
                half _ShadowStrength;
                half4 _RimColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                float2 ground : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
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

            /// 草地の色むら・粒・土の道・斜面の陰。d は川（水面の端）からの距離（m）。
            half3 GroundDetail(half3 baseColor, float3 positionWS, float3 n, float d)
            {
                float2 p = positionWS.xz;
                float big = Noise(p * 0.03) * 0.65 + Noise(p * 0.09 + 7.1) * 0.35;
                float mid = Noise(p * 0.37 + 3.3);
                float fine = Noise(p * 2.6) * 0.6 + Noise(p * 6.1 + 1.7) * 0.4;
                // 遠くの細かい粒はちらつくので、カメラから離れるほど消す
                float near = saturate(1.0 - distance(positionWS, _WorldSpaceCameraPos) / 55.0);
                float grass = saturate((d - 3.2) / 1.6);

                // 日なたの明るい黄緑と、しっとりした深い緑のまだら
                half3 warm = baseColor * half3(1.22, 1.14, 0.72);
                half3 deep = baseColor * half3(0.74, 0.86, 0.80);
                half3 color = lerp(baseColor, lerp(deep, warm, smoothstep(0.32, 0.72, big)), lerp(0.3, 1.0, grass));
                color *= 1.0 + (mid - 0.5) * 0.14 + (fine - 0.5) * 0.28 * near;

                // 斜面は少し土っぽく暗く（丘の形が読めるように）
                half slope = saturate((0.93 - n.y) * 5.0) * grass;
                color = lerp(color, color * half3(0.86, 0.80, 0.72), slope * 0.5);

                // 川沿いの土の道（ところどころ途切れる。両岸で別々に出るよう、場所のノイズで決める）
                float wobble = (Noise(p * 0.07 + 11.0) - 0.5) * 1.8;
                float onPath = smoothstep(0.5, 0.6, Noise(p * 0.0055 + 23.0));
                float edge = abs(d - 8.8 + wobble) + (fine - 0.5) * 0.45;
                float path = (1.0 - smoothstep(0.55, 0.95, edge)) * onPath;
                half3 dirt = half3(0.40, 0.29, 0.17) * (0.92 + mid * 0.16 + (fine - 0.5) * 0.3 * near);
                // 道の縁は草が少しかぶさって暗い
                color = lerp(color, color * 0.84, (1.0 - smoothstep(0.95, 1.4, edge)) * onPath);
                color = lerp(color, dirt, path);

                // 岸の砂利は粒を強めに、水際は濡れて暗く
                half shore = 1.0 - grass;
                color *= 1.0 + (fine - 0.5) * 0.35 * shore * near;
                color *= lerp(0.78, 1.0, saturate(d / 0.9));

                // 草地に散らばる小さな花（白・黄・桃。近くだけ。1 m に数個の点を、場所ごとの乱数で置く）
                float2 fc = p * 2.3;
                float2 cell = floor(fc);
                float2 off = float2(Hash(cell + 3.1), Hash(cell + 7.7)) - 0.5;
                float fh = Hash(cell);
                float fd = length(frac(fc) - 0.5 - off * 0.6);
                float bloom = (1.0 - smoothstep(0.075, 0.12, fd)) * step(0.7, fh + big * 0.12) * grass * (1.0 - path);
                bloom *= saturate(1.0 - distance(positionWS, _WorldSpaceCameraPos) / 42.0);
                half3 petal = fh > 0.95 ? half3(1.0, 0.72, 0.84) : (fh > 0.88 ? half3(1.0, 0.88, 0.38) : half3(1.0, 0.99, 0.95));
                color = lerp(color, petal * (0.85 + 0.15 * (1.0 - fd * 6.0)), bloom);
                return color;
            }

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // 頂点カラーはコードで sRGB の値を入れている。リニア色空間では自動で変換されないので、ここで変換する
                // （しないと全体が白っぽく褪せて見える）
                o.color = half4(FastSRGBToLinear(input.color.rgb), input.color.a) * _BaseColor;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                o.ground = input.uv1;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                half3 albedo = i.color.rgb;
                if (i.ground.x > 0.5) albedo = GroundDetail(albedo, i.positionWS, n, i.ground.y);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                half ndl = dot(n, mainLight.direction);
                half wrap = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                half shadow = lerp(1.0 - _ShadowStrength, 1.0, mainLight.shadowAttenuation);
                half3 ambient = lerp(_GroundAmbient.rgb, _SkyAmbient.rgb, n.y * 0.5 + 0.5) * ao.indirectAmbientOcclusion;
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0) * _RimColor.a;

                // 環境光を控えめにして、日の当たる側と陰の差をはっきりさせる（白っぽく霞んで見えないように）
                half3 color = albedo * (ambient * 0.38 + mainLight.color * wrap * shadow * ao.directAmbientOcclusion * 0.82) + rim * _RimColor.rgb;
                color = MixFog(color, i.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct A
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct V { float4 positionCS : SV_POSITION; };

            V ShadowVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 ShadowFrag(V i) : SV_Target { return 0; }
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
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };

            V DepthVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half DepthFrag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        // SSAO（接地の陰）が法線を読むためのパス。これがないと岩・木の根元に陰が付かない
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVert
            #pragma fragment DepthNormalsFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct A
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct V
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            V DepthNormalsVert(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DepthNormalsFrag(V i) : SV_Target
            {
                float3 normalWS = NormalizeNormalPerPixel(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
