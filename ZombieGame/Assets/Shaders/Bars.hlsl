// 体力の血と、経験値の注射器の絵。どちらも計算だけで描くので、どの大きさの画面でもくっきり見える。
// 位置の単位は、画面の短い辺の1%。pはバーの左上を0とし、右と下が正。pixelは、画面の1ドットの長さ。

float Noise(float2 p)
{
    float2 cell = floor(p);
    float2 f = p - cell;
    f = f * f * (3.0 - 2.0 * f);
    float4 h = frac(sin(float4(0.0, 1.0, 57.0, 58.0) + dot(cell, float2(1.0, 57.0))) * 4375.85);
    return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
}

float Box(float2 p, float2 center, float2 halfSize, float corner)
{
    float2 d = abs(p - center) - halfSize + corner;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - corner;
}

// fromからtoまでの線。太さの半分が、fromRadiusからtoRadiusへ変わる
float Taper(float2 p, float2 from, float2 to, float fromRadius, float toRadius)
{
    float2 along = to - from;
    float t = saturate(dot(p - from, along) / dot(along, along));
    return length(p - from - along * t) - lerp(fromRadius, toRadius, t);
}

// 2つの形を、しずくのようになめらかにつなげる
float Merge(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

float Cover(float d, float pixel)
{
    return saturate(0.5 - d / pixel);
}

// 下の絵の上に、coverの濃さでcolorを重ねる
float4 Over(float4 below, float3 color, float cover)
{
    float alpha = cover + below.a * (1.0 - cover);
    return float4(lerp(below.rgb * below.a, color, cover) / max(alpha, 0.0001), alpha);
}

// ---- 血 ----

#define BLOOD_WIDTH 45.0
#define BLOOD_HEIGHT 4.0

// 縁が欠けた、血のたまる入れ物。cornerは角の丸み、roughは縁の細かい欠けの深さ
float Trough(float2 p, float corner, float rough)
{
    rough *= Noise(p * 2.7 + 9.1) - 0.5;
    rough += (Noise(p * 0.5 + 3.7) - 0.5) * 0.4;
    return Box(p, float2(BLOOD_WIDTH, BLOOD_HEIGHT) * 0.5, float2(BLOOD_WIDTH, BLOOD_HEIGHT) * 0.5, corner) + rough;
}

// 血の形。fillは右の端の位置、stirは0〜1で、大きいほど激しく波打つ
float Blood(float2 p, float fill, float time, float stir)
{
    float wave = sin(p.y * 1.5 + time * 2.3) * (0.22 + 0.7 * stir) + sin(p.y * 3.1 - time * 3.7) * (0.1 + 0.4 * stir);
    float body = Trough(p, 1.9, 0.0) + 0.42;
    float right = p.x - fill - wave * saturate(fill * 0.5);
    body = -Merge(-body, -right, 1.6);

    // 入れ物の下の縁から垂れるしずく。血がそこまで来ている間だけ垂れる
    for (int i = 0; i < 8; i++)
    {
        float n = float(i);
        float seed = frac(sin(n * 12.99 + 4.1) * 437.5);
        float x = 2.6 + n * 5.5 + seed * 2.6;
        float reach = saturate((fill - x - 0.4) * 0.5);
        float size = 0.3 + 0.22 * frac(seed * 7.3);
        float length = reach * (0.5 + 1.7 * frac(seed * 3.7) + 0.16 * sin(time * 0.9 + n * 2.1) + 0.5 * stir);
        float2 tip = float2(x, BLOOD_HEIGHT - 0.5 + length);
        float drip = Taper(p, float2(x, BLOOD_HEIGHT - 1.0), tip, size * 0.75, size) + (1.0 - reach) * 2.0;
        body = Merge(body, drip, 0.8);

        // 3つに1つは、ときどき切れて落ちる
        float fall = frac(time * 0.16 + seed * 5.0) * 6.0;
        float drop = distance(p, tip + float2(0.0, fall * fall * 2.6)) - size * 0.62;
        if (i % 3 == 1 && fall < 1.3) body = Merge(body, drop + (1.0 - reach) * 2.0, 0.3);
    }

    return body;
}

// 血の盛り上がり。縁は丸く、中は少しだけ波打つ
float BloodRise(float2 p, float fill, float time, float stir)
{
    float inside = saturate(-Blood(p, fill, time, stir) / 1.5);
    float ripple = Noise(float2(p.x * 0.45 - time * 0.5, p.y * 0.8)) * 0.34 + Noise(float2(p.x * 1.1 + time * 0.4, p.y * 1.5 + 5.0)) * 0.12;
    return sqrt(1.0 - (1.0 - inside) * (1.0 - inside)) + ripple * inside;
}

// lostは、減る前の血の右の端。beatは0〜1で、体力が少ないときの脈
float4 DrawBlood(float2 p, float pixel, float fill, float lost, float time, float stir, float beat)
{
    float trough = Trough(p, 0.7, 0.45);
    float4 result = float4(0.0, 0.0, 0.0, 0.62 * Cover(trough - 0.35, pixel + 0.25));
    float3 dry = lerp(float3(0.1, 0.02, 0.02), float3(0.2, 0.035, 0.03), Noise(p * float2(0.5, 1.3)));
    result = Over(result, dry, 0.9 * Cover(trough, pixel));

    // 今減った分は、明るい色で少しの間残る
    float gone = max(Trough(p, 1.9, 0.0) + 0.42, p.x - lost - 0.3 * sin(p.y * 2.3 + lost));
    if (lost > fill) result = Over(result, float3(1.0, 0.55, 0.42), 0.9 * Cover(gone, pixel));
    if (fill <= 0.0) return result;

    float d = Blood(p, fill, time, stir);
    const float e = 0.08;
    float rise = BloodRise(p, fill, time, stir);
    float3 normal = normalize(float3(
        rise - BloodRise(p + float2(e, 0.0), fill, time, stir),
        rise - BloodRise(p + float2(0.0, e), fill, time, stir), e * 1.1));
    float lit = saturate(dot(normal, normalize(float3(-0.35, -0.75, 0.6))));
    float shine = pow(saturate(dot(normal, normalize(float3(-0.22, -0.62, 0.75)))), 26.0);
    float glint = pow(saturate(dot(normal, normalize(float3(0.3, 0.72, 0.62)))), 14.0);
    float3 color = lerp(float3(0.3, 0.0, 0.012), float3(0.86, 0.045, 0.035), lit);
    color = lerp(color, float3(1.0, 0.16, 0.1), 0.55 * beat);
    color += float3(1.0, 0.78, 0.72) * shine + float3(0.75, 0.12, 0.08) * glint * 0.4;

    result = Over(result, float3(0.06, 0.0, 0.0), 0.75 * Cover(d - 0.16, pixel + 0.1));
    return Over(result, color, Cover(d, pixel));
}

// ---- 注射器 ----

#define SYRINGE_MIDDLE 1.9
#define BARREL_LEFT 8.4
#define BARREL_RIGHT 39.6
#define STOPPER 1.5

// 筒の中を右へ引いていく栓の、左の面
float StopperAt(float fill)
{
    return BARREL_LEFT + 0.45 + fill * (BARREL_RIGHT - BARREL_LEFT - STOPPER - 0.9);
}

// 横に寝かせた円柱の、上から光が当たった明るさ。yは-1〜1
float Round(float y)
{
    float up = -y;
    return 0.42 + 0.5 * sqrt(saturate(1.0 - y * y)) * (0.75 + 0.45 * up) + 0.35 * exp(-pow((up - 0.55) * 5.0, 2.0));
}

// fillは0〜1。glowは0〜1で、大きいほど中の液が光る。squirtは0〜1で、針から吹き出す途中。していなければ負
float4 DrawSyringe(float2 p, float pixel, float fill, float time, float glow, float squirt)
{
    float y = p.y - SYRINGE_MIDDLE;
    float stopper = StopperAt(fill);
    float handle = BARREL_RIGHT + 1.7 + 2.9 * fill;
    float2 middle = float2(0.0, SYRINGE_MIDDLE);

    // それぞれの部品の形
    float needle = max(Box(p, middle + float2(4.0, 0.0), float2(4.0, 0.17), 0.02), (0.1 + y) * 0.35 - p.x * 0.12);
    float hub = max(max(6.0 - p.x, p.x - BARREL_LEFT - 0.1), abs(y) - lerp(0.34, 0.82, saturate((p.x - 6.0) / 2.2)));
    float barrel = Box(p, middle + float2((BARREL_LEFT + BARREL_RIGHT) * 0.5, 0.0), float2((BARREL_RIGHT - BARREL_LEFT) * 0.5, 1.45), 0.55);
    float flange = Box(p, middle + float2(BARREL_RIGHT + 0.05, 0.0), float2(0.34, 1.9), 0.25);
    float rod = Box(p, middle + float2((stopper + handle) * 0.5, 0.0), float2((handle - stopper) * 0.5, 0.42), 0.02);
    float rest = Box(p, middle + float2(handle, 0.0), float2(0.36, 1.45), 0.28);
    float rubber = Box(p, middle + float2(stopper + STOPPER * 0.5, 0.0), float2(STOPPER * 0.5, 1.12 - 0.1 * step(0.5, frac((p.x - stopper) / STOPPER * 2.0 + 0.25))), 0.2);
    float liquid = max(barrel + 0.33, p.x - stopper - 0.1);

    float whole = min(min(min(needle, hub), min(barrel, flange)), min(rod, rest));
    float4 result = float4(0.0, 0.0, 0.0, 0.6 * Cover(whole - 0.3, pixel + 0.3));

    float3 steel = float3(0.78, 0.82, 0.86) * Round(y / 0.17);
    float3 plastic = float3(0.86, 0.88, 0.8);
    result = Over(result, steel, Cover(needle, pixel));
    result = Over(result, float3(0.3, 0.68, 0.2) * Round(y / 0.8), Cover(hub, pixel));
    result = Over(result, float3(0.05, 0.075, 0.06), 0.82 * Cover(barrel, pixel));
    result = Over(result, plastic * 0.85 * Round(y / 0.42), Cover(rod, pixel));

    // 中の液。ゆっくり流れる濃淡と、上へ寄って流れる泡
    float deep = Noise(float2(p.x * 0.5 - time * 0.6, y * 1.2 + time * 0.2));
    float3 serum = lerp(float3(0.1, 0.45, 0.05), float3(0.45, 0.95, 0.2), saturate(0.25 + 0.5 * deep + 0.35 * sqrt(saturate(1.0 - y * y / 1.3)) - 0.25 * y));
    serum = lerp(serum, float3(0.85, 1.0, 0.45), glow * (0.45 + 0.2 * deep));
    for (int i = 0; i < 7; i++)
    {
        float seed = frac(sin(float(i) * 7.7 + 1.3) * 91.7);
        float size = 0.1 + 0.16 * frac(seed * 9.1);
        float span = BARREL_RIGHT - BARREL_LEFT;
        float2 at = float2(BARREL_LEFT + frac(seed * 3.3 + time * (0.012 + 0.02 * seed)) * span,
            SYRINGE_MIDDLE - 0.62 + 0.9 * frac(seed * 5.9) + 0.08 * sin(time * 1.7 + seed * 40.0));
        float ring = abs(distance(p, at) - size) - 0.035;
        serum += float3(0.5, 0.6, 0.35) * Cover(ring, pixel + 0.05) * 0.7;
    }

    result = Over(result, serum, Cover(liquid, pixel));
    result = Over(result, float3(0.16, 0.17, 0.17) * Round(y / 1.12), Cover(rubber, pixel));

    // 目盛り。10分の1ごとに引き、まん中と端は長くする
    float mark = (p.x - StopperAt(0.0)) / (StopperAt(1.0) - StopperAt(0.0)) * 10.0;
    float nearest = clamp(floor(mark + 0.5), 1.0, 9.0);
    float long = abs(nearest - 5.0) < 0.5 ? 1.25 : 0.7;
    float tick = max(abs(mark - nearest) * 2.9 - 0.09, 1.42 - long - y);
    result = Over(result, float3(0.95, 1.0, 0.9), 0.75 * Cover(max(tick, barrel + 0.02), pixel));

    // ガラスの縁と、上に映る光
    float3 glass = float3(0.85, 0.95, 0.9);
    result = Over(result, glass, 0.75 * Cover(abs(barrel + 0.1) - 0.1, pixel));
    float streak = Box(p, middle + float2((BARREL_LEFT + BARREL_RIGHT) * 0.5, -0.8), float2((BARREL_RIGHT - BARREL_LEFT) * 0.5 - 0.9, 0.16), 0.16);
    result = Over(result, float3(1.0, 1.0, 1.0), 0.5 * Cover(streak, pixel + 0.12));
    result = Over(result, plastic * Round(y / 1.9), Cover(flange, pixel));
    result = Over(result, plastic * Round(y / 1.45), Cover(rest, pixel));

    // レベルが上がると、針の先から液が吹き出す
    if (squirt >= 0.0)
    {
        for (int k = 0; k < 6; k++)
        {
            float n = float(k);
            float age = squirt * 1.9 - n * 0.18;
            if (age < 0.0 || age > 1.0) continue;
            float2 at = middle + float2(-age * (3.0 + 0.35 * n), age * age * (2.2 + 0.4 * n) - age * (0.3 + 0.25 * n));
            float drop = distance(p, at) - (0.46 - 0.04 * n) * (1.0 - 0.5 * age);
            result = Over(result, float3(0.1, 0.3, 0.05), 0.7 * (1.0 - age) * Cover(drop - 0.12, pixel + 0.1));
            result = Over(result, float3(0.55, 1.0, 0.25), (1.0 - age * age) * Cover(drop, pixel));
        }
    }

    return result;
}
