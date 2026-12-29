// プレイヤーから見えない所を黒くする。地図はSightMap.csが作り、PlayerSight.csが毎フレーム渡す。
#ifndef ZOMBIE_SIGHT_INCLUDED
#define ZOMBIE_SIGHT_INCLUDED

TEXTURE2D_FLOAT(_SightReach); // 向きごとの、見える距離 (m)。R = さえぎる物の手前まで、G = 向こう側まで
float4 _SightEye;             // x, y = プレイヤーの位置 (XとZ)、z = 見えない所の暗さ、w = 向きの数

// 色に掛ける明るさ。見える所は1、見えない所は0
half SightAt(float3 positionWS, float3 normalWS)
{
    // プレイヤーと反対を向いた面は、少し先を調べて、黒くなるようにする
    float2 offset = positionWS.xz - _SightEye.xy;
    offset += normalWS.xz * (dot(normalWS.xz, offset) > 0 ? 0.15 : 0);

    // SightMap.TurnOfと同じ式
    float x = offset.x / max(abs(offset.x) + abs(offset.y), 0.0001);
    float at = (offset.y >= 0 ? 0.25 - 0.25 * x : 0.75 + 0.25 * x) * _SightEye.w - 0.5;
    int first = (int)floor(at);
    int last = max((int)_SightEye.w - 1, 0);
    float2 a = LOAD_TEXTURE2D(_SightReach, int2((first - 1) & last, 0)).rg;
    float2 b = LOAD_TEXTURE2D(_SightReach, int2(first & last, 0)).rg;
    float2 c = LOAD_TEXTURE2D(_SightReach, int2((first + 1) & last, 0)).rg;
    float2 d = LOAD_TEXTURE2D(_SightReach, int2((first + 2) & last, 0)).rg;
    // さえぎる物そのものは見せるが、バスの下のような、その下の地面は見せない。
    // 物は、向こう側の面より4cm手前までにして、裏に付いた窓枠などの細い線が光って見えないようにする
    float4 reach = positionWS.y < 0.15 ? float4(a.r, b.r, c.r, d.r) + 0.04 : float4(a.g, b.g, c.g, d.g) - 0.04;

    // となりの向きと混ぜて、影のふちをなめらかにする
    float4 seen = saturate((reach - length(offset)) / 0.02);
    float between = at - first;
    return 1 - _SightEye.z * (1 - dot(seen, float4(1 - between, 1, 1, between)) / 3);
}

#endif
