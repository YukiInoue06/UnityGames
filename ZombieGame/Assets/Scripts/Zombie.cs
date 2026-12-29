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
        [SerializeField] private float smellInterval = 15f;
        [Tooltip("ゾンビがこれより多く残っている間は、その分だけ間隔をのばす。最初から集まると、あっという間に減ってしまう")]
        [SerializeField] private int fewZombies = 8;
        [SerializeField] private float smellSpeed = 1.6f;

        [Header("飛びつく")]
        [Tooltip("これより近い相手には、飛びつかずに殴る (m)")]
        [SerializeField] private float leapDistance = 2.2f;

        [Header("緑の弾を吐く")]
        [Tooltip("これより近い相手には、吐かずに歩み寄る (m)")]
        [SerializeField] private float spitDistance = 3f;
        [Tooltip("吐けるようになってから、実際に吐くまで、いちばん長くて何秒待つか。何体もが一斉に吐かないようにする")]
        [SerializeField] private float spitDelay = 3f;

        private Health target;
        private Vector3 lastSeenPosition;
        private float lastSeenTime;
        private float lastSmellTime;
        private float nextSpitTime;
        private float patience; // 間隔のばらつき。全員が一斉に動き出さないようにする

        protected override bool IsEnemy(Health other) => true;

        private void Awake()
        {
            lastSmellTime = Time.time;
            patience = Random.Range(0.3f, 1.3f);
        }

        protected override Health Think()
        {
            Health seen = FindTarget();
            if (seen != null)
            {
                // 出会い頭には吐かない
                if (target == null) nextSpitTime = Mathf.Max(nextSpitTime, Time.time + Random.Range(0.2f, 0.5f) * spitDelay);
                target = seen;
                lastSeenPosition = seen.transform.position;
                lastSeenTime = Time.time;
                if (Self.DistanceTo(seen) <= Attack.Range) Attack.Begin(seen);
                else if (CanLeapAt(seen))
                {
                    Stop();
                    Leap.Begin(seen, Self.OffsetTo(seen));
                }
                else if (CanSpitAt(seen))
                {
                    Stop();
                    Spit.Begin(seen, Self.OffsetTo(seen));
                    nextSpitTime = Time.time + Spit.Wait + Random.value * spitDelay;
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

        private bool CanSpitAt(Health other)
        {
            float distance = Self.DistanceTo(other);
            return Spit.IsReady && Time.time >= nextSpitTime && distance >= spitDistance && distance <= Spit.Range
                && Vector3.Angle(transform.forward, Self.OffsetTo(other)) < 25f;
        }

        // 数が減っても、いつかは必ず出会って決着がつくように、ときどき近くのゾンビの方へ向かう
        private void Prowl()
        {
            float wait = smellInterval * patience * Mathf.Clamp((float)CountRivals() / fewZombies, 1f, 3f);
            if (Time.time - lastSmellTime < wait)
            {
                Wander();
                return;
            }

            lastSmellTime = Time.time;
            patience = Random.Range(0.7f, 1.3f);
            Health rival = FindNearestRival();
            if (rival != null) MoveTo(rival.transform.position, smellSpeed);
        }

        private bool IsRival(Health other)
        {
            return other != Self && other.Team == Team.Zombie && !other.IsDead;
        }

        private int CountRivals()
        {
            int count = 0;
            for (int i = 0; i < Health.All.Count; i++)
            {
                if (IsRival(Health.All[i])) count++;
            }

            return count;
        }

        private Health FindNearestRival()
        {
            Health nearest = null;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (!IsRival(other)) continue;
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
