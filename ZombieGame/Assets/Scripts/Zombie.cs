using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// 自分で動くゾンビ。最後の1体になろうとして、人間もほかのゾンビもプレイヤーも、目に入った相手から襲う。
    /// 見失うと、最後に見た場所まで行く。だれも見えないときは、ときどきほかのゾンビの居場所をかぎつけて向かう。
    /// 敵が近くにいない間に、倒れた人間を吸い取って強くなり、落ちている物を拾う。体の強さは、プレイヤーと同じ部品と数値で決まる。
    /// ガスが迫ると、ほかのことをやめて安全な方へ走る。
    /// </summary>
    [RequireComponent(typeof(Absorber), typeof(ZombieLevel))]
    public class Zombie : Npc
    {
        // 試合が予定より早く進んでいるときに、ほかのゾンビと戦い始める距離を、どれだけ縮めるか (割合)
        private const float CalmRate = 0.65f;
        // ガスの中でも、縁からこれより奥でなければ、手の届く相手を殴る (m)
        private const float FightInGas = 2f;

        [Header("追いかける")]
        [Tooltip("走って追う速さ。プレイヤーが走る速さより遅くしておく。全力で逃げれば振り切れる")]
        [SerializeField] private float chaseSpeed = 4f;
        [Tooltip("見失ってから、あきらめるまでの最長の時間 (秒)")]
        [SerializeField] private float memoryTime = 6f;
        [Tooltip("殴られてから、その相手を優先してねらう時間 (秒)")]
        [SerializeField] private float angerTime = 5f;
        [Tooltip("いちばんおとなしいときでも、ほかのゾンビがこれより近づけば戦う (m)。激しくなるほどのびて、最後は見える相手すべてに向かう")]
        [SerializeField] private float quarrelDistance = 2.5f;
        [Tooltip("人が動かすゾンビがこれより近くに見えれば、いつでも襲う (m)")]
        [SerializeField] private float huntDistance = 6f;

        [Header("かぎつける")]
        [Tooltip("いちばん激しいときに、いちばん近いゾンビの居場所へ向かう間隔 (秒)。おとなしいほど長くなる")]
        [SerializeField] private float smellInterval = 15f;
        [SerializeField] private float smellSpeed = 1.6f;

        [Header("飛びつく")]
        [Tooltip("これより近い相手には、飛びつかずに殴る (m)")]
        [SerializeField] private float leapDistance = 2.2f;

        [Header("スキルを使う")]
        [Tooltip("使えるようになってから、実際に使うまで、いちばん長くて何秒待つか。何体もが一斉に使わないようにする")]
        [SerializeField] private float skillDelay = 2f;

        [Header("人間を吸い取る、物を拾う")]
        [Tooltip("倒れた人間に気づく距離 (m)")]
        [SerializeField] private float foodDistance = 8f;
        [Tooltip("傷ついているときに、体力が戻るビンに気づく距離 (m)")]
        [SerializeField] private float tonicDistance = 12f;
        [Tooltip("脳みそ、注射器、盾に気づく距離 (m)")]
        [SerializeField] private float bonusDistance = 5f;
        [Tooltip("敵がこれより近くにいる間は、吸い取りにも、拾いにも行かない (m)")]
        [SerializeField] private float safeDistance = 4.5f;
        [Tooltip("吸い取っている間に、敵がこれより近づいたら、やめて戦う (m)")]
        [SerializeField] private float alarmDistance = 3f;

        private Absorber absorber;
        private ZombieLevel level;
        private PowerUp power;
        private Errand<HumanRemains> food; // 吸い取りに行く
        private Errand<Item> tonic;        // ビンを拾いに行く
        private Errand<Item> bonus;        // 脳みそ、注射器、盾を拾いに行く
        private Health target;
        private Vector3 lastSeenPosition;
        private float lastSeenTime;
        private float lastSmellTime;
        private float nextSkillTime;
        private float patience; // 間隔のばらつき。全員が一斉に動き出さないようにする

        // 人間はいつでも襲う。ほかのゾンビには、試合の進み具合に合わせた距離まで近づいたときだけ向かう。
        // 人が動かすゾンビには、もっと遠くからでも向かう
        protected override bool IsEnemy(Health other)
        {
            if (other.Team == Team.Human || other == target) return true;

            float rage = MatchPace.Rage;
            float limit = rage >= 0f ? Mathf.Lerp(quarrelDistance, ViewDistance, rage) : quarrelDistance * (1f + CalmRate * rage);
            float distance = Self.DistanceTo(other);
            return distance <= limit || (distance <= huntDistance && IsPlayed(other));
        }

        // 人が動かしているゾンビ。オンラインの試合では、ほかの端末の人も含む
        private static bool IsPlayed(Health other)
        {
            return other.TryGetComponent(out OnlineBody body) ? body.IsPlayer : other.TryGetComponent<PlayerController>(out _);
        }

        private void Awake()
        {
            lastSmellTime = Time.time;
            patience = Random.Range(0.3f, 1.3f);
            absorber = GetComponent<Absorber>();
            level = GetComponent<ZombieLevel>();
            power = GetComponent<PowerUp>();
            food = new Errand<HumanRemains>(remains => remains.IsReady, remains => remains.Center);
            // ビンは、むだなく使えるようになるまで取っておく
            tonic = new Errand<Item>(thing => thing.Kind == ItemKind.Tonic && Self.Missing >= thing.Amount, thing => thing.Position);
            bonus = new Errand<Item>(WantsBonus, thing => thing.Position);
        }

        // もう強くなっている間は、同じ物を取りに行かない
        private bool WantsBonus(Item thing)
        {
            if (thing.Kind == ItemKind.Brain) return thing.IsUseful(Self);
            return thing.Kind != ItemKind.Tonic && !power.IsActive(thing.Kind);
        }

        private float ChaseSpeed => chaseSpeed * level.SpeedRate;

        // 最大レベルになったら、体力が減っているときだけ吸い取る
        private bool IsHungry => !level.IsMax || Self.Missing > 0;

        protected override void OnInterrupted()
        {
            absorber.Tick(false);
            food.Drop();
            DropItems();
        }

        protected override Health Think()
        {
            Health seen = FindTarget();
            if (Gas.IsUrgent)
            {
                RunFromGas(seen);
                return seen;
            }

            if (Eat(seen))
            {
                DropItems();
                return null;
            }

            if (Fetch(seen)) return null;

            if (seen != null)
            {
                // 出会い頭にはスキルを使わない
                if (target == null) nextSkillTime = Mathf.Max(nextSkillTime, Time.time + Random.Range(0.2f, 0.5f) * skillDelay);
                Remember(seen);
                if (CanUseSkillOn(seen))
                {
                    Stop();
                    Skill.Begin(seen, Self.OffsetTo(seen));
                    nextSkillTime = Time.time + Skill.Wait + Random.Range(0.3f, 1f) * skillDelay;
                }
                else if (Self.DistanceTo(seen) <= Attack.Range) Attack.Begin(seen);
                else if (CanLeapAt(seen))
                {
                    Stop();
                    Leap.Begin(seen, Self.OffsetTo(seen));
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

        private void Remember(Health seen)
        {
            target = seen;
            lastSeenPosition = seen.transform.position;
            lastSeenTime = Time.time;
        }

        // 見えている敵を追い回す。見失ったら、最後に見た場所へ行く
        protected override void Rampage()
        {
            Health seen = FindTarget();
            if (seen != null) Remember(seen);
            float speed = ChaseSpeed * Skill.RunRate;
            if (Gas.IsUrgent) MoveTo(Gas.Place, speed);
            else if (target == null || GasZone.IsGas(lastSeenPosition)) Stop();
            else if (seen == null || Self.DistanceTo(seen) > MeleeAttack.ClosestDistance) MoveTo(lastSeenPosition, speed);
            else
            {
                Stop();
                Face(seen);
            }
        }

        // 安全な方へ走る。縁のそばにいるうちは、手の届く相手だけ殴る
        private void RunFromGas(Health seen)
        {
            OnInterrupted();
            target = null;
            if (seen != null && !GasZone.IsGas(transform.position, -FightInGas) && Self.DistanceTo(seen) <= Attack.Range) Attack.Begin(seen);
            else MoveTo(Gas.Place, ChaseSpeed);
        }

        // 倒れた人間がいれば、吸い取りに行く。いないか、敵が近いか、吸い取っても役に立たないならfalse
        private bool Eat(Health seen)
        {
            bool safe = IsHungry && IsSafe(seen);
            absorber.Tick(safe);
            if (absorber.Target != null)
            {
                Vector3 offset = absorber.OffsetToTarget();
                Stop();
                Face(offset);
                Agent.Move(Self.StepAroundBodies(offset.normalized * (absorber.ApproachSpeed * Time.deltaTime)));
                return true;
            }

            if (!safe) food.Drop();
            if (!safe || !food.Continue(HumanRemains.All, Eye, foodDistance)) return false;

            MoveTo(food.Place, ChaseSpeed);
            return true;
        }

        // ほしい物が落ちていれば、拾いに行く。触れれば手に入る
        private bool Fetch(Health seen)
        {
            ItemField field = ItemField.Current;
            if (field == null || !IsSafe(seen))
            {
                DropItems();
                return false;
            }

            if (tonic.Continue(field.All, Eye, tonicDistance))
            {
                bonus.Drop();
                MoveTo(tonic.Place, ChaseSpeed);
                return true;
            }

            if (!bonus.Continue(field.All, Eye, bonusDistance)) return false;
            MoveTo(bonus.Place, ChaseSpeed);
            return true;
        }

        private void DropItems()
        {
            tonic.Drop();
            bonus.Drop();
        }

        private Vector3 Eye => transform.position + Vector3.up * EyeHeight;

        private bool IsSafe(Health seen)
        {
            Health attacker = Self.LastAttacker;
            if (attacker != null && !attacker.IsDead && Time.time - Self.LastHitTime < angerTime) return false;

            return seen == null || Self.DistanceTo(seen) > (absorber.IsDraining ? alarmDistance : safeDistance);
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

        private bool CanUseSkillOn(Health other)
        {
            float distance = Self.DistanceTo(other);
            return Skill.IsReady && Time.time >= nextSkillTime && distance >= Skill.Closest && distance <= Skill.Range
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
