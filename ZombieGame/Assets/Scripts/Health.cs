using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    public enum Team { Zombie, Human }

    /// <summary>体力と、ゾンビか人間かの区別。戦う相手はすべてこれを持ち、Allから探せる。</summary>
    public class Health : MonoBehaviour
    {
        // 体のまん中どうしが、これより近づかないようにする (m)
        private const float BodySpace = 0.6f;
        // 重なってしまったときに、離れる速さ (m/秒)
        private const float PartSpeed = 2f;

        private static readonly List<Health> all = new List<Health>();

        [SerializeField] private Team team;
        [SerializeField] private int maxHealth = 100;

        private int health;

        /// <summary>今シーンにいる全員。倒れた体も含む。</summary>
        public static IReadOnlyList<Health> All => all;

        public Team Team => team;

        /// <summary>残りの体力の割合 (0〜1)。</summary>
        public float Ratio => (float)health / maxHealth;

        public bool IsDead => health <= 0;

        /// <summary>最後に攻撃を受けた時刻。まだ受けていなければマイナスの無限大。</summary>
        public float LastHitTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に攻撃してきた相手。</summary>
        public Health LastAttacker { get; private set; }

        /// <summary>プレイヤーから見て物陰に隠れていて、画面に描かれていない間はtrue。PlayerSightが決める。</summary>
        public bool IsHidden { get; set; }

        private void Awake()
        {
            health = maxHealth;
        }

        private void OnEnable()
        {
            all.Add(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
        }

        public void TakeDamage(int damage, Health attacker)
        {
            if (IsDead) return;
            health = Mathf.Max(health - damage, 0);
            LastHitTime = Time.time;
            LastAttacker = attacker;
        }

        public void Heal(int amount)
        {
            if (!IsDead) health = Mathf.Min(health + amount, maxHealth);
        }

        /// <summary>体力の上限を決めて、満タンにする。</summary>
        public void SetMax(int amount)
        {
            maxHealth = amount;
            health = amount;
        }

        /// <summary>体力の上限を上げる。増えた分だけ、今の体力も増える。</summary>
        public void RaiseMax(int amount)
        {
            maxHealth += amount;
            health += amount;
        }

        /// <summary>相手への向きと距離。高さの差は無視する。</summary>
        public Vector3 OffsetTo(Health other)
        {
            Vector3 offset = other.transform.position - transform.position;
            offset.y = 0f;
            return offset;
        }

        public float DistanceTo(Health other)
        {
            return OffsetTo(other).magnitude;
        }

        /// <summary>1回に進む分を、生きているほかの者の体に重ならないように直す。もう重なっていれば、少しずつ離れる。</summary>
        public Vector3 StepAroundBodies(Vector3 step)
        {
            for (int i = 0; i < all.Count; i++)
            {
                Health other = all[i];
                if (other == this || other.IsDead) continue;

                Vector3 offset = OffsetTo(other);
                float distance = offset.magnitude;
                Vector3 toOther = distance > 0.01f ? offset / distance : transform.forward;
                float room = Mathf.Max(distance - BodySpace, -PartSpeed * Time.deltaTime);
                float approach = Vector3.Dot(step, toOther);
                if (approach > room) step -= toOther * (approach - room);
            }

            return step;
        }
    }
}
