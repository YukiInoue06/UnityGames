using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 離れた相手への飛びつき攻撃。かがんで力をため、飛びかかり、着地した瞬間に当たる。
    /// いつ始めるかと、実際に体を動かすことは、持ち主が受け持つ。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack))]
    public class LeapAttack : MonoBehaviour
    {
        private const float ChestHeight = 1.1f;
        // ねらった相手がいなくても、着地した所の正面にいる相手には当たる。その角度 (度)
        private const float HitAngle = 75f;

        [Tooltip("この距離 (m) までの相手に飛びつける")]
        [SerializeField] private float range = 4.5f;
        [Tooltip("ねらう相手がいないときに飛ぶ距離 (m)")]
        [SerializeField] private float freeDistance = 3f;
        [Tooltip("飛ぶ前に、かがんで力をためる時間 (秒)")]
        [SerializeField] private float crouch = 0.2f;
        [Tooltip("空中にいる時間 (秒)")]
        [SerializeField] private float flight = 0.4f;
        [Tooltip("着地してから、次に動けるようになるまでの時間 (秒)")]
        [SerializeField] private float recovery = 0.4f;
        [Tooltip("殴る攻撃の何倍の力で当たるか")]
        [SerializeField] private float power = 1.5f;
        [Tooltip("飛びついてから、次に飛びつけるようになるまでの時間 (秒)")]
        [SerializeField] private float cooldown = 4f;
        [Tooltip("空中でも相手を追う。オフなら、飛んだ瞬間に相手がいた所へまっすぐ飛ぶ")]
        [SerializeField] private bool homing;

        private Health self;
        private MeleeAttack attack;
        private Vector3 flightVelocity;
        private bool tookOff;
        private bool landed;

        private float Elapsed => Time.time - StartTime;

        public float Range => range;

        /// <summary>最後に飛びつき始めた時刻。まだ始めていなければマイナスの無限大。</summary>
        public float StartTime { get; private set; } = float.NegativeInfinity;

        /// <summary>飛びついてから、着地して動けるようになるまでの間はtrue。</summary>
        public bool IsActive => Elapsed < crouch + flight + recovery;

        public bool IsReady => Elapsed >= cooldown;

        /// <summary>次に飛びつけるようになるまで、あと何秒か。</summary>
        public float Wait => Mathf.Max(cooldown - Elapsed, 0f);

        /// <summary>次に飛びつけるようになるまでの、たまり具合。1なら飛びつける。</summary>
        public float Charge => Mathf.Clamp01(Elapsed / cooldown);

        /// <summary>ねらっている相手。いなければnull。</summary>
        public Health Target { get; private set; }

        /// <summary>飛ぶ向き。</summary>
        public Vector3 Direction { get; private set; }

        /// <summary>今進む速さ。空中にいる間だけ0でなくなる。</summary>
        public Vector3 Velocity { get; private set; }

        /// <summary>動きの進み具合。0で始まり、1/3で飛び、2/3で着地し、1で終わる。</summary>
        public float Progress
        {
            get
            {
                float time = Elapsed;
                if (time < crouch) return time / crouch / 3f;
                time -= crouch;
                if (time < flight) return (1f + time / flight) / 3f;
                return (2f + Mathf.Clamp01((time - flight) / recovery)) / 3f;
            }
        }

        private void Awake()
        {
            self = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
        }

        /// <summary>ほかの者の攻撃と、同じ速さと届く距離にする。</summary>
        public void LearnFrom(LeapAttack other)
        {
            range = other.range;
            freeDistance = other.freeDistance;
            crouch = other.crouch;
            flight = other.flight;
            recovery = other.recovery;
            power = other.power;
            cooldown = other.cooldown;
            homing = other.homing;
        }

        /// <summary>飛びつき始める。targetがnullなら、directionの方へ飛ぶ。</summary>
        public void Begin(Health target, Vector3 direction)
        {
            Target = target;
            Direction = direction.normalized;
            StartTime = Time.time;
            tookOff = landed = false;
            Velocity = Vector3.zero;
        }

        /// <summary>飛びついている間は毎フレーム呼び、その後でVelocityの分だけ体を動かす。</summary>
        public void Tick()
        {
            float timeToLand = crouch + flight - Elapsed;
            if (timeToLand > flight)
            {
                if (HasTarget) Direction = self.OffsetTo(Target).normalized;
            }
            else if (timeToLand > 0f)
            {
                if (!tookOff || (homing && HasTarget)) AimAtLanding(timeToLand);
                tookOff = true;
                // 画面の更新が遅くて、次までの間に着地するときは、着地までの分だけ進む
                Velocity = flightVelocity * Mathf.Min(timeToLand / Time.deltaTime, 1f);
            }
            else if (!landed)
            {
                landed = true;
                Velocity = Vector3.zero;
                Health victim = FindVictim();
                if (victim != null) victim.TakeDamage(Mathf.RoundToInt(attack.Damage * power), self);
            }
        }

        private bool HasTarget => Target != null && !Target.IsDead;

        // ちょうど相手の目の前に着地する速さを決める
        private void AimAtLanding(float timeToLand)
        {
            float distance = freeDistance;
            if (HasTarget)
            {
                Vector3 offset = self.OffsetTo(Target);
                distance = Mathf.Min(offset.magnitude - MeleeAttack.ClosestDistance, range);
                if (offset != Vector3.zero) Direction = offset.normalized;
            }

            float fastest = range / flight;
            flightVelocity = Direction * Mathf.Clamp(distance / timeToLand, 0f, fastest);
        }

        private Health FindVictim()
        {
            if (HasTarget && CanHit(Target)) return Target;

            Health nearest = null;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == self || !CanHit(other)) continue;
                if (nearest == null || self.DistanceTo(other) < self.DistanceTo(nearest)) nearest = other;
            }

            return nearest;
        }

        private bool CanHit(Health other)
        {
            if (other.IsDead) return false;
            Vector3 offset = self.OffsetTo(other);
            if (offset.magnitude > attack.Reach || Vector3.Angle(Direction, offset) > HitAngle) return false;
            return !Physics.Linecast(
                transform.position + Vector3.up * ChestHeight, other.transform.position + Vector3.up * ChestHeight);
        }
    }
}
