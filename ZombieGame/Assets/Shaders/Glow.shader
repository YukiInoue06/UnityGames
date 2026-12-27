// 光の粒と、広がる輪と、まっすぐな線。粒と輪は後ろの色に足し算して明るくし、線は後ろの色を隠して色をはっきり見せる。
// UVは (-1〜1の位置, 粒なら0・輪なら1・線なら2)、頂点の色のAは明るさ。
Shader "Zombie Game/Glow"
{
    Properties
    {
        _Intensity ("Intensity", Float) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+100" }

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

            CBUFFER_START(UnityPerMaterial)
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color       : COLOR;
                float3 shape      : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color       : COLOR;
                float3 shape      : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.color = input.color;
                output.shape = input.shape;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half distance = length(input.shape.xy);
                half inside = saturate(1.0h - distance);
                half spot = inside * inside;
                // 輪は外側がくっきり、内側はぼんやり光る
                half ring = saturate(1.0h - abs(distance - 0.88h) * 9.0h) + 0.25h * smoothstep(0.2h, 0.88h, distance) * step(distance, 0.88h);
                half stripe = saturate((1.0h - abs(input.shape.y)) * 2.0h);
                half isRing = step(0.5h, input.shape.z);
                half isLine = step(1.5h, input.shape.z);
                half light = lerp(lerp(spot, ring, isRing), stripe, isLine) * input.color.a;
                // 粒の芯は白く光る
                half3 color = input.color.rgb + Pow4(inside) * (1.0h - isRing);
                return half4(color * (light * _Intensity), saturate(light) * isLine);
            }
            ENDHLSL
        }
    }
}
