using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 左上の、体力と経験値のバー。体力は入れ物にたまった血、経験値は注射器の中の液で見せる。絵はBars.hlslが描く。
    /// 長さの単位は、画面の短い辺の1%。
    /// </summary>
    public class StatusBars
    {
        /// <summary>2つのバーの右の端。</summary>
        public const float Width = 45f;
        /// <summary>体力のバーの高さ。血のしずくは、これより下まで垂れる。</summary>
        public const float BloodHeight = 4f;
        /// <summary>注射器の上の端と高さ。</summary>
        public const float SyringeTop = 6.3f;
        public const float SyringeHeight = 3.8f;

        // 絵を描く範囲。垂れる血や、吹き出す液がはみ出す分だけ、バーより広い
        private static readonly Rect BloodArea = new Rect(-1.5f, -1.5f, 48f, 9f);
        private static readonly Rect SyringeArea = new Rect(-5f, -0.5f, 51f, 7.5f);

        // 減った分を明るく残しておく時間 (秒) と、その後に消えていく速さ (1秒に減る割合)
        private const float LostTime = 0.35f;
        private const float LostSpeed = 0.5f;
        private const float BloodSpeed = 2.5f;
        // 倒れそうだと気づけるように、残りがこれより少なくなったら、血を脈打たせる
        private const float DangerRatio = 0.3f;
        // 生きている間は、どんなに少なくても見えるように残す血の長さ
        private const float LeastBlood = 1.3f;

        private const float SerumSpeed = 1.2f;
        // レベルが上がったときは、いっぱいまで吸い上げてから、針の先へ押し出す
        private const float DrawUpSpeed = 3f;
        private const float InjectTime = 0.45f;
        private const float SquirtTime = 0.9f;
        private const float GainGlowTime = 0.6f;

        private static readonly int AreaId = Shader.PropertyToID("_Area");
        private static readonly int StateId = Shader.PropertyToID("_State");
        private static readonly int NowId = Shader.PropertyToID("_Now");

        private readonly Health health;
        private readonly ZombieLevel level;
        private readonly Material material;

        private float blood = 1f;
        private float lost = 1f;
        private float lastHealth = 1f;
        private float stir; // 血の波の激しさ。攻撃を受けると1になり、だんだん静まる
        private float serum;
        private int serumLevel;
        private float injectTime = float.NegativeInfinity;

        public StatusBars(Health health, ZombieLevel level, Material material)
        {
            this.health = health;
            this.level = level;
            this.material = material;
            serumLevel = level.Level;
        }

        /// <summary>毎フレーム呼ぶ。</summary>
        public void Update()
        {
            UpdateBlood();
            UpdateSerum();
        }

        private void UpdateBlood()
        {
            float ratio = health.Ratio;
            stir = ratio < lastHealth ? 1f : Mathf.MoveTowards(stir, 0f, Time.deltaTime * 1.6f);
            lastHealth = ratio;
            blood = Mathf.MoveTowards(blood, ratio, Time.deltaTime * BloodSpeed);
            if (Time.time - health.LastHitTime > LostTime) lost = Mathf.MoveTowards(lost, blood, Time.deltaTime * LostSpeed);
            lost = Mathf.Max(lost, blood);
        }

        private void UpdateSerum()
        {
            if (serumLevel != level.Level)
            {
                serum = Mathf.MoveTowards(serum, 1f, Time.deltaTime * DrawUpSpeed);
                if (serum < 1f) return;
                serumLevel = level.Level;
                if (!level.IsMax) injectTime = Time.time;
                return;
            }

            float injected = (Time.time - injectTime) / InjectTime;
            serum = injected < 1f ? 1f - Mathf.SmoothStep(0f, 1f, injected)
                : Mathf.MoveTowards(serum, level.Progress, Time.deltaTime * SerumSpeed);
        }

        /// <summary>OnGUIの中で呼ぶ。cornerはバーの左上、unitは画面の短い辺の1%の長さ。</summary>
        public void Draw(Vector2 corner, float unit)
        {
            material.SetVector(NowId, new Vector4(Time.time, 1f / unit, 0f, 0f));

            float length = health.IsDead ? 0f : Mathf.Max(blood * Width, LeastBlood);
            float beat = !health.IsDead && health.Ratio < DangerRatio ? Mathf.Pow(0.5f + 0.5f * Mathf.Sin(Time.time * 7f), 2f) : 0f;
            Draw(corner, unit, BloodArea, new Vector4(length, lost > blood ? lost * Width : 0f, stir, beat), 0);

            float glow = level.IsMax ? 0.75f + 0.25f * Mathf.Sin(Time.time * 3f)
                : 0.8f * Mathf.Clamp01(1f - (Time.time - level.LastGainTime) / GainGlowTime);
            float squirt = (Time.time - injectTime) / SquirtTime;
            Draw(corner + Vector2.up * (unit * SyringeTop), unit, SyringeArea, new Vector4(serum, glow, squirt < 1f ? squirt : -1f, 0f), 1);
        }

        private void Draw(Vector2 corner, float unit, Rect area, Vector4 state, int pass)
        {
            material.SetVector(AreaId, new Vector4(area.x, area.y, area.width, area.height));
            material.SetVector(StateId, state);
            Rect place = new Rect(corner.x + area.x * unit, corner.y + area.y * unit, area.width * unit, area.height * unit);
            Graphics.DrawTexture(place, Texture2D.whiteTexture, material, pass);
        }
    }
}
