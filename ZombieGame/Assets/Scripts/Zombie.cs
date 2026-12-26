using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// 自分で動くゾンビ。最後の1体になろうとして、人間もほかのゾンビもプレイヤーも、目に入った相手から襲う。
    /// 見失うと、最後に見た場所まで行く。だれも見えないときは、ときどきほかのゾンビの居場所をかぎつけて向かう。
    /// </summary>
    public class Zombie : Npc
    {
        [Header("追いかける")]
        [Tooltip("人間の逃げ足より遅くしておく。飛びつけば追いつける")]
        [SerializeField] private float chaseSpeed = 2.6f;
        [Tooltip("見失ってから、あきらめるまでの最長の時間 (秒)")]
        [SerializeField] private float memoryTime = 6f;
        [Tooltip("殴られてから、その相手を優先してねらう時間 (秒)")]
        [SerializeField] private float angerTime = 5f;

        [Header("かぎつける")]
        [Tooltip("だれも見えないときに、いちばん近いゾンビの居場所へ向かう間隔 (秒)")]
        [SerializeField] private float smellInterval = 10f;
        [SerializeField] private float smellSpeed = 1.6f;

        [Header("飛びつく")]
        [Tooltip("これより近い相手には、飛びつかずに殴る (m)")]
        [SerializeField] private float leapDistance = 2.2f;

        [Header("回復する")]
        [Tooltip("最後に攻撃を受けてから、体力が戻り始めるまでの時間 (秒)")]
        [SerializeField] private float healDelay = 4f;
        [Tooltip("1秒に戻る体力。生き残った相手が弱りきったままだと、最後の戦いがあっけない")]
        [SerializeField] private float healSpeed = 5f;

        private float healed; // まだ体力に足していない、1に満たない分
        private Health target;
        private Vector3 lastSeenPosition;
        private float lastSeenTime;
        private float nextSmellTime;

        protected override bool IsEnemy(Health other) => true;

        private void Awake()
        {
            // 始まってすぐは、全員が一斉に動き出さないようにする
            nextSmellTime = Time.time + smellInterval * Random.Range(0.5f, 1.5f);
        }

        protected override Health Think()
        {
            Recover();
            Health seen = FindTarget();
            if (seen != null)
            {
                target = seen;
                lastSeenPosition = seen.transform.position;
                lastSeenTime = Time.time;
                if (Self.DistanceTo(seen) <= Attack.Range) Attack.Begin(seen);
                else if (CanLeapAt(seen))
                {
                    Stop();
                    Leap.Begin(seen, Self.OffsetTo(seen));
                }
                else MoveTo(lastSeenPosition, chaseSpeed);
                return target;
            }

            if (target == null)
            {
                Prowl();
                return null;
            }

            // 攻撃で足を止めた後に見失ったときは、最後に見た場所へ歩き直す
            if (!Agent.pathPending && !Agent.hasPath && !HasReachedLastSeen()) MoveTo(lastSeenPosition, chaseSpeed);

            if (target.IsDead || HasReachedLastSeen() || Time.time - lastSeenTime > memoryTime)
            {
                target = null;
                Rest(1f);
            }

            return target;
        }

        private void Recover()
        {
            if (Time.time - Self.LastHitTime < healDelay) return;
            healed += healSpeed * Time.deltaTime;
            int whole = Mathf.FloorToInt(healed);
            healed -= whole;
            Self.Heal(whole);
        }

        private Health FindTarget()
        {
            Health attacker = Self.LastAttacker;
            if (attacker != null && Time.time - Self.LastHitTime < angerTime && CanSee(attacker, true)) return attacker;

            return FindNearestEnemy(target != null);
        }

        private bool CanLeapAt(Health other)
        {
            float distance = Self.DistanceTo(other);
            return Leap.IsReady && distance >= leapDistance && distance <= Leap.Range
                && Vector3.Angle(transform.forward, Self.OffsetTo(other)) < 25f
                && !NavMesh.Raycast(transform.position, other.transform.position, out _, NavMesh.AllAreas);
        }

        // 数が減っても、いつかは必ず出会って決着がつくように、ときどき近くのゾンビの方へ向かう
        private void Prowl()
        {
            if (Time.time < nextSmellTime)
            {
                Wander();
                return;
            }

            nextSmellTime = Time.time + smellInterval * Random.Range(0.7f, 1.3f);
            Health rival = FindNearestRival();
            if (rival != null) MoveTo(rival.transform.position, smellSpeed);
        }

        private Health FindNearestRival()
        {
            Health nearest = null;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == Self || other.Team != Team.Zombie || other.IsDead) continue;
                if (nearest == null || Self.DistanceTo(other) < Self.DistanceTo(nearest)) nearest = other;
            }

            return nearest;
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
