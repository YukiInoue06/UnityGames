using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 自分で動くゾンビ。人間が視界に入ると追いかけて襲う。
    /// プレイヤーのゾンビは仲間なので襲わないが、殴られるとしばらく怒って反撃する。
    /// 見失うと、最後に見た場所まで行ってから、またうろつく。
    /// </summary>
    public class Zombie : Npc
    {
        [Header("追いかける")]
        [Tooltip("人間の逃げ足より遅くしておく。人間を追いつめるのはプレイヤーの役目")]
        [SerializeField] private float chaseSpeed = 2.6f;
        [Tooltip("見失ってから、あきらめるまでの最長の時間 (秒)")]
        [SerializeField] private float memoryTime = 6f;
        [Tooltip("殴られてから、怒りがおさまるまでの時間 (秒)")]
        [SerializeField] private float angerTime = 8f;

        private Health target;
        private Vector3 lastSeenPosition;
        private float lastSeenTime;

        protected override BodyAnimator.Pose Think()
        {
            Health seen = FindTarget();
            if (seen != null)
            {
                target = seen;
                lastSeenPosition = seen.transform.position;
                lastSeenTime = Time.time;
                MoveTo(lastSeenPosition, chaseSpeed);
                if (Self.DistanceTo(seen) <= Attack.Range) Attack.Begin(seen);
                return BodyAnimator.Pose.Reach;
            }

            if (target == null)
            {
                Wander();
                return BodyAnimator.Pose.Shamble;
            }

            // 攻撃で足を止めた後に見失ったときは、最後に見た場所へ歩き直す
            if (!Agent.pathPending && !Agent.hasPath && !HasReachedLastSeen()) MoveTo(lastSeenPosition, chaseSpeed);

            if (target.IsDead || HasReachedLastSeen() || Time.time - lastSeenTime > memoryTime)
            {
                target = null;
                Rest(1f);
            }

            return BodyAnimator.Pose.Reach;
        }

        private Health FindTarget()
        {
            Health attacker = Self.LastAttacker;
            if (attacker != null && Time.time - Self.LastHitTime < angerTime && CanSee(attacker, true)) return attacker;

            return FindNearest(Team.Human, target != null);
        }

        // 壁ぎわまでは近づけないことがあるので、少し手前でも着いたことにする
        private bool HasReachedLastSeen()
        {
            Vector3 offset = lastSeenPosition - transform.position;
            offset.y = 0f;
            return offset.magnitude <= 0.7f;
        }
    }
}
