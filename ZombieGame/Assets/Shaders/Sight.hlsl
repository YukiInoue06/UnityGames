// プレイヤーから見えない所の地面を黒くする。地図はSightMap.csが作り、PlayerSight.csが毎フレーム渡す。
#ifndef ZOMBIE_SIGHT_INCLUDED
#define ZOMBIE_SIGHT_INCLUDED

TEXTURE2D_FLOAT(_SightReach); // 向きごとの、見える距離 (m)
float4 _SightEye;             // x, y = プレイヤーの位置 (XとZ)、z = 見えない所の暗さ、w = 向きの数

// 色に掛ける明るさ。見える所は1、見えない所の地面は0。
// groundは、地面、床、草なら1で、建物や物なら0。町のメッシュの、法線の4つ目の数に入れてある
half SightAt(float3 positionWS, half ground)
{
    float2 offset = positionWS.xz - _SightEye.xy;

    // SightMap.TurnOfと同じ式
    float x = offset.x / max(abs(offset.x) + abs(offset.y), 0.0001);
    float at = (offset.y >= 0 ? 0.25 - 0.25 * x : 0.75 + 0.25 * x) * _SightEye.w - 0.5;
    int first = (int)floor(at);
    int last = max((int)_SightEye.w - 1, 0);
    float4 reach = float4(
        LOAD_TEXTURE2D(_SightReach, int2((first - 1) & last, 0)).r,
        LOAD_TEXTURE2D(_SightReach, int2(first & last, 0)).r,
        LOAD_TEXTURE2D(_SightReach, int2((first + 1) & last, 0)).r,
        LOAD_TEXTURE2D(_SightReach, int2((first + 2) & last, 0)).r);

    // となりの向きと混ぜて、影のふちをなめらかにする。壁ぎわの地面は、壁の中まで少しだけ見せて、黒い線を出さない
    float4 seen = saturate((reach + 0.04 - length(offset)) / 0.02);
    float between = at - first;
    return 1 - _SightEye.z * ground * (1 - dot(seen, float4(1 - between, 1, 1, between)) / 3);
}

#endif
