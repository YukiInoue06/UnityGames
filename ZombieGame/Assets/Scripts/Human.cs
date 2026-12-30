using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// 人間。家に立てこもる者と、外を歩く者がいる。どちらになるかは、落ち着いているときに家の中にいるかどうかで決まる。
    /// 立てこもる者は、家から出ずに入口を見張る。バットの者は入口の脇で待ちぶせ、銃の者は入口の見える奥から撃ち、
    /// 武器のない者は奥に隠れる。押し入られてどうしようもなくなると、外へ逃げ出す。
    /// 外を歩く者は、町のあちこちを回る。武器のない者は、武器を持った者が近くにいれば付いて行き、
    /// ゾンビを引き離せたときは、守ってくれる人のいる家へ逃げ込む。
    /// 銃を持った者は、ゾンビに近づかれると、背中の斧に持ち替えて戦う。離れると、また銃に戻す。
    /// ガスが迫ると、立てこもる者も家を捨てて、まだ安全な家か広場へ移る。
    /// </summary>
    public class Human : Npc
    {
        // 銃を持った人間が逃げ始めたら、止まるまでに余分に離れる距離 (m)
        private const float ExtraDistance = 2f;
        // 見回す速さ (度/秒)
        private const float GlanceSpeed = 110f;
        // 武器を持った者に付いて行くとき、これだけ後ろを歩く (m)
        private const float FollowDistance = 1.8f;
        // 家を出てしまっても、入口からこれより近ければ戻る (m)
        private const float ReturnDistance = 8f;
        // 銃を持った者は、入口からこれくらい離れて見張る (m)
        private const float GunPostDistance = 5f;
        // 立つ場所に、もうだれかがいるとみなす距離 (m)
        private const float PostSpace = 1f;
        private const float ChestHeight = 1.1f;
        // 歩こうとしても進めないときに、あきらめるまでの時間 (秒)
        private const float GiveUpTime = 1f;

        private static readonly List<Human> all = new List<Human>();

        [Header("気づく")]
        [Tooltip("耳のよさ。ゾンビの立てた音が、画面の音の表示に出る距離の何倍まで聞こえるか")]
        [SerializeField, Range(0f, 1f)] private float hearing = 0.4f;
        [Tooltip("ゾンビを見つけたときに、近くの人間へ知らせる距離 (m)")]
        [SerializeField] private float shoutDistance = 8f;
        [Tooltip("ゾンビに気づいてから、用心している時間 (秒)")]
        [SerializeField] private float waryTime = 12f;

        [Header("外を歩く")]
        [Tooltip("用心している間の、歩く速さ (m/秒)")]
        [SerializeField] private float warySpeed = 2f;
        [Tooltip("武器のない者が、武器を持った者に付いて行く距離 (m)")]
        [SerializeField] private float followRange = 10f;
        [Tooltip("守ってくれる人のいる家へ、逃げ込もうとする距離 (m)")]
        [SerializeField] private float refugeDistance = 16f;
        [Tooltip("ガスに追われたときに、次に立てこもる家を探す距離 (m)")]
        [SerializeField] private float moveDistance = 45f;

        [Header("戦う")]
        [Tooltip("体力の割合がこれより多い間は、逃げずに戦う。1なら最初から逃げる")]
        [SerializeField, Range(0f, 1f)] private float fleeBelow = 1f;
        [Tooltip("ゾンビに歩み寄る速さ (m/秒)")]
        [SerializeField] private float fightSpeed = 1.6f;
        [Tooltip("銃を持っているときに、ゾンビにこれより近づかれたら逃げる距離 (m)")]
        [SerializeField] private float keepDistance = 4.5f;
        [Tooltip("ゾンビがこれより近づいたら、銃を撃つのをやめて、近接武器に持ち替える (m)")]
        [SerializeField] private float tooCloseToShoot = 2.4f;
        [Tooltip("近接武器を持っているときに、ゾンビがこれより離れたら、銃に持ち替える (m)")]
        [SerializeField] private float farEnoughToShoot = 5.5f;

        [Header("逃げる")]
        [Tooltip("プレイヤーの走り(5)より遅く、ゾンビの追う速さ(2.6)より速くしておく")]
        [SerializeField] private float fleeSpeed = 3.6f;
        [Tooltip("一度に走る距離 (m)")]
        [SerializeField] private float fleeDistance = 7f;
        [Tooltip("逃げる先を選び直す間隔 (秒)")]
        [SerializeField] private float fleeInterval = 0.3f;
        [Tooltip("ゾンビが見えなくなってから、落ち着くまでの時間 (秒)")]
        [SerializeField] private float calmTime = 3f;

        [Header("反撃")]
        [Tooltip("殴ってから、次に殴れるようになるまでの時間 (秒)")]
        [SerializeField] private float attackInterval = 2f;

        private WeaponSwitch weapons; // 持ち替える武器のない者はnull
        private EscapeRoute route;
        private Shelter home; // 立てこもっている家。外を歩いている間はnull
        private Vector3 place; // 立つと決めた場所。外なら、歩いて行く先

        private Health threat;
        private float lastThreatTime;
        private float nextFleeTime;
        private float nextAttackTime;
        private float nextPostTime;
        private bool isRetreating;
        private bool isLeaving; // ガスを逃れて、安全な所へ向かっている

        private Vector3 danger; // ゾンビがいると気づいた場所
        private float dangerTime = float.NegativeInfinity;
        private float turnTime = float.NegativeInfinity;  // dangerの方を向き始める時刻
        private float watchUntil = float.NegativeInfinity; // dangerの方を見るのをやめる時刻
        private float nextListenTime;
        private float nextGlanceTime;
        private Vector3 glance;
        private float lastStepTime; // 最後に歩いていた時刻

        private Human guard; // 付いて行っている、武器を持った人間。いなければnull
        private float nextFollowTime;

        /// <summary>今シーンにいる人間全員。倒れた体も含む。</summary>
        public static IReadOnlyList<Human> All => all;

        /// <summary>武器を持っていて、ほかの人間を守れる。</summary>
        public bool IsGuard => IsArmed && !Self.IsDead;

        /// <summary>spotに、もうだれかが立っているか、向かっている。selfは数えない。</summary>
        public static bool IsTaken(Vector3 spot, Health self)
        {
            for (int i = 0; i < all.Count; i++)
            {
                Human other = all[i];
                if (other.Self == self || other.Self.IsDead) continue;
                if ((other.place - spot).magnitude < PostSpace) return true;
            }

            return false;
        }

        private bool IsArmed => Gun != null || fleeBelow < 1f;

        // 銃を持った者が、近接武器で戦っている
        private bool IsBrawling => weapons != null && weapons.IsMelee;

        private bool IsWary => Time.time - dangerTime < waryTime;

        protected override float WanderSpeed => IsWary ? warySpeed : base.WanderSpeed;

        protected override bool IsEnemy(Health other) => other.Team == Team.Zombie;

        private void OnEnable()
        {
            all.Add(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
        }

        protected override void Start()
        {
            base.Start();
            weapons = GetComponent<WeaponSwitch>();
            route = new EscapeRoute(Self, fleeSpeed, Attack.Range);
            home = Shelter.At(transform.position);
            place = transform.position;
        }

        protected override Health Think()
        {
            Health seen = FindNearestEnemy(threat != null);
            if (seen == null) seen = FindAttacker();
            if (seen != null)
            {
                if (threat == null) Shout(seen);
                threat = seen;
                lastThreatTime = Time.time;
                danger = seen.transform.position;
                dangerTime = Time.time;
            }

            if (SwitchWeapon(seen)) return threat;

            if (seen != null)
            {
                if (Self.DistanceTo(seen) <= Attack.Range && Time.time >= nextAttackTime)
                {
                    nextAttackTime = Time.time + attackInterval;
                    nextFleeTime = 0f; // 殴り終えたら、すぐに逃げ直す
                    Attack.Begin(seen);
                    return threat;
                }

                if (CanShootAt(seen))
                {
                    nextFleeTime = 0f;
                    Stop();
                    Gun.Begin(seen);
                    return threat;
                }
            }

            if (threat != null && (threat.IsDead || Time.time - lastThreatTime > calmTime)) CalmDown();
            if (Gas.IsUrgent)
            {
                LeaveForSafety(fleeSpeed);
                return threat;
            }

            if (threat == null) KeepWatch();
            else if (IsBrave()) Fight();
            else Flee();
            return threat;
        }

        // ねらっている間に、どのゾンビかに近づかれたら、撃つのをやめる
        protected override void OnInterrupted()
        {
            if (Gun == null || !Gun.IsActive) return;
            Health near = FindNearestEnemy(true);
            if (near != null && Self.DistanceTo(near) < tooCloseToShoot) Gun.Cancel();
        }

        // 見えない所から攻撃されても、すぐ近くなら、だれにやられたか分かる
        private Health FindAttacker()
        {
            Health attacker = Self.LastAttacker;
            return attacker != null && !attacker.IsDead && Time.time - Self.LastHitTime < 1f
                && Self.DistanceTo(attacker) < ViewDistance ? attacker : null;
        }

        private void CalmDown()
        {
            threat = null;
            lastStepTime = Time.time;
            Shelter here = Shelter.At(transform.position);
            if (here != null) home = here;
            else if (home != null && (home.Contains(danger) || !IsNearHome())) home = null;
            Stop();
            Notice(danger); // 本当にいなくなったか、もう一度見る
        }

        private bool IsNearHome()
        {
            return home.Contains(transform.position) || (home.Door - transform.position).magnitude < ReturnDistance;
        }

        // ---- 気づく ----

        // 近くの人間に、ゾンビのいる方を知らせる
        private void Shout(Health zombie)
        {
            for (int i = 0; i < all.Count; i++)
            {
                Human other = all[i];
                if (other == this || other.Self.IsDead || other.threat != null) continue;
                if (Self.DistanceTo(other.Self) > shoutDistance) continue;
                other.Notice(zombie.transform.position);
            }
        }

        // 少し遅れてそちらを向き、様子を見る
        private void Notice(Vector3 position)
        {
            danger = position;
            dangerTime = Time.time;
            turnTime = Time.time + Random.Range(0.15f, 0.5f);
            watchUntil = turnTime + Random.Range(1.2f, 2.2f);
            nextListenTime = watchUntil + 2f;
        }

        private void Listen()
        {
            if (Time.time < nextListenTime) return;

            nextListenTime = Time.time + 0.2f;
            if (NoiseMaker.Hear(transform.position, Team.Zombie, hearing, Time.time - 0.5f, out Noise noise)) Notice(noise.Position);
        }

        // ---- ゾンビが見えないとき ----

        private void KeepWatch()
        {
            Listen();
            if (Time.time >= turnTime && Time.time < watchUntil)
            {
                Rest(0.1f); // 見終わったら、すぐに次の場所へ動く
                Face(danger - transform.position);
                nextGlanceTime = watchUntil + 1f;
                lastStepTime = Time.time;
                return;
            }

            if (Agent.velocity.magnitude > 0.2f) lastStepTime = Time.time;
            // 向かっている途中で次の範囲に入っても、決めた所までは行く
            bool onTheWay = isLeaving && (place - transform.position).magnitude > 0.5f && Time.time - lastStepTime < GiveUpTime;
            if (onTheWay || Gas.ShouldLeave(home != null))
            {
                LeaveForSafety(warySpeed);
                return;
            }

            isLeaving = false;
            if (home != null && !IsNearHome()) home = null;
            // ガスを逃れてたどり着いた家には、そのまま立てこもる
            if (home == null && HasArrived()) home = Shelter.At(transform.position);
            // せまい所で向かい合って進めないときは、あきらめて立ち止まり、相手を通す
            if (HasArrived()) lastStepTime = Time.time;
            else if (Time.time - lastStepTime > GiveUpTime) Stop();
            if (!Follow()) Wander();
            if (HasArrived()) Glance();
            else nextGlanceTime = 0f; // 着いたら、すぐに見回す
        }

        // ガスに包まれない所へ移る。まだ安全な家が近くにあれば、そこへ立てこもりに行く
        private void LeaveForSafety(float speed)
        {
            if (home != null || !isLeaving)
            {
                home = null;
                guard = null;
                isLeaving = true;
                if (FindSafeHouse(out Vector3 post)) Gas.Place = post;
            }

            place = Gas.Place;
            MoveTo(place, speed);
        }

        private bool FindSafeHouse(out Vector3 post)
        {
            post = transform.position;
            float nearest = moveDistance;
            for (int i = 0; i < Shelter.All.Count; i++)
            {
                Shelter house = Shelter.All[i];
                float distance = (house.Door - transform.position).magnitude;
                if (distance >= nearest || GasZone.IsDoomed(house.Porch)) continue;

                Vector3 spot = house.Post(Random.Range(0, house.PostCount));
                if (GasZone.IsDoomed(spot) || IsTaken(spot, Self)) continue;
                post = spot;
                nearest = distance;
            }

            return nearest < moveDistance;
        }

        // 立ち止まっている間は、あちこちを見回す。立てこもっている間は、入口の方を見る
        private void Glance()
        {
            if (Time.time >= nextGlanceTime)
            {
                nextGlanceTime = Time.time + Random.Range(1.5f, 4f);
                Vector3 front = home != null ? home.Door - transform.position : transform.forward;
                float side = home != null ? 35f : 80f;
                glance = Quaternion.Euler(0f, Random.Range(-side, side), 0f) * front;
            }

            Face(glance, GlanceSpeed);
        }

        protected override float ChooseRestTime() => home != null ? Random.Range(6f, 14f) : Random.Range(2f, 5f);

        protected override bool ChooseSpot(out Vector3 spot)
        {
            if (home != null)
            {
                bool found = ChoosePost(out place);
                spot = place;
                return found;
            }

            if (WalkPlaces.Current == null) return base.ChooseSpot(out spot);
            if (!WalkPlaces.Current.Choose(Self, IsWary ? danger : null, out spot)) return false;
            place = spot;
            return true;
        }

        // 武器を持った者が近くを歩いていれば、すぐ後ろを付いて行く
        private bool Follow()
        {
            if (Time.time < nextFollowTime) return guard != null;

            nextFollowTime = Time.time + 0.4f;
            guard = home == null ? FindGuard() : null;
            if (guard == null) return false;

            float distance = Self.DistanceTo(guard.Self);
            bool isWaiting = guard.HasArrived();
            if (distance < FollowDistance || isWaiting && distance < FollowDistance * 1.5f) Stop();
            else if (NavMesh.SamplePosition(guard.transform.position - guard.transform.forward * FollowDistance,
                out NavMeshHit hit, 1f, NavMesh.AllAreas))
                MoveTo(hit.position, distance > FollowDistance * 2f ? warySpeed : WanderSpeed);
            return true;
        }

        // 付いて行ける、武器を持った人間。自分も武器を持っているか、だれもいなければnull
        private Human FindGuard()
        {
            if (IsArmed) return null;

            Human nearest = null;
            float nearestDistance = followRange;
            for (int i = 0; i < all.Count; i++)
            {
                Human other = all[i];
                if (other == this || !other.IsGuard || other.home != null) continue;

                float distance = Self.DistanceTo(other.Self);
                if (distance >= nearestDistance || Physics.Linecast(
                    transform.position + Vector3.up * EyeHeight, other.transform.position + Vector3.up * ChestHeight)) continue;
                nearest = other;
                nearestDistance = distance;
            }

            return nearest;
        }

        // ---- 家を守る ----

        // 家の中で立つ場所を、持っている武器に合わせて選ぶ。用心している間は、いちばんよい場所から動かない
        private bool ChoosePost(out Vector3 best)
        {
            best = transform.position;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < home.PostCount; i++)
            {
                Vector3 spot = home.Post(i);
                if (IsTaken(spot, Self)) continue;

                float score = RatePost(spot);
                if (!IsWary) score += Random.Range(0f, 4f) - ((spot - transform.position).magnitude < PostSpace ? 4f : 0f);
                if (score <= bestScore) continue;
                best = spot;
                bestScore = score;
            }

            return !float.IsNegativeInfinity(bestScore);
        }

        private float RatePost(Vector3 spot)
        {
            float distance = (home.Door - spot).magnitude;
            if (!IsArmed) return distance;
            if (Gun == null) return -distance;

            bool seesDoor = !Physics.Linecast(spot + Vector3.up * EyeHeight, home.Door + Vector3.up * ChestHeight);
            return (seesDoor ? 0f : -20f) - Mathf.Abs(distance - GunPostDistance);
        }

        // ---- 戦う ----

        // 近づかれたら近接武器に、撃てるくらい離れたら銃に持ち替える。その間は足を止める
        private bool SwitchWeapon(Health seen)
        {
            if (weapons == null) return false;
            if (!weapons.IsActive)
            {
                if (!weapons.IsMelee) weapons.Hold(seen != null && Self.DistanceTo(seen) < tooCloseToShoot);
                else if (seen != null) weapons.Hold(Self.DistanceTo(seen) < farEnoughToShoot || !Gun.IsReady || !Gun.HasClearShot(seen));
                else weapons.Hold(threat != null && Time.time - lastThreatTime < calmTime);
                if (!weapons.IsActive) return false;
                isRetreating = false;
                nextFleeTime = 0f;
            }

            Stop();
            if (threat != null) Face(threat);
            return true;
        }

        // 銃を持っていれば、近づかれたときだけ逃げる
        private bool IsBrave()
        {
            if (Gun == null || IsBrawling) return Self.Ratio > fleeBelow;
            isRetreating = Self.DistanceTo(threat) < keepDistance + (isRetreating ? ExtraDistance : 0f);
            return !isRetreating;
        }

        private bool CanShootAt(Health other)
        {
            if (Gun == null || IsBrawling || !Gun.IsReady) return false;
            float distance = Self.DistanceTo(other);
            return distance <= Gun.Range && distance >= tooCloseToShoot && Gun.HasClearShot(other);
        }

        // 手の届く所まで歩み寄り、次に殴れるようになるまで身構えて待つ。銃を構えていれば、歩み寄らない
        private void Fight()
        {
            nextFleeTime = 0f; // 弱気になったら、すぐに逃げ出せるようにする
            if (Gun == null || IsBrawling)
            {
                // 押し入られるまでは、入口の脇で待ちぶせる
                if (Gun == null && home != null && home.Contains(transform.position) && !home.Contains(threat.transform.position))
                {
                    if (Time.time >= nextPostTime)
                    {
                        nextPostTime = Time.time + 0.5f;
                        if (ChoosePost(out place)) MoveTo(place, warySpeed);
                    }

                    if (HasArrived()) Face(threat);
                    return;
                }

                if (Self.DistanceTo(threat) > Attack.Range * 0.9f)
                {
                    MoveTo(threat.transform.position, fightSpeed);
                    return;
                }
            }

            Stop();
            Face(threat);
        }

        // ---- 逃げる ----

        private void Flee()
        {
            if (Time.time >= nextFleeTime)
            {
                nextFleeTime = Time.time + fleeInterval;
                if (FindEscape(out Vector3 spot)) MoveTo(spot, fleeSpeed);
                else Stop();
            }

            if (HasArrived()) Face(threat);
        }

        private bool FindEscape(out Vector3 spot)
        {
            if (home == null) return FindRefuge(out spot) || FindOpenSpot(out spot) || route.FindWayOut(out spot);
            if (route.FindRoom(home, out spot))
            {
                place = spot;
                return true;
            }

            if (!home.Contains(transform.position)) home = null;
            return FindOpenSpot(out spot);
        }

        private bool FindOpenSpot(out Vector3 spot)
        {
            return route.FindOpenSpot(threat, fleeDistance, Agent.velocity, out spot);
        }

        // ゾンビを引き離せていれば、守ってくれる人のいる、いちばん近い家に逃げ込む。銃を持った者は、逃げながら撃つので、逃げ込まない
        private bool FindRefuge(out Vector3 spot)
        {
            spot = transform.position;
            if (Gun != null) return false;

            Shelter nearest = null;
            float nearestDistance = refugeDistance;
            for (int i = 0; i < all.Count; i++)
            {
                Human other = all[i];
                if (other == this || !other.IsGuard || other.home == null) continue;
                if (!other.home.Contains(other.transform.position) || GasZone.IsDoomed(other.home.Door)) continue;

                float distance = (other.home.Door - transform.position).magnitude;
                if (distance >= nearestDistance) continue;
                nearest = other.home;
                nearestDistance = distance;
            }

            if (nearest == null || !route.CanSlipInto(nearest) || !route.FindRoom(nearest, out spot)) return false;
            home = nearest;
            place = spot;
            return true;
        }
    }
}
