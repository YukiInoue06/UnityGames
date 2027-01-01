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

        [Tooltip("この距離 (m) まで近づくと攻撃を始める")]
        [SerializeField] private float range = 1.2f;
        [Tooltip("振りかぶってから当たるまでの時間 (秒)。この間に離れればよけられる")]
        [SerializeField] private float windup = 0.7f;
        [Tooltip("攻撃を始めてから、次に動けるようになるまでの時間 (秒)")]
        [SerializeField] private float duration = 1.4f;
        [SerializeField] private int damage = 15;

        private Health self;
        private PowerUp power; // 強くなることのない者はnull
        private float startTime = float.NegativeInfinity;

        public float Range => range;

        /// <summary>手が届く距離 (m)。腕を伸ばす分、攻撃を始める距離より少し遠い。</summary>
        public float Reach => range * 1.2f;

        /// <summary>当たったときに減らす体力。物を拾って強くなっている間は増える。</summary>
        public int Damage => power != null ? Mathf.RoundToInt(damage * power.AttackRate) : damage;

        /// <summary>振りかぶってから当たるまでの時間 (秒)。</summary>
        public float Windup => windup;

        /// <summary>最後に攻撃を始めた時刻。まだ始めていなければマイナスの無限大。</summary>
        public float StartTime => startTime;

        /// <summary>攻撃を始めてから、終わるまでの間はtrue。</summary>
        public bool IsActive => self.LastStunTime < startTime && Time.time - startTime < duration;

        /// <summary>振りかぶっている間はtrue。</summary>
        public bool IsWindingUp { get; private set; }

        /// <summary>ねらっている相手。いなければnullで、空振りになる。</summary>
        public Health Target { get; set; }

        /// <summary>攻撃の進み具合。0で始まり、0.5で当たり、1で終わる。</summary>
        public float Progress
        {
            get
            {
                float time = Time.time - startTime;
                return time < windup
                    ? 0.5f * time / windup
                    : 0.5f + 0.5f * Mathf.Clamp01((time - windup) / (duration - windup));
            }
        }

        private void Awake()
        {
            self = GetComponent<Health>();
            power = GetComponent<PowerUp>();
        }

        /// <summary>ほかの者の攻撃と、同じ速さと届く距離にする。</summary>
        public void LearnFrom(MeleeAttack other)
        {
            range = other.range;
            windup = other.windup;
            duration = other.duration;
        }

        public void SetDamage(int amount)
        {
            damage = amount;
        }

        public void RaiseDamage(int amount)
        {
            damage += amount;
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
            // 振りかぶっている間に壁の裏へ回られたら、当たらない
            if (Target != null && self.DistanceTo(Target) <= Reach && !self.IsBehindWall(Target)) Target.TakeDamage(Damage, self);
            return true;
        }
    }
}
