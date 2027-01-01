using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 斧を振り回して暴れるスキル。しばらくの間、いつもより速く走りながら、ひとりでに斧を左右に振り続ける。
    /// 1振りで、前にいる全員に当たる。暴れている間は、ほかの攻撃はできない。
    /// </summary>
    [DefaultExecutionOrder(50)] // 体の動きが決まってから、刃の跡を描く
    public class AxeRampage : Skill
    {
        // 正面からこの角度 (度) までの相手に当たる。大きく左右に振るので、真横より少し後ろまで届く
        private const float HitAngle = 115f;
        // 手に持った斧から見た、刃のまん中
        private static readonly Vector3 BladeOffset = new Vector3(0f, -0.08f, 0.52f);
        // 刃がこれより速く動いていると、跡がはっきり見える (m/秒)
        private const float FullTrailSpeed = 7f;

        [Header("斧")]
        [Tooltip("暴れ続ける時間 (秒)")]
        [SerializeField] private float duration = 5f;
        [Tooltip("斧を振る間隔 (秒)")]
        [SerializeField] private float interval = 0.45f;
        [Tooltip("斧が届く距離 (m)")]
        [SerializeField] private float reach = 1.9f;
        [Tooltip("暴れている間の、走る速さに掛ける値")]
        [SerializeField] private float runRate = 1.15f;

        private int swings; // この暴走の間に振った回数
        private Vector3 lastBlade;
        private Vector3 lastLocalBlade; // 自分から見た刃の位置。走る速さを除いて、振る速さを知るのに使う
        private Vector3 lastWay;
        private float lastLight;
        private bool hasTrail;

        public override SkillKind Kind => SkillKind.Axe;

        public override float RunRate => runRate;

        /// <summary>暴れている間は、残りの時間の割合。</summary>
        public override float Charge => IsActive ? 0.99f * (1f - Elapsed / Length) : base.Charge;

        /// <summary>左右に1回ずつ振る動きの進み具合。0で右に構え、0.25で右から左へ、0.75で左から右へ振る途中。</summary>
        public override float Progress => Mathf.Repeat(Mathf.Max(Elapsed - Windup, 0f) / (2f * interval), 1f);

        protected override float Length => Windup + duration;

        // number番目 (0から) の1振りが、正面を通る時刻
        private float TimeOf(int number) => Windup + (number + 0.5f) * interval;

        public override void LearnFrom(Skill other)
        {
            base.LearnFrom(other);
            AxeRampage axe = (AxeRampage)other;
            duration = axe.duration;
            interval = axe.interval;
            reach = axe.reach;
            runRate = axe.runRate;
        }

        public override void Begin(Health target, Vector3 direction)
        {
            base.Begin(target, direction);
            swings = 0;
            hasTrail = false;
        }

        public override void Tick()
        {
            if (!Self.IsHidden) Effect.Rage(transform);
            if (Elapsed < TimeOf(swings) || TimeOf(swings) > Length) return;

            // 画面の更新が遅くて、何振り分も過ぎていたら、その分は飛ばす
            while (TimeOf(swings) <= Elapsed) swings++;
            ReleaseTime = Time.time;
            for (int i = 0; i < Health.All.Count; i++)
                if (CanReach(Health.All[i], reach, HitAngle)) Hit(Health.All[i]);
        }

        // 刃の通った跡を描く。速く振るほど、はっきり見せる
        private void LateUpdate()
        {
            if (!IsActive || Self.IsDead || Self.IsHidden || Elapsed < Windup)
            {
                hasTrail = false;
                return;
            }

            Vector3 blade = Held.transform.TransformPoint(BladeOffset);
            Vector3 way = hasTrail ? blade - lastBlade : Vector3.zero;
            Vector3 local = transform.InverseTransformPoint(blade);
            float light = hasTrail
                ? Mathf.Clamp01((local - lastLocalBlade).magnitude / (FullTrailSpeed * Mathf.Max(Time.deltaTime, 0.001f)))
                : 0f;
            if (hasTrail) Effect.Slash(lastBlade, blade, lastWay, lastLight, light);
            lastBlade = blade;
            lastWay = way;
            lastLocalBlade = local;
            lastLight = light;
            hasTrail = true;
        }
    }
}
