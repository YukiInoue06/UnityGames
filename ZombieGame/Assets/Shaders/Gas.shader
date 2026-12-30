// 町を外から包むガス。GasCloud.csのメッシュを、安全な円 (_GasCircle) の外に広げて描く。
Shader "Zombie Game/Gas"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Noise", 2D) = "gray" {}
        _BaseColor ("Shade", Color) = (0.36, 0.34, 0.12, 1)
        _TopColor ("Light", Color) = (0.86, 0.8, 0.46, 1)
        _EdgeColor ("Edge", Color) = (0.95, 0.86, 0.3, 1)
        _Density ("Density", Range(0, 1)) = 0.34
        _WallHeight ("Wall Height", Float) = 3.2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" }

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            float4 _GasCircle; // x, y = 安全な円の中心 (XとZ)、z = 半径

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TopColor;
                half4 _EdgeColor;
                half _Density;
                float _WallHeight;
            CBUFFER_END

            // もやを、円の縁からここまで広げる (m)
            #define SPREAD 190.0

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 kind       : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 shape      : TEXCOORD1; // x = 壁なら1、y = 壁の下からの割合、z = 円に沿った長さ (m)
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float wall = input.kind.y;
                float radius = max(_GasCircle.z, 0.0) + input.kind.x * SPREAD;
                float3 place;
                place.xz = _GasCircle.xy + input.positionOS.xz * radius;
                place.y = lerp(input.positionOS.y, input.positionOS.y * _WallHeight, wall);
                output.positionWS = place;
                output.positionCS = TransformWorldToHClip(place);
                output.shape = float3(wall, input.positionOS.y, atan2(input.positionOS.z, input.positionOS.x) * radius);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // 大きなうねりと細かい渦を、違う向きに流して重ねる。もやの1枚ごとに、流れをずらす
                float2 flat = input.positionWS.xz;
                float shift = input.positionWS.y * 0.37;
                float2 slow = flat * 0.031 + float2(0.011, 0.007) * _Time.y + shift;
                float2 quick = flat * 0.093 + float2(-0.019, 0.013) * _Time.y - shift;
                half noise = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, slow).r * 0.65h
                    + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, quick).r * 0.35h;

                float depth = distance(flat, _GasCircle.xy) - _GasCircle.z; // 縁から、ガスの中へ入った深さ (m)
                half cloud = lerp(0.3h, 1.0h, smoothstep(0.34h, 0.7h, noise)) * saturate(depth * 0.45 + noise - 0.2) * _Density;
                half rim = saturate(1.0h - depth * 1.6h) * (0.35h + 0.65h * noise) * step(input.positionWS.y, 0.5);

                // 壁は、下が濃く、上へ行くほど薄い。煙が昇るように、模様を上へ動かす
                half height = input.shape.y;
                half rise = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap,
                    float2(flat.x + flat.y, height * _WallHeight * 0.8 - _Time.y * 0.35) * 0.11).r;
                half wall = (1.0h - height) * (1.0h - height) * saturate(rise * 1.9h - 0.35h) * 0.8h;

                half light = lerp(rim * 0.55h, wall * 0.6h, input.shape.x);
                half alpha = lerp(saturate(cloud + rim * 0.4h), wall, input.shape.x);
                half3 color = lerp(_BaseColor.rgb, _TopColor.rgb, smoothstep(0.38h, 0.78h, noise));
                return half4(color * alpha + _EdgeColor.rgb * light, alpha);
            }
            ENDHLSL
        }
    }
}
