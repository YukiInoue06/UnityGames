using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>
    /// 人間。普段は歩き回り、ゾンビを見つけると走って逃げる。
    /// 手の届く所まで来られると殴り返す。逃げ場がないときは、向き直って待ちかまえる。
    /// バットを持った強い人間は逃げずに向かってきて、体力が減ってから逃げ出す。
    /// 銃を持った人間は離れた所から撃ち、近づかれると逃げる。
    /// </summary>
    public class Human : Npc
    {
        private const int EscapeDirections = 12;
        // 銃を持った人間が逃げ始めたら、止まるまでに余分に離れる距離 (m)
        private const float ExtraDistance = 2f;

        [Header("戦う")]
        [Tooltip("体力の割合がこれより多い間は、逃げずに戦う。1なら最初から逃げる")]
        [SerializeField, Range(0f, 1f)] private float fleeBelow = 1f;
        [Tooltip("ゾンビに歩み寄る速さ (m/秒)")]
        [SerializeField] private float fightSpeed = 1.6f;
        [Tooltip("銃を持っているときに、ゾンビにこれより近づかれたら逃げる距離 (m)")]
        [SerializeField] private float keepDistance = 4.5f;
        [Tooltip("これより近いゾンビには、銃を構えずに逃げる (m)")]
        [SerializeField] private float tooCloseToShoot = 2f;

        [Header("逃げる")]
        [Tooltip("プレイヤーの走り(5)より遅く、ゾンビの追う速さ(2.6)より速くしておく")]
        [SerializeField] private float fleeSpeed = 3.6f;
        [Tooltip("一度に走る距離 (m)")]
        [SerializeField] private float fleeDistance = 7f;
        [Tooltip("逃げる先を選び直す間隔 (秒)")]
        [SerializeField] private float fleeInterval = 0.4f;
        [Tooltip("ゾンビが見えなくなってから、落ち着くまでの時間 (秒)")]
        [SerializeField] private float calmTime = 3f;

        [Header("反撃")]
        [Tooltip("殴ってから、次に殴れるようになるまでの時間 (秒)")]
        [SerializeField] private float attackInterval = 2f;

        private Health threat;
        private float lastThreatTime;
        private float nextFleeTime;
        private float nextAttackTime;
        private bool isRetreating;

        protected override bool IsEnemy(Health other) => other.Team == Team.Zombie;

        protected override Health Think()
        {
            Health seen = FindNearestEnemy(threat != null);
            if (seen != null)
            {
                threat = seen;
                lastThreatTime = Time.time;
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

            if (threat != null && (threat.IsDead || Time.time - lastThreatTime > calmTime))
            {
                threat = null;
                Rest(1f);
            }

            if (threat == null) Wander();
            else if (IsBrave()) Fight();
            else Flee();
            return threat;
        }

        // 銃を持っていれば、近づかれたときだけ逃げる
        private bool IsBrave()
        {
            if (Gun == null) return Self.Ratio > fleeBelow;
            isRetreating = Self.DistanceTo(threat) < keepDistance + (isRetreating ? ExtraDistance : 0f);
            return !isRetreating;
        }

        private bool CanShootAt(Health other)
        {
            if (Gun == null || !Gun.IsReady) return false;
            float distance = Self.DistanceTo(other);
            return distance <= Gun.Range && distance >= tooCloseToShoot;
        }

        // 手の届く所まで歩み寄り、次に殴れるようになるまで身構えて待つ。銃があれば、歩み寄らない
        private void Fight()
        {
            nextFleeTime = 0f; // 弱気になったら、すぐに逃げ出せるようにする
            if (Gun == null && Self.DistanceTo(threat) > Attack.Range * 0.9f)
            {
                MoveTo(threat.transform.position, fightSpeed);
                return;
            }

            Stop();
            Face(threat);
        }

        private void Flee()
        {
            if (Time.time >= nextFleeTime || HasArrived())
            {
                nextFleeTime = Time.time + fleeInterval;
                if (FindEscape(out Vector3 spot)) MoveTo(spot, fleeSpeed);
                else Stop();
            }

            if (!Agent.pathPending && !Agent.hasPath) Face(threat);
        }

        // まわりの方向をひと通り調べ、まっすぐ走って着ける所のうち、ゾンビからいちばん遠くなる所を選ぶ
        private bool FindEscape(out Vector3 best)
        {
            Vector3 position = transform.position;
            Vector3 away = -Self.OffsetTo(threat).normalized;
            bool found = false;
            best = position;
            // 今より遠くなる所がなければ、追いつめられている
            float bestDistance = NearestZombieTo(position, position) + 0.5f;

            for (int i = 0; i < EscapeDirections; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 360f / EscapeDirections, 0f) * away;
                Vector3 spot = position + direction * fleeDistance;
                if (NavMesh.Raycast(position, spot, out NavMeshHit hit, NavMesh.AllAreas)) spot = hit.position;

                float distance = NearestZombieTo(position, spot);
                if (distance <= bestDistance) continue;
                best = spot;
                bestDistance = distance;
                found = true;
            }

            return found;
        }

        // startからendまで走ったときの、近くのゾンビとの距離。途中でぶつかりそうなら0
        private float NearestZombieTo(Vector3 start, Vector3 end)
        {
            float nearest = fleeDistance * 3f;
            Vector3 path = end - start;
            path.y = 0f;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other.Team != Team.Zombie || other.IsDead) continue;

                Vector3 toZombie = Self.OffsetTo(other);
                // 走り出しの向きにいるゾンビだけを、途中の邪魔とみなす。後ろのゾンビからは離れていく
                float along = path.sqrMagnitude > 0.01f ? Vector3.Dot(toZombie, path) / path.sqrMagnitude : 0f;
                if (along > 0f && (toZombie - path * Mathf.Clamp01(along)).magnitude < Attack.Range) return 0f;

                nearest = Mathf.Min(nearest, (toZombie - path).magnitude);
            }

            return nearest;
        }
    }
}
