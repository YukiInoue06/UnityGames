// 左上の、体力と経験値のバー。1つ目のパスが体力の血、2つ目が経験値の注射器。StatusBars.csが、1つずつ描く。
Shader "Zombie Game/Bars"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZTest Always
        ZWrite Off
        Cull Off

        HLSLINCLUDE
        #pragma target 3.0
        #pragma vertex Vert
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Bars.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _Area;  // 描く範囲。バーの左上を0とした、左、上、幅、高さ
            float4 _State; // 血: 右の端、減る前の右の端、波の激しさ、脈。 注射器: 液の量、光り方、吹き出しの進み具合
            float4 _Now;   // x = 時刻、y = 画面の1ドットの長さ
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv         : TEXCOORD0;
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 place      : TEXCOORD0;
        };

        Varyings Vert(Attributes input)
        {
            Varyings output;
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.place = _Area.xy + float2(input.uv.x, 1.0 - input.uv.y) * _Area.zw;
            return output;
        }

        // 見た目の色で作ってあるので、明るさに比例した値に直して渡す
        float4 Finish(float4 color)
        {
            return float4(pow(saturate(color.rgb), 2.2), color.a);
        }
        ENDHLSL

        Pass
        {
            HLSLPROGRAM
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return Finish(DrawBlood(input.place, _Now.y, _State.x, _State.y, _Now.x, _State.z, _State.w));
            }
            ENDHLSL
        }

        Pass
        {
            HLSLPROGRAM
            #pragma fragment Frag

            float4 Frag(Varyings input) : SV_Target
            {
                return Finish(DrawSyringe(input.place, _Now.y, _State.x, _Now.x, _State.y, _State.z));
            }
            ENDHLSL
        }
    }
}
