using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 試合の進み具合。目安の時間に決着がつくように、敵ゾンビどうしの戦いやすさを決める。
    /// 残りの数が予定より多いほど、遠くの相手にも向かっていく。予定どおりなら、近づかれるまで戦わず、人間を狩る。
    /// 予定より減っていれば、すぐ隣に来ても、なるべく戦わない。
    /// 最後の数体になると、互いに相手を探しに行く。
    /// 試合が始まると有効になり、そこから時間を数える。
    /// </summary>
    public class MatchPace : MonoBehaviour
    {
        private const float CountInterval = 0.5f;

        [Tooltip("決着がつくまでの、時間の目安 (秒)")]
        [SerializeField] private float length = 300f;
        [Tooltip("残りの数が、予定よりこれだけ多くなると、いちばん激しくなる。これだけ少なくなると、いちばんおとなしい")]
        [SerializeField] private float slack = 4f;

        [Tooltip("残りがこの数以下になったら、時間にかかわらず、いちばん激しくなる。最後の相手を探し回るだけの時間を作らない")]
        [SerializeField] private int lastFew = 3;

        private static MatchPace current;

        private float startTime;
        private int startCount;
        private float nextCountTime;
        private float rage;

        /// <summary>敵ゾンビの戦いたさ。-1ならほとんど戦わず、0なら近づかれるまで戦わず、1なら見える相手すべてに向かう。</summary>
        public static float Rage => current == null ? 1f : current.rage;

        private void OnEnable()
        {
            current = this;
            startTime = Time.time;
            startCount = CountZombies();
            nextCountTime = 0f;
            Update();
        }

        private void OnDisable()
        {
            if (current == this) current = null;
        }

        private void Update()
        {
            if (Time.time < nextCountTime) return;

            nextCountTime = Time.time + CountInterval;
            int left = CountZombies();
            float progress = (Time.time - startTime) / length;
            float planned = Mathf.Lerp(startCount, 1f, progress);
            rage = left <= lastFew || progress >= 1f ? 1f : Mathf.Clamp((left - planned) / slack, -1f, 1f);
        }

        private static int CountZombies()
        {
            int count = 0;
            for (int i = 0; i < Health.All.Count; i++)
            {
                if (Health.All[i].Team == Team.Zombie && !Health.All[i].IsDead) count++;
            }

            return count;
        }
    }
}
