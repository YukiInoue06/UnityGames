using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// 自分で動くゾンビ。最後の1体になろうとして、人間もほかのゾンビもプレイヤーも、目に入った相手から襲う。
    /// 見失うと、最後に見た場所まで行く。だれも見えないときは、ときどきほかのゾンビの居場所をかぎつけて向かう。
    /// 敵が近くにいない間に、倒れた人間を吸い取って強くなる。体の強さは、プレイヤーと同じ部品と数値で決まる。
    /// ガスが迫ると、ほかのことをやめて安全な方へ走る。
    /// </summary>
    [RequireComponent(typeof(Absorber), typeof(ZombieLevel))]
    public class Zombie : Npc
    {
        // 倒れた体に向かい始めてから、この時間 (秒) で吸い始められなければ、たどり着けないとみなす
        private const float FoodPatience = 7f;
        private const float FoodLookInterval = 0.3f;
        // 試合が予定より早く進んでいるときに、ほかのゾンビと戦い始める距離を、どれだけ縮めるか (割合)
        private const float CalmRate = 0.65f;
        // ガスの中でも、縁からこれより奥でなければ、手の届く相手を殴る (m)
        private const float FightInGas = 2f;

        [Header("追いかける")]
        [Tooltip("人間の逃げ足より遅くしておく。飛びつけば追いつける")]
        [SerializeField] private float chaseSpeed = 2.6f;
        [Tooltip("見失ってから、あきらめるまでの最長の時間 (秒)")]
        [SerializeField] private float memoryTime = 6f;
        [Tooltip("殴られてから、その相手を優先してねらう時間 (秒)")]
        [SerializeField] private float angerTime = 5f;
        [Tooltip("いちばんおとなしいときでも、ほかのゾンビがこれより近づけば戦う (m)。激しくなるほどのびて、最後は見える相手すべてに向かう")]
        [SerializeField] private float quarrelDistance = 2.5f;

        [Header("かぎつける")]
        [Tooltip("いちばん激しいときに、いちばん近いゾンビの居場所へ向かう間隔 (秒)。おとなしいほど長くなる")]
        [SerializeField] private float smellInterval = 15f;
        [SerializeField] private float smellSpeed = 1.6f;

        [Header("飛びつく")]
        [Tooltip("これより近い相手には、飛びつかずに殴る (m)")]
        [SerializeField] private float leapDistance = 2.2f;

        [Header("緑の弾を吐く")]
        [Tooltip("これより近い相手には、吐かずに歩み寄る (m)")]
        [SerializeField] private float spitDistance = 3f;
        [Tooltip("吐けるようになってから、実際に吐くまで、いちばん長くて何秒待つか。何体もが一斉に吐かないようにする")]
        [SerializeField] private float spitDelay = 3f;

        [Header("人間を吸い取る")]
        [Tooltip("倒れた人間に気づく距離 (m)")]
        [SerializeField] private float foodDistance = 8f;
        [Tooltip("敵がこれより近くにいる間は、吸い取りに行かない (m)")]
        [SerializeField] private float safeDistance = 4.5f;
        [Tooltip("吸い取っている間に、敵がこれより近づいたら、やめて戦う (m)")]
        [SerializeField] private float alarmDistance = 3f;

        private Absorber absorber;
        private ZombieLevel level;
        private HumanRemains food;    // 吸い取りに向かっている体。いなければnull
        private HumanRemains refused; // たどり着けず、あきらめた体
        private float foodTime;       // 向かい始めた時刻
        private float nextFoodLookTime;
        private Health target;
        private Vector3 lastSeenPosition;
        private float lastSeenTime;
        private float lastSmellTime;
        private float nextSpitTime;
        private float patience; // 間隔のばらつき。全員が一斉に動き出さないようにする

        // 人間はいつでも襲う。ほかのゾンビには、試合の進み具合に合わせた距離まで近づいたときだけ向かう
        protected override bool IsEnemy(Health other)
        {
            if (other.Team == Team.Human || other == target) return true;

            float rage = MatchPace.Rage;
            float limit = rage >= 0f ? Mathf.Lerp(quarrelDistance, ViewDistance, rage) : quarrelDistance * (1f + CalmRate * rage);
            return Self.DistanceTo(other) <= limit;
        }

        private void Awake()
        {
            lastSmellTime = Time.time;
            patience = Random.Range(0.3f, 1.3f);
            absorber = GetComponent<Absorber>();
            level = GetComponent<ZombieLevel>();
        }

        private float ChaseSpeed => chaseSpeed * level.SpeedRate;

        protected override void OnInterrupted()
        {
            absorber.Tick(false);
            food = null;
        }

        protected override Health Think()
        {
            Health seen = FindTarget();
            if (Gas.IsUrgent)
            {
                RunFromGas(seen);
                return seen;
            }

            if (Eat(seen)) return null;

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
                else if (GasZone.IsGas(lastSeenPosition)) Stop(); // ガスの中までは追わない
                else MoveTo(lastSeenPosition, ChaseSpeed);
                return target;
            }

            if (target == null)
            {
                Prowl();
                return null;
            }

            // 攻撃で足を止めた後に見失ったときは、最後に見た場所へ歩き直す
            if (!Agent.pathPending && !Agent.hasPath && !HasReachedLastSeen()) MoveTo(lastSeenPosition, ChaseSpeed);

            if (target.IsDead || HasReachedLastSeen() || Time.time - lastSeenTime > memoryTime)
            {
                target = null;
                Rest(1f);
            }

            return target;
        }

        // 安全な方へ走る。縁のそばにいるうちは、手の届く相手だけ殴る
        private void RunFromGas(Health seen)
        {
            OnInterrupted();
            target = null;
            if (seen != null && !GasZone.IsGas(transform.position, -FightInGas) && Self.DistanceTo(seen) <= Attack.Range) Attack.Begin(seen);
            else MoveTo(Gas.Place, ChaseSpeed);
        }

        // 倒れた人間がいれば、吸い取りに行く。いないか、敵が近いか、もう最大レベルならfalse
        private bool Eat(Health seen)
        {
            bool safe = !absorber.IsFull && IsSafe(seen);
            absorber.Tick(safe);
            if (absorber.Target != null)
            {
                Vector3 offset = absorber.OffsetToTarget();
                Stop();
                Face(offset);
                Agent.Move(Self.StepAroundBodies(offset.normalized * (absorber.ApproachSpeed * Time.deltaTime)));
                return true;
            }

            if (safe) LookForFood();
            else food = null;
            if (food == null) return false;

            MoveTo(food.Center, ChaseSpeed);
            return true;
        }

        private bool IsSafe(Health seen)
        {
            Health attacker = Self.LastAttacker;
            if (attacker != null && !attacker.IsDead && Time.time - Self.LastHitTime < angerTime) return false;

            return seen == null || Self.DistanceTo(seen) > (absorber.IsDraining ? alarmDistance : safeDistance);
        }

        private void LookForFood()
        {
            if (food != null && Time.time - foodTime > FoodPatience) refused = food;
            if (food != null && food != refused && food.isActiveAndEnabled) return;

            food = null;
            if (Time.time < nextFoodLookTime) return;
            nextFoodLookTime = Time.time + FoodLookInterval;
            food = FindNearestFood();
            foodTime = Time.time;
        }

        private HumanRemains FindNearestFood()
        {
            HumanRemains nearest = null;
            float nearestDistance = foodDistance;
            Vector3 eye = transform.position + Vector3.up * EyeHeight;
            for (int i = 0; i < HumanRemains.All.Count; i++)
            {
                HumanRemains remains = HumanRemains.All[i];
                if (!remains.IsReady || remains == refused || GasZone.IsGas(remains.Center, 1f)) continue;

                float distance = (remains.Center - transform.position).magnitude;
                if (distance >= nearestDistance || Physics.Linecast(eye, remains.Center + Vector3.up * 0.3f)) continue;
                nearest = remains;
                nearestDistance = distance;
            }

            return nearest;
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

        // 数が減っても、いつかは必ず出会って決着がつくように、ときどき近くのゾンビの方へ向かう。ガスが来る前には、安全な方へ移る
        private void Prowl()
        {
            if (Gas.ShouldLeave(false))
            {
                MoveTo(Gas.Place, smellSpeed);
                return;
            }

            float wait = smellInterval * patience / Mathf.Max(MatchPace.Rage, 0.1f);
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
            return other != Self && other.Team == Team.Zombie && !other.IsDead && !GasZone.IsGas(other.transform.position);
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
