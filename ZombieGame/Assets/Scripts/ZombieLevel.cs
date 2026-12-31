using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// ゾンビの経験値とレベル。レベルが上がると、最大体力、攻撃力、速さが上がる。
    /// 最大レベルになると、それ以上は強くならない。プレイヤーもほかのゾンビも、同じように強くなる。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack), typeof(GlowEffect))]
    public class ZombieLevel : MonoBehaviour
    {
        [Tooltip("次のレベルに上がるのに必要な経験値。先頭が、レベル1から2になるのに必要な量。全部上がると、最大レベルになる")]
        [SerializeField] private int[] goals = { 15, 20, 30, 40, 50 };

        [Header("1レベルごとに上がる量")]
        [SerializeField] private int healthGain = 20;
        [SerializeField] private int damageGain = 16;
        [Tooltip("歩きと走りの速さが上がる割合")]
        [SerializeField, Range(0f, 0.2f)] private float speedGain = 0.05f;

        private Health health;

        public int Level { get; private set; } = 1;

        public bool IsMax => Level > goals.Length;

        /// <summary>今のレベルになってからたまった経験値。</summary>
        public int Experience { get; private set; }

        /// <summary>これまでにもらった経験値の合計。</summary>
        public int Total { get; private set; }

        /// <summary>次のレベルに必要な経験値。</summary>
        public int Goal => goals[Mathf.Min(Level, goals.Length) - 1];

        /// <summary>次のレベルまでに、どれだけたまったか (0〜1)。最大レベルなら1。</summary>
        public float Progress => IsMax ? 1f : (float)Experience / Goal;

        /// <summary>最後にもらった経験値と、その時刻。</summary>
        public int LastGain { get; private set; }
        public float LastGainTime { get; private set; } = float.NegativeInfinity;

        /// <summary>歩きと走りの速さに掛ける値。はじめの値はキャラクターで決まり、レベルが上がると増える。</summary>
        public float SpeedRate { get; private set; } = 1f;

        public float LastLevelUpTime { get; private set; } = float.NegativeInfinity;

        // WebGLでは標準のフォントに日本語が入っていないため、英語で表示する
        /// <summary>レベルアップで何が上がったかの説明。</summary>
        public string GainText =>
            $"MAX HP +{healthGain}   ATTACK +{damageGain}   SPEED +{Mathf.RoundToInt(speedGain * 100f)}%";

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        /// <summary>レベル1での速さを決める。</summary>
        public void SetSpeed(float rate)
        {
            SpeedRate = rate;
        }

        /// <summary>経験値をもらう。たまると、レベルが上がる。</summary>
        public void Gain(int amount)
        {
            Experience += amount;
            Total += amount;
            LastGain = amount;
            LastGainTime = Time.time;

            int before = Level;
            while (!IsMax && Experience >= Goal)
            {
                Experience -= Goal;
                LevelUp();
            }

            if (Level > before && !health.IsHidden) GetComponent<GlowEffect>().LevelUp(transform);
        }

        private void LevelUp()
        {
            Level++;
            LastLevelUpTime = Time.time;
            health.RaiseMax(healthGain);
            GetComponent<MeleeAttack>().RaiseDamage(damageGain);
            SpeedRate *= 1f + speedGain;
        }
    }
}
