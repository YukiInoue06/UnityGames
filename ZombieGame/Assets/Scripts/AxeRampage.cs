using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 斧を振り回して暴れるスキル。しばらくの間、いつもより速く走りながら、ひとりでに斧を左右に振り続ける。
    /// 1振りで、前にいる全員に当たる。暴れている間は、受けるダメージが減るが、ほかの攻撃はできない。
    /// </summary>
    [DefaultExecutionOrder(50)] // 体の動きが決まってから、刃の跡を描く
    public class AxeRampage : Skill
    {
        // 正面からこの角度 (度) までの相手に当たる。大きく左右に振るので、真横より少し後ろまで届く
        private const float HitAngle = 115f;
        // 手に持った斧から見た、刃のまん中
        private static readonly Vector3 BladeOffset = new Vector3(0f, -0.08f, 0.52f);
        private const float ShortestTrail = 0.02f; // 跡の帯1つの、いちばん短い長さ (m)

        [Header("斧")]
        [Tooltip("暴れ続ける時間 (秒)")]
        [SerializeField] private float duration = 5f;
        [Tooltip("斧を振る間隔 (秒)")]
        [SerializeField] private float interval = 0.45f;
        [Tooltip("斧が届く距離 (m)")]
        [SerializeField] private float reach = 1.9f;
        [Tooltip("暴れている間の、走る速さに掛ける値")]
        [SerializeField] private float runRate = 1.15f;

        [Tooltip("暴れている間、受けるダメージに掛ける値")]
        [SerializeField, Range(0f, 1f)] private float damageRate = 0.5f;

        private int swings; // この暴走の間に振った回数
        private Vector3 lastBlade;
        private Vector3 lastWay;
        private float lastLight;
        private bool hasTrail;

        public override SkillKind Kind => SkillKind.Axe;

        public override float Reach => reach;

        /// <summary>暴れ続ける時間 (秒)。</summary>
        public float Duration => duration;

        /// <summary>暴れている間に、減らせるダメージの割合 (0〜1)。</summary>
        public float Protection => 1f - damageRate;

        public override float RunRate => runRate;

        public override float DamageRate => IsActive ? damageRate : 1f;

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
            damageRate = axe.damageRate;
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

        // 刃の通った跡を描く。速く振っている、正面の近くで明るくする
        private void LateUpdate()
        {
            if (!IsActive || Self.IsDead || Self.IsHidden || Elapsed < Windup)
            {
                hasTrail = false;
                return;
            }

            Vector3 blade = Held.transform.TransformPoint(BladeOffset);
            Vector3 way = blade - lastBlade;
            if (hasTrail && way.magnitude < ShortestTrail) return; // ほとんど動いていなければ、次のコマとまとめて描く
            float light = Mathf.Abs(Mathf.Sin(2f * Mathf.PI * Progress));
            if (hasTrail) Effect.Slash(lastBlade, blade, lastWay, lastLight, light);
            lastBlade = blade;
            lastWay = hasTrail ? way : Vector3.zero;
            lastLight = light;
            hasTrail = true;
        }
    }
}
