// 正式キャラクター（Blender で作った葉っぱ本体・葉の舟）用。ソフビ人形のような、やわらかい陰影とつや。
// 色は頂点カラー（sRGB の値）。uv0 はマスク: u = 葉らしさ（0 = 顔まわりの体・足、1 = 葉）、v = 葉脈。
// _UseMap = 1 のときは、色を _BaseMap（uv0。A = 葉脈）から読み、マスクは uv1 にある（正式キャラ。頂点カラーは模様の掛け算）。
// _LeafTint は葉の部分だけに掛ける（個体の色のずれ）。_Glow は葉脈を光らせる（葉脈炉。HDR でブルーム）。
// _BaseColor は全体に掛ける（リタイアで暗くするなど）。
Shader "NagaRace/CharacterSoft"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map (A = vein)", 2D) = "white" {}
        _UseMap ("Use Base Map", Float) = 0
        _LeafTint ("Leaf Tint", Color) = (1, 1, 1, 1)
        [HDR] _Glow ("Vein Glow", Color) = (0, 0, 0, 0)
        _SkyAmbient ("Sky Ambient", Color) = (0.70, 0.78, 0.90, 1)
        _GroundAmbient ("Ground Ambient", Color) = (0.55, 0.48, 0.40, 1)
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0.6
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.35
        _Gloss ("Gloss", Range(1, 128)) = 28
        _Specular ("Specular", Range(0, 1)) = 0.28
        _RimColor ("Rim", Color) = (1, 0.96, 0.9, 0.35)
        _Subsurface ("Subsurface", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _LeafTint;
            half4 _Glow;
            half4 _SkyAmbient;
            half4 _GroundAmbient;
            half _Wrap;
            half _ShadowStrength;
            half _Gloss;
            half _Specular;
            half4 _RimColor;
            half _Subsurface;
            float4 _BaseMap_ST;
            half _UseMap;
        CBUFFER_END
        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);
        ENDHLSL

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

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 mask : TEXCOORD0;
                float2 mask1 : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 mask : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                float2 mask1 : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                // 頂点カラーは sRGB の値（Blender で sRGB として書き出している）
                o.color = half4(FastSRGBToLinear(input.color.rgb), input.color.a);
                o.mask = input.mask;
                o.mask1 = input.mask1;
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                float3 n = normalize(i.normalWS);
                half leaf = saturate(i.mask.x);
                half vein = saturate(i.mask.y);
                half3 baseRgb = i.color.rgb;
                if (_UseMap > 0.5)
                {
                    half4 map = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.mask);
                    baseRgb *= map.rgb;
                    leaf = saturate(i.mask1.x);
                    vein = map.a * leaf;
                }
                half3 albedo = baseRgb * lerp(half3(1, 1, 1), _LeafTint.rgb, leaf) * _BaseColor.rgb;

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.positionCS));
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half ndl = dot(n, mainLight.direction);
                // 陰を浅く（ゆるい・まるい）。陰の側は少し色が濃く、温かくなる（光が透けた感じ）
                half wrap = saturate((ndl + _Wrap) / (1.0 + _Wrap));
                half shadow = lerp(1.0 - _ShadowStrength, 1.0, mainLight.shadowAttenuation);
                half lit = wrap * shadow;
                half3 shade = lerp(albedo * albedo * 1.6, albedo, saturate(lit * 1.4));
                half3 ambient = lerp(_GroundAmbient.rgb, _SkyAmbient.rgb, n.y * 0.5 + 0.5) * ao.indirectAmbientOcclusion;
                half3 color = shade * (ambient * 0.45 + mainLight.color * lit * 0.78 * ao.directAmbientOcclusion);
                // 裏から光が透ける（葉の薄い所ほど。葉らしさで代用）
                half back = saturate(dot(viewDir, -mainLight.direction)) * leaf;
                color += albedo * mainLight.color * back * back * _Subsurface * 0.6;
                // ソフビのつや
                float3 h = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(n, h)), _Gloss) * _Specular * shadow;
                color += mainLight.color * spec;
                // ふちの明るさ（キャラを背景から浮かせる）
                half rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0) * _RimColor.a;
                color += rim * _RimColor.rgb * lerp(0.6, 1.0, wrap);
                // 葉脈炉: 葉脈が光る（葉全体もほんのり）
                color += _Glow.rgb * (vein * 1.0 + leaf * 0.18);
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
                float3 n = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(n);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                    return half4(packedNormalWS, 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }
}
