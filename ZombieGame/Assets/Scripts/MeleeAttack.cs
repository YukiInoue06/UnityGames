using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 近づいて殴る攻撃。振りかぶり、当たり、戻る、の順に進む。
    /// いつ始めるかと、その間の体の動かし方は、持ち主が決める。
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class MeleeAttack : MonoBehaviour
    {
        /// <summary>体がめり込まないように、これより近くへは踏み込まない。</summary>
        public const float ClosestDistance = 0.9f;

        // 腕を振り下ろした姿勢を見せておく時間
        private const float StrikeTime = 0.3f;

        [Tooltip("この距離 (m) まで近づくと攻撃を始める")]
        [SerializeField] private float range = 1.2f;
        [Tooltip("振りかぶってから当たるまでの時間 (秒)。この間に離れればよけられる")]
        [SerializeField] private float windup = 0.7f;
        [Tooltip("攻撃を始めてから、次に動けるようになるまでの時間 (秒)")]
        [SerializeField] private float duration = 1.4f;
        [SerializeField] private int damage = 15;

        private Health self;
        private float startTime = float.NegativeInfinity;

        public float Range => range;

        /// <summary>攻撃を始めてから、終わるまでの間はtrue。</summary>
        public bool IsActive => Time.time - startTime < duration;

        /// <summary>振りかぶっている間はtrue。</summary>
        public bool IsWindingUp { get; private set; }

        /// <summary>ねらっている相手。いなければnullで、空振りになる。</summary>
        public Health Target { get; set; }

        /// <summary>攻撃中の今の姿勢。</summary>
        public BodyAnimator.Pose Pose =>
            IsWindingUp ? BodyAnimator.Pose.Windup
            : Time.time - startTime < windup + StrikeTime ? BodyAnimator.Pose.Strike
            : BodyAnimator.Pose.Reach;

        private void Awake()
        {
            self = GetComponent<Health>();
        }

        public void Begin(Health target)
        {
            Target = target;
            startTime = Time.time;
            IsWindingUp = true;
        }

        /// <summary>攻撃中は毎フレーム呼ぶ。振り下ろした瞬間だけtrueを返す。</summary>
        public bool Tick()
        {
            if (!IsWindingUp || Time.time - startTime < windup) return false;

            IsWindingUp = false;
            // 腕を伸ばす分、攻撃を始める距離より少し遠くまで届く
            if (Target != null && self.DistanceTo(Target) <= range * 1.2f) Target.TakeDamage(damage, self);
            return true;
        }
    }
}
