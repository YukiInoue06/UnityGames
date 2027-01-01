// 光の粒と、広がる輪と、まっすぐな線と、ぬれた丸い粒と、名刺。光の粒と輪は後ろの色に足し算して明るくし、
// 線と丸い粒と名刺は後ろの色を隠して色をはっきり見せる。
// UVは (-1〜1の位置, 光の粒なら0・輪なら1・線なら2・丸い粒なら3・名刺なら4)、頂点の色のAは明るさ。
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
                half4 glow = half4(color * (light * _Intensity), saturate(light) * isLine);

                // 丸い粒は、左上から光が当たった玉のように塗る
                half3 normal = half3(input.shape.xy, sqrt(saturate(1.0h - distance * distance)));
                half lit = 0.35h + 0.9h * saturate(dot(normal, half3(-0.36h, 0.72h, 0.59h)));
                half shine = smoothstep(0.93h, 0.99h, dot(normal, half3(-0.33h, 0.5h, 0.8h)));
                half cover = saturate((1.0h - distance) * 5.0h);
                half4 ball = half4((input.color.rgb * lit + 0.6h * shine) * cover, cover) * input.color.a;

                // 名刺は、白い紙に、名前と住所の線を引く
                half2 side = abs(input.shape.xy);
                half text = step(abs(input.shape.y - 0.28h), 0.13h) * step(abs(input.shape.x + 0.2h), 0.5h)
                    + step(abs(input.shape.y + 0.35h), 0.07h) * step(side.x, 0.75h);
                half sheet = saturate((1.0h - max(side.x, side.y)) * 12.0h);
                half4 card = half4(input.color.rgb * (1.0h - 0.6h * saturate(text)) * sheet, sheet) * input.color.a;
                half4 body = lerp(ball, card, step(3.5h, input.shape.z));
                return lerp(glow, body, step(2.5h, input.shape.z));
            }
            ENDHLSL
        }
    }
}
