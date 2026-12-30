// 右上の地図に重ねる、ガスの範囲。今ガスのある所を塗り、次に安全になる円を白い線で描く。
Shader "Zombie Game/Gas Map"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _BaseColor ("Gas", Color) = (0.86, 0.72, 0.16, 1)
        _EdgeColor ("Next", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EdgeColor;
                float4 _Now;  // x, y = 今の範囲の中心、z = 半径、w = 線の太さ。どれも、地図の一辺を1とする
                float4 _Next; // 次の範囲。wは、画面の外にあるときに、そちらへ引く線の濃さ
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float width = _Now.w;
                float now = distance(input.uv, _Now.xy) - _Now.z;
                float next = distance(input.uv, _Next.xy) - _Next.z;
                half gas = saturate(now / width + 0.5) * 0.42h;
                half edge = saturate(1.5 - abs(now) / width);
                half ring = saturate(1.5 - abs(next) / width) * step(0.0001, _Next.z);

                // まん中のプレイヤーから、次の範囲へ引く点線
                float2 toNext = _Next.xy - 0.5;
                float2 along = toNext / max(length(toNext), 0.0001);
                float2 offset = input.uv - 0.5;
                float ahead = dot(offset, along);
                half way = saturate(1.2 - abs(dot(offset, float2(-along.y, along.x))) / width) * step(0.0, ahead)
                    * step(ahead, length(toNext) - _Next.z) * step(0.5, frac(ahead * 16.0)) * _Next.w;

                half white = max(ring, way);
                half yellow = max(gas, edge);
                half alpha = max(white, yellow);
                return half4(lerp(_BaseColor.rgb, _EdgeColor.rgb, white), alpha);
            }
            ENDHLSL
        }
    }
}
