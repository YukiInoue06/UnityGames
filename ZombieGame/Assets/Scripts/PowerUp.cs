using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 拾った物で、しばらくの間だけ強くなること。注射器なら攻撃力が上がり、盾なら受けるダメージが減る。両方が同時に効くこともある。
    /// 効いている間は、だれから見ても分かるように、体が光る。オンラインの試合では、だれが拾ったかが全員に届くので、どの端末でも同じように効く。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(GlowEffect))]
    public class PowerUp : MonoBehaviour
    {
        [Tooltip("攻撃力が上がっている間、攻撃力に掛ける値")]
        [SerializeField] private float attackRate = 1.5f;
        [Tooltip("防御力が上がっている間、受けるダメージに掛ける値")]
        [SerializeField, Range(0f, 1f)] private float damageRate = 0.5f;

        private Health health;
        private GlowEffect glow;
        private float attackEnd = float.NegativeInfinity;
        private float defenseEnd = float.NegativeInfinity;

        /// <summary>攻撃力と防御力が上がっているのが、あと何秒か。上がっていなければ0。</summary>
        public float AttackLeft => Mathf.Max(attackEnd - Time.time, 0f);
        public float DefenseLeft => Mathf.Max(defenseEnd - Time.time, 0f);

        /// <summary>今、攻撃力と、受けるダメージに掛ける値。</summary>
        public float AttackRate => AttackLeft > 0f ? attackRate : 1f;
        public float DamageRate => DefenseLeft > 0f ? damageRate : 1f;

        /// <summary>最後に使った物と、その時刻。まだ使っていなければマイナスの無限大。</summary>
        public ItemKind LastKind { get; private set; }
        public float LastTime { get; private set; } = float.NegativeInfinity;

        private void Awake()
        {
            health = GetComponent<Health>();
            glow = GetComponent<GlowEffect>();
        }

        /// <summary>kindの物が、今効いている。</summary>
        public bool IsActive(ItemKind kind)
        {
            return (kind == ItemKind.Syringe ? AttackLeft : DefenseLeft) > 0f;
        }

        /// <summary>kindの物が効き始める。まだ効いていれば、残りの時間に足す。</summary>
        public void Begin(ItemKind kind, float seconds)
        {
            LastKind = kind;
            LastTime = Time.time;
            if (kind == ItemKind.Syringe) attackEnd = Time.time + AttackLeft + seconds;
            else defenseEnd = Time.time + DefenseLeft + seconds;
        }

        private void Update()
        {
            // 隠れている者の居場所が、光で分からないようにする
            if (health.IsDead || health.IsHidden) return;
            bool attack = IsActive(ItemKind.Syringe);
            bool defense = IsActive(ItemKind.Shield);
            if (attack || defense) glow.Empower(transform, attack, defense);
        }
    }
}
