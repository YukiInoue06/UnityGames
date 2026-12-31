// 町に落ちている物。ゆっくり回りながら上下し、自分でもぼんやり光る。どれもCPUを使わずに、ここで動かす。
// 頂点の色は RGB = 物の色、A = ぬれたつや。
Shader "Zombie Game/Item"
{
    Properties
    {
        _Glow ("Own Light", Range(0, 2)) = 0.5
        _Turn ("Turn (rad/s)", Float) = 1.3
        _Bob ("Bob (m)", Range(0, 0.2)) = 0.05
    }

    SubShader
    {
        // いくつかをまとめて描かれると、物のまん中が分からなくなる
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" "DisableBatching" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half _Glow;
            float _Turn;
            float _Bob;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            half4 color       : COLOR;
        };

        // 置いた場所によって向きと高さをずらし、全部がそろって動かないようにする
        float Phase()
        {
            float3 center = TransformObjectToWorld(float3(0, 0, 0));
            return center.x * 1.7 + center.z * 2.3;
        }

        float3 Turned(float3 v, float phase)
        {
            float s, c;
            sincos(_Time.y * _Turn + phase, s, c);
            return float3(c * v.x + s * v.z, v.y, c * v.z - s * v.x);
        }

        float3 MovedPosition(Attributes input, float phase)
        {
            float3 p = Turned(input.positionOS.xyz, phase);
            p.y += sin(_Time.y * 2.1 + phase) * _Bob;
            return TransformObjectToWorld(p);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS    : TEXCOORD1;
                half4 color       : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float phase = Phase();
                output.positionWS = MovedPosition(input, phase);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(Turned(input.normalOS, phase));
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight();
                half3 lit = SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction));
                half facing = saturate(dot(normal, view));
                half rim = Pow4(1.0h - facing);
                half shine = pow(saturate(dot(normal, normalize(sun.direction + view))), 40.0h);
                half3 color = input.color.rgb * (lit + _Glow * (0.6h + 0.4h * facing));
                color += input.color.a * (0.55h * rim * (0.35h + input.color.rgb) + 0.8h * shine);
                return half4(color, 1);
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

            float4 Vert(Attributes input) : SV_POSITION
            {
                float phase = Phase();
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(
                    MovedPosition(input, phase), TransformObjectToWorldNormal(Turned(input.normalOS, phase)), _LightDirection)));
            }

            half4 Frag() : SV_Target
            {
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

            float4 Vert(Attributes input) : SV_POSITION
            {
                return TransformWorldToHClip(MovedPosition(input, Phase()));
            }

            half4 Frag(float4 position : SV_POSITION) : SV_Target
            {
                return position.z;
            }
            ENDHLSL
        }
    }
}
