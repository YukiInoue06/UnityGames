using UnityEngine;

namespace ZombieGame
{
    /// <summary>オンラインの試合で倒れた後に、残っているゾンビを順に見て回る。画面も音も、見ているゾンビのものになる。</summary>
    public class Spectator
    {
        // 見ていたゾンビが倒れてから、次のゾンビに移るまでの時間 (秒)
        private const float FallTime = 1.6f;

        private readonly OnlineMatch match;
        private readonly IsometricCamera view;
        private readonly PlayerSight sight;
        private readonly SoundRadar radar;
        private readonly MiniMap map;
        private int watched = -1;
        private float leaveTime;

        public Spectator(OnlineMatch match, IsometricCamera view, PlayerSight sight, SoundRadar radar, MiniMap map)
        {
            this.match = match;
            this.view = view;
            this.sight = sight;
            this.radar = radar;
            this.map = map;
        }

        /// <summary>今見ているゾンビの呼び名。</summary>
        public string Name => match.NameOf(match.Bodies[watched]);

        /// <summary>次のゾンビに移る。遊ぶ人から先に見る。だれも残っていなければ、何もしない。</summary>
        public void Next()
        {
            for (int i = 1; i <= match.Bodies.Count; i++)
            {
                int index = (watched + i) % match.Bodies.Count;
                Health health = match.HealthOf(index);
                if (health.IsDead || health.Team != Team.Zombie) continue;

                watched = index;
                match.Watched = index;
                leaveTime = float.PositiveInfinity;
                view.Watch(health.transform);
                sight.Watch(health);
                radar.Watch(health.transform);
                map.Watch(health.transform);
                SoundPlayer.Watch(health.transform);
                return;
            }
        }

        /// <summary>見ている間は毎フレーム呼ぶ。</summary>
        public void Update()
        {
            if (!match.HealthOf(watched).IsDead) return;
            if (leaveTime == float.PositiveInfinity) leaveTime = Time.time + FallTime;
            if (Time.time >= leaveTime) Next();
        }
    }
}
