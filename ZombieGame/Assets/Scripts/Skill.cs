using UnityEngine;

namespace ZombieGame
{
    /// <summary>キャラクターごとに違うスキルの種類。</summary>
    public enum SkillKind { Spit, Axe, Pistol, Cards, Scream }

    /// <summary>
    /// キャラクターごとに違うスキルに共通の部分。力をためて放ち、次に使えるようになるまで待つ。
    /// ゾンビは全員が、すべてのスキルの部品を持っていて、ZombieBodyが、そのキャラクターの1つだけを使えるようにする。
    /// いつ始めるかは、持ち主が決める。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack))]
    public abstract class Skill : MonoBehaviour
    {
        // 使い終わってから、手に持っていた物をしまうまでの時間 (秒)。続けて使うときに、出し入れをくり返さないようにする
        private const float PutAwayTime = 0.35f;

        [Tooltip("この距離 (m) までの相手に使う")]
        [SerializeField] private float range = 8f;
        [Tooltip("敵ゾンビは、これより近い相手には使わない (m)")]
        [SerializeField] private float closest;
        [Tooltip("始めてから、放つまでの時間 (秒)。長いほど、相手はよけやすい")]
        [SerializeField] private float windup = 0.25f;
        [Tooltip("放ってから、次に動けるようになるまでの時間 (秒)")]
        [SerializeField] private float recovery = 0.3f;
        [Tooltip("殴る攻撃の何倍の力で当たるか")]
        [SerializeField] private float power = 1f;
        [Tooltip("1回分がたまるまでの時間 (秒)")]
        [SerializeField] private float cooldown = 5f;
        [Tooltip("続けて使えるように、何回分までためておけるか")]
        [SerializeField] private int stock = 1;
        [Tooltip("放った音が、波になって見える距離 (m)。0なら、始めたときの音だけが見える")]
        [SerializeField] private float noiseRange;

        [Header("見た目")]
        [SerializeField] private GlowEffect effect;
        [Tooltip("使っている間だけ手に持つ物。なければ空")]
        [SerializeField] private GameObject held;
        [Tooltip("使っていない間、体に掛けておく物。なければ空")]
        [SerializeField] private GameObject carried;

        private float fullTime = float.NegativeInfinity; // 全部の回数がたまる時刻

        public abstract SkillKind Kind { get; }

        public float Range => range;

        /// <summary>攻撃が届く距離 (m)。</summary>
        public virtual float Reach => range;

        /// <summary>1回当たったときに減る体力。</summary>
        public int Damage => Mathf.Max(Mathf.RoundToInt(attack.Damage * power), 1);

        /// <summary>1回分がたまるまでの時間 (秒)。</summary>
        public float Cooldown => cooldown;

        public float Closest => closest;

        public float NoiseRange => noiseRange;

        /// <summary>最後に使い始めた時刻。まだ始めていなければマイナスの無限大。</summary>
        public float StartTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に放った時刻。続けて何度も放つスキルでは、そのたびに新しくなる。まだ放っていなければマイナスの無限大。</summary>
        public float ReleaseTime { get; protected set; } = float.NegativeInfinity;

        /// <summary>最後にだれかに当たった時刻。まだ当たっていなければマイナスの無限大。</summary>
        public float HitTime { get; private set; } = float.NegativeInfinity;

        /// <summary>始めてから、ほかのことができるようになるまでの間はtrue。気絶すると、そこで途切れる。</summary>
        public bool IsActive => Self.LastStunTime < StartTime && Elapsed < Length;

        public bool IsReady => Wait <= 0f;

        /// <summary>次に使えるようになるまで、あと何秒か。</summary>
        public float Wait => Mathf.Max(fullTime - Time.time - cooldown * (stock - 1), 0f);

        /// <summary>次に使えるようになるまでの、たまり具合。1なら使える。</summary>
        public virtual float Charge => Mathf.Clamp01(1f - Wait / cooldown);

        /// <summary>今たまっている回数と、ためておける回数。</summary>
        public int Count => stock - Mathf.CeilToInt(Mathf.Max(fullTime - Time.time, 0f) / cooldown - 0.001f);
        public int Stock => stock;

        /// <summary>使っている間も走り回れるなら、走る速さに掛ける値。歩くことしかできないなら0。</summary>
        public virtual float RunRate => 0f;

        /// <summary>今、受けるダメージに掛ける値。ダメージを減らすスキルでなければ1。</summary>
        public virtual float DamageRate => 1f;

        /// <summary>ねらっている相手。いなければnull。</summary>
        public Health Target { get; private set; }

        /// <summary>放つ向き。</summary>
        public Vector3 Direction { get; protected set; }

        /// <summary>動きの進み具合。0で始まり、0.5で放ち、1で終わる。</summary>
        public virtual float Progress => Elapsed < windup
            ? 0.5f * Elapsed / windup
            : 0.5f + 0.5f * Mathf.Clamp01((Elapsed - windup) / recovery);

        protected Health Self { get; private set; }
        protected GlowEffect Effect => effect;
        protected GameObject Held => held;
        protected float Windup => windup;
        protected float Elapsed => Time.time - StartTime;
        protected virtual float Length => windup + recovery;
        protected bool HasTarget => Target != null && !Target.IsDead;

        private MeleeAttack attack;

        private void Awake()
        {
            Self = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
        }

        /// <summary>このスキルを使うキャラクターならtrue。使わないスキルの道具は、体から外す。</summary>
        public void Equip(bool chosen)
        {
            enabled = chosen;
            if (held == null) return;
            held.SetActive(false);
            carried.SetActive(chosen);
        }

        /// <summary>ほかの者の同じスキルと、同じ速さと届く距離にする。</summary>
        public virtual void LearnFrom(Skill other)
        {
            range = other.range;
            closest = other.closest;
            windup = other.windup;
            recovery = other.recovery;
            power = other.power;
            cooldown = other.cooldown;
            stock = other.stock;
        }

        /// <summary>使い始める。targetがnullなら、directionの方へ放つ。</summary>
        public virtual void Begin(Health target, Vector3 direction)
        {
            Target = target;
            Direction = direction.normalized;
            StartTime = Time.time;
            fullTime = Mathf.Max(fullTime, Time.time) + cooldown;
        }

        /// <summary>IsActiveの間は毎フレーム呼ぶ。</summary>
        public abstract void Tick();

        protected virtual void Update()
        {
            // 倒れたら、手に持ったままにする
            if (held == null || Self.IsDead) return;
            bool inHand = IsActive || Elapsed < Length + PutAwayTime;
            if (inHand == held.activeSelf) return;
            held.SetActive(inHand);
            carried.SetActive(!inHand);
        }

        protected void AimAtTarget()
        {
            if (HasTarget && Self.OffsetTo(Target) != Vector3.zero) Direction = Self.OffsetTo(Target).normalized;
        }

        /// <summary>otherが、正面からangle度までの向きの、distanceより近くにいて、壁にさえぎられていなければtrue。</summary>
        protected bool CanReach(Health other, float distance, float angle)
        {
            if (other == Self || other.IsDead) return false;
            Vector3 offset = Self.OffsetTo(other);
            return offset.magnitude <= distance && Vector3.Angle(transform.forward, offset) <= angle && !Self.IsBehindWall(other);
        }

        protected void Hit(Health victim)
        {
            HitTime = Time.time;
            victim.TakeDamage(Damage, Self);
        }
    }
}
