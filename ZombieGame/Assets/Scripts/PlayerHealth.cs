using UnityEngine;

namespace ZombieGame
{
    /// <summary>プレイヤーの体力。0になると倒れ、ゲームオーバーになる。</summary>
    public class PlayerHealth : MonoBehaviour
    {
        [SerializeField] private int maxHealth = 100;

        private int health;

        /// <summary>残りの体力の割合 (0〜1)。</summary>
        public float Ratio => (float)health / maxHealth;

        public bool IsDead => health <= 0;

        /// <summary>最後に攻撃を受けた時刻。まだ受けていなければマイナスの無限大。</summary>
        public float LastHitTime { get; private set; } = float.NegativeInfinity;

        private void Awake()
        {
            health = maxHealth;
        }

        public void TakeDamage(int damage)
        {
            if (IsDead) return;
            health = Mathf.Max(health - damage, 0);
            LastHitTime = Time.time;
        }
    }
}
