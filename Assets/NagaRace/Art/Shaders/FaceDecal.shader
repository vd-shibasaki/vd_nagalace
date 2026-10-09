// キャラクターの顔（表情テクスチャ）。体の表面に少し浮かせた曲面に貼る。
// _FaceTex は 4×4 マスの表情アトラス。_Cell（0〜15）で表示するマスを選ぶ（左上が 0、右へ進む）。
// 体と同じ明るさに見えるよう、太陽の向きでゆるく陰影を付ける。
Shader "NagaRace/FaceDecal"
{
    Properties
    {
        _FaceTex ("Face Atlas", 2D) = "white" {}
        _Cell ("Cell", Float) = 0
        _Grid ("Grid", Float) = 4
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -1, -1
        Cull Back

        Pass
        {
            Name "Face"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_FaceTex);
            SAMPLER(sampler_FaceTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _FaceTex_ST;
                float _Cell;
                float _Grid;
                half4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                float cell = floor(_Cell + 0.5);
                float column = fmod(cell, _Grid);
                float row = floor(cell / _Grid);
                // テクスチャの v は下が 0。左上のマスを 0 番にする
                o.uv = (saturate(input.uv) + float2(column, _Grid - 1 - row)) / _Grid;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_FaceTex, sampler_FaceTex, i.uv) * _Tint;
                Light sun = GetMainLight();
                half ndotl = saturate(dot(normalize(i.normalWS), sun.direction)) * 0.5 + 0.5;
                half3 ambient = SampleSH(normalize(i.normalWS));
                c.rgb *= saturate(ambient * 0.6 + sun.color * ndotl * 0.55);
                c.rgb = MixFog(c.rgb, i.fogFactor);
                return c;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
