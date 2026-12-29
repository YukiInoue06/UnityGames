// 動かない物 (地面、家、小物) 用。Blenderで焼き付けた光に、太陽の光と影だけをその場で足す。
Shader "Zombie Game/Town"
{
    Properties
    {
        [MainTexture] _BaseMap ("Color (RGB) Gloss or Opacity (A)", 2D) = "white" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        [Toggle(_NORMALMAP)] _UseBump ("Use Normal Map", Float) = 0
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _LightTex ("Baked Light (UV2)", 2D) = "gray" {}
        _LightScale ("Baked Light Scale", Float) = 1.5
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 0
        [Toggle] _ZWrite ("Write Depth", Float) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Tint;
            half _LightScale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Sight.hlsl"

            TEXTURE2D(_BaseMap);  SAMPLER(sampler_BaseMap);
            TEXTURE2D(_LightTex); SAMPLER(sampler_LightTex);
            TEXTURE2D(_BumpMap);  SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 normalOS   : NORMAL; // w = 地面なら1
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                float2 lightUV    : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv         : TEXCOORD0; // xy = 色、zw = 焼き付けた光
                float3 positionWS : TEXCOORD1;
                half4 normalWS    : TEXCOORD2; // w = 地面なら1
                #if defined(_NORMALMAP)
                half4 tangentWS   : TEXCOORD3;
                #endif
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = half4(TransformObjectToWorldNormal(input.normalOS.xyz), input.normalOS.w);
                output.uv = float4(TRANSFORM_TEX(input.uv, _BaseMap), input.lightUV);
                #if defined(_NORMALMAP)
                output.tangentWS = half4(TransformObjectToWorldDir(input.tangentOS.xyz), input.tangentOS.w);
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv.xy) * _Tint;
                half3 baked = SAMPLE_TEXTURE2D(_LightTex, sampler_LightTex, input.uv.zw).rgb * _LightScale;
                half3 normal = normalize(input.normalWS.xyz);

                #if defined(_NORMALMAP)
                half3 bump = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv.xy));
                half3 bitangent = cross(normal, input.tangentWS.xyz) * input.tangentWS.w;
                half3 detailed = normalize(bump.x * input.tangentWS.xyz + bump.y * bitangent + bump.z * normal);
                // 焼き付けた光には細かい凹凸がないので、上やカメラ側を向く所を少し明るくする
                baked *= clamp(1.0h + 0.7h * dot(detailed - normal, half3(-0.35h, 0.8h, -0.35h)), 0.4h, 1.6h);
                normal = detailed;
                #endif

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS), input.positionWS, half4(1, 1, 1, 1));
                half3 sunlight = sun.color * (sun.shadowAttenuation * saturate(dot(normal, sun.direction)));
                half3 color = base.rgb * (baked + sunlight);

                #if defined(_NORMALMAP)
                half gloss = base.a;
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half power = exp2(1.0h + 9.0h * gloss);
                half highlight = pow(saturate(dot(normal, normalize(view + sun.direction))), power) * (power + 8.0h) * 0.005h * gloss;
                half fresnel = 0.03h + 0.6h * Pow4(1.0h - saturate(dot(normal, view)));
                color += sunlight * highlight + half3(0.8h, 0.96h, 1.2h) * (gloss * gloss * fresnel);
                #endif

                return half4(color * SightAt(input.positionWS, input.normalWS.w), base.a);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0
            Cull Off // 壁は片面だけなので、裏からの光もさえぎる

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, TransformObjectToWorldNormal(normalOS), _LightDirection)));
            }

            half4 Frag() : SV_Target { return 0; }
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

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
