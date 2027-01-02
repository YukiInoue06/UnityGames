using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 金切り声を上げるスキル。まわりにいる全員が、少し傷つき、しばらく動けなくなる。
    /// 声を上げる前に、地面に届く広さが輪で出るので、その外へ出るか、壁の裏に入ればよけられる。
    /// </summary>
    public class ScreamAttack : Skill
    {
        [Header("悲鳴")]
        [Tooltip("声が届く距離 (m)")]
        [SerializeField] private float radius = 4.5f;
        [Tooltip("動けなくなる時間 (秒)")]
        [SerializeField] private float stunTime = 0.9f;

        private readonly List<Health> stunned = new List<Health>();
        private bool released;

        public override SkillKind Kind => SkillKind.Scream;

        public override float Reach => radius;

        /// <summary>動けなくなる時間 (秒)。</summary>
        public float StunTime => stunTime;

        public override void LearnFrom(Skill other)
        {
            base.LearnFrom(other);
            ScreamAttack scream = (ScreamAttack)other;
            radius = scream.radius;
            stunTime = scream.stunTime;
        }

        public override void Begin(Health target, Vector3 direction)
        {
            base.Begin(target, direction);
            released = false;
        }

        public override void Tick()
        {
            if (released) return;
            AimAtTarget();
            if (Elapsed < Windup)
            {
                if (!Self.IsHidden) Effect.WarnScream(transform.position, radius, Elapsed / Windup);
                return;
            }

            released = true;
            ReleaseTime = Time.time;
            if (!Self.IsHidden) Effect.Scream(transform.position, radius);
            stunned.Clear();
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (!CanReach(other, radius, 180f)) continue;
                Hit(other);
                if (other.Stun(stunTime)) stunned.Add(other);
            }
        }

        // 動けない者の頭の上に、星を回す
        protected override void Update()
        {
            base.Update();
            foreach (Health other in stunned)
                if (other.IsStunned && !other.IsDead && !other.IsHidden) Effect.Dizzy(other.transform.position);
        }
    }
}
