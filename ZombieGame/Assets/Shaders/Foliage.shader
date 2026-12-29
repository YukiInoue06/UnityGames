// 木、茂み、草用。葉の画像を切り抜き、風でゆらす。頂点の色は RGB = 葉の奥の暗さ、A = ゆれやすさ。
Shader "Zombie Game/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap ("Leaves (RGBA)", 2D) = "white" {}
        _Cutoff ("Cutoff", Range(0, 1)) = 0.45
        _Wind ("Wind (m)", Range(0, 0.2)) = 0.035
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half _Cutoff;
            half _Wind;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        struct Attributes
        {
            float4 positionOS : POSITION;
            float4 normalOS   : NORMAL; // w = 地面の草なら1、木や茂みなら0
            half4 color       : COLOR;
            float2 uv         : TEXCOORD0;
        };

        // 大きなゆれと、葉の細かいゆれを重ねる。影も同じ式でゆらす
        float3 SwayedPosition(Attributes input)
        {
            float3 p = TransformObjectToWorld(input.positionOS.xyz);
            float slow = sin(_Time.y * 1.1 + p.x * 0.35 + p.z * 0.25);
            float fast = sin(_Time.y * 3.7 + p.x * 2.3 + p.y * 1.7 + p.z * 1.9);
            p.xz += float2(0.8, 0.6) * ((slow + 0.35 * fast) * _Wind * input.color.a);
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            AlphaToMask On // 葉のふちをMSAAでなめらかにする

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Sight.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4 normalWS    : TEXCOORD2; // w = 地面の草なら1
                half3 tint        : TEXCOORD3;
                half3 ambient     : TEXCOORD4;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = SwayedPosition(input);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.normalWS = half4(TransformObjectToWorldNormal(input.normalOS.xyz), input.normalOS.w);
                output.tint = input.color.rgb * 1.5h; // 1より明るい色も入るように、1.5で割って保存してある
                output.ambient = SampleSH(output.normalWS.xyz);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 leaf = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half alpha = saturate((leaf.a - _Cutoff) / max(fwidth(leaf.a), 0.0001h) + 0.5h);
                clip(alpha - 0.25h);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half3 sunlight = sun.color * (sun.shadowAttenuation * saturate(dot(normalize(input.normalWS.xyz), sun.direction)));
                return half4(leaf.rgb * input.tint * (input.ambient + sunlight) * SightAt(input.positionWS, input.normalWS.w), alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(SwayedPosition(input), TransformObjectToWorldNormal(input.normalOS.xyz), _LightDirection)));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformWorldToHClip(SwayedPosition(input));
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).a - _Cutoff);
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
