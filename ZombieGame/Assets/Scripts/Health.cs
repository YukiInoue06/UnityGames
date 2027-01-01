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
        private const float ChestHeight = 1.1f;

        private static readonly List<Health> all = new List<Health>();

        [SerializeField] private Team team;
        [SerializeField] private int maxHealth = 100;

        // 当たったと先に見せた攻撃を、部屋の主が認めるのを待つ時間 (秒)
        private const float ForeseenTime = 1.5f;

        // 気絶から覚めた後、また気絶させられるようになるまでの時間 (秒)。続けて何度も動けなくならないようにする
        private const float StunRest = 3f;

        private int health;
        private float stunnedUntil = float.NegativeInfinity;
        private int foreseen; // 当たったと先に見せたが、部屋の主からまだ知らされていない回数

        /// <summary>今シーンにいる全員。倒れた体も含む。</summary>
        public static IReadOnlyList<Health> All => all;

        public Team Team => team;

        /// <summary>残りの体力の割合 (0〜1)。</summary>
        public float Ratio => (float)health / maxHealth;

        public int Amount => health;

        /// <summary>満タンまでに足りない体力。</summary>
        public int Missing => maxHealth - health;

        public bool IsDead => health <= 0;

        /// <summary>これまでに攻撃を受けた回数。</summary>
        public int Hits { get; private set; }

        /// <summary>最後に攻撃を受けた時刻。まだ受けていなければマイナスの無限大。</summary>
        public float LastHitTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に戻った体力の量と、その時刻。まだ戻っていなければマイナスの無限大。</summary>
        public int LastHeal { get; private set; }
        public float LastHealTime { get; private set; } = float.NegativeInfinity;

        /// <summary>気絶していて、動けない間はtrue。</summary>
        public bool IsStunned => Time.time < stunnedUntil;

        /// <summary>最後に気絶した時刻。まだなければマイナスの無限大。それより前に始めた攻撃は、そこで途切れる。</summary>
        public float LastStunTime { get; private set; } = float.NegativeInfinity;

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

        /// <summary>
        /// 攻撃が当たった。物を拾って防御力が上がっている間や、斧で暴れている間は、ダメージが減る。
        /// オンラインの試合では、当たったかどうかを決めるのがこの端末でなければ、何も起きない。
        /// </summary>
        public void TakeDamage(int damage, Health attacker)
        {
            if (IsDead) return;
            float rate = 1f;
            if (TryGetComponent(out PowerUp power)) rate *= power.DamageRate;
            if (TryGetComponent(out ZombieBody body) && body.Skill != null) rate *= body.Skill.DamageRate;
            damage = Mathf.Max(Mathf.RoundToInt(damage * rate), 1);
            if (OnlineMatch.Current == null || OnlineMatch.Current.Judge(this, damage, attacker)) Hurt(damage, attacker);
        }

        public void Hurt(int damage, Health attacker)
        {
            if (IsDead) return;
            health = Mathf.Max(health - damage, 0);
            Hits++;
            NoticeHit(attacker);
        }

        /// <summary>
        /// 気絶させる。気絶から覚めたばかりなら、何も起きずにfalseを返す。
        /// オンラインの試合では、体を動かしている端末ごとに、自分の画面で見えたとおりに決める。
        /// </summary>
        public bool Stun(float seconds)
        {
            if (IsDead || Time.time < stunnedUntil + StunRest) return false;
            LastStunTime = Time.time;
            stunnedUntil = Time.time + seconds;
            return true;
        }

        /// <summary>部屋の主が決めるのを待たずに、当たったことを先に見せる。倒れるのは、決まってからにする。</summary>
        public void Foresee(int damage, Health attacker)
        {
            health = Mathf.Max(health - damage, 1);
            foreseen++;
            NoticeHit(attacker);
        }

        /// <summary>部屋の主が決めた体力にする。hitsはこれまでに攻撃を受けた回数で、255の次は0に戻る。</summary>
        public void Follow(int amount, int hits, Health attacker)
        {
            int fresh = (hits - Hits) & 255;
            Hits = hits;
            int known = Mathf.Min(fresh, foreseen);
            foreseen = Time.time - LastHitTime > ForeseenTime ? 0 : foreseen - known;
            if (fresh > known) NoticeHit(attacker);
            health = foreseen > 0 && amount > 0 ? Mathf.Min(health, amount) : amount;
        }

        /// <summary>ガスを吸って体力が減る。攻撃ではないので、よろけたり、相手に気づいたりはしない。</summary>
        public void Choke(int damage)
        {
            health = Mathf.Max(health - damage, 0);
        }

        /// <summary>体力が戻る。満タンより増えることはない。オンラインの試合では、部屋の主の端末でだけ増えて、ほかの端末には後から届く。</summary>
        public void Heal(int amount)
        {
            LastHeal = Mathf.Min(amount, Missing);
            LastHealTime = Time.time;
            if (OnlineMatch.IsReferee) health += LastHeal;
        }

        private void NoticeHit(Health attacker)
        {
            LastHitTime = Time.time;
            LastAttacker = attacker;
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

        /// <summary>相手との間に壁があるかどうか。胸の高さで調べるので、低い物はさえぎらない。</summary>
        public bool IsBehindWall(Health other)
        {
            Vector3 chest = Vector3.up * ChestHeight;
            return Physics.Linecast(transform.position + chest, other.transform.position + chest);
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
