using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>人間1人の逃げ道を選ぶ。行き止まりを避け、物陰や、武器を持った仲間のいる方へ逃げる。</summary>
    public class EscapeRoute
    {
        private const int Directions = 16;
        // ゾンビの追う速さ (m/秒)。先回りされるかどうかを見積もるのに使う
        private const float ZombieSpeed = 2.6f;
        // ゾンビから見える距離 (m)
        private const float ZombieSight = 9f;
        // これより遠いゾンビは気にしない (m)
        private const float ZombieDistance = 20f;
        // 走り終えた先で、さらに走れる距離を、ここまで調べる (m)
        private const float RoomAhead = 5f;
        // 回り道をして出て行く先を、ここまで探す (m)
        private const float DetourDistance = 14f;
        // 武器を持った仲間が、これより近くにいれば守ってもらえる (m)
        private const float GuardDistance = 4f;

        // 逃げる先のよさ。ゾンビからの距離 (m) に足す
        private const float CoverBonus = 2.5f;
        private const float GuardBonus = 2.5f;
        private const float StraightBonus = 1f;
        private const float HouseExitBonus = 3f;
        // 同じ部屋の隅に固まると、みんな追いつめられる。ほかの人間がいる所は、これだけ悪いとみなす
        private const float CrowdPenalty = 5f;
        // ガスの中へは、ほかに行く所がないときだけ逃げ込む
        private const float GasPenalty = 12f;
        // 遠回りになる分を、1mにつきこれだけ悪いとみなす。今いる所が十分によければ動かない
        private const float RunPenalty = 0.35f;

        private const float EyeHeight = 1.5f;
        private const float ChestHeight = 1.1f;

        private readonly Health self;
        private readonly float speed;
        private readonly float reach;
        private readonly NavMeshPath path = new NavMeshPath();
        private readonly Vector3[] corners = new Vector3[32];
        private readonly List<Health> zombies = new List<Health>();

        /// <summary>speedは走る速さ (m/秒)。reachは、ゾンビの手が届く距離 (m)。</summary>
        public EscapeRoute(Health self, float speed, float reach)
        {
            this.self = self;
            this.speed = speed;
            this.reach = reach;
        }

        /// <summary>
        /// まわりの方向をひと通り調べ、まっすぐ走って着ける所のうち、いちばんよい所を選ぶ。
        /// 今より遠くなる所がなければ、追いつめられているのでfalse。
        /// </summary>
        public bool FindOpenSpot(Health threat, float distance, Vector3 velocity, out Vector3 best)
        {
            FindZombies();
            Vector3 position = self.transform.position;
            Vector3 away = -self.OffsetTo(threat).normalized;
            Shelter here = Shelter.At(position);
            float now = NearestZombieTo(position, position, distance) + 0.5f;
            float bestScore = float.NegativeInfinity;
            best = position;

            for (int i = 0; i < Directions; i++)
            {
                Vector3 direction = Quaternion.Euler(0f, i * 360f / Directions, 0f) * away;
                Vector3 spot = RunTo(position, direction, distance);
                float nearest = NearestZombieTo(position, spot, distance);
                if (nearest <= now) continue;

                // 追われたまま戸口へ飛び込むと、出られなくなる
                Shelter house = Shelter.At(spot);
                if (house != null && house != here) continue;

                float score = nearest + LongestRunFrom(spot, direction) * 0.5f;
                if (IsCovered(threat, spot)) score += CoverBonus;
                if (HasGuard(spot)) score += GuardBonus;
                if (GasZone.IsGas(spot, 1f)) score -= GasPenalty;
                // ほとんど同じよさの所の間で迷って、行ったり来たりしないようにする
                score += StraightBonus * Vector3.Dot(direction, velocity.normalized);
                if (score <= bestScore) continue;
                best = spot;
                bestScore = score;
            }

            return !float.IsNegativeInfinity(bestScore);
        }

        /// <summary>
        /// 家の中で、ゾンビからいちばん遠く、先回りされずに着ける場所を選ぶ。もう押し入られていれば、外へ出る道も調べる。
        /// どこへも行けなければfalse。
        /// </summary>
        public bool FindRoom(Shelter home, out Vector3 best)
        {
            FindZombies();
            best = self.transform.position;
            bool isInside = home.Contains(best);
            bool isBroken = false;
            for (int i = 0; i < zombies.Count; i++) isBroken |= home.Contains(zombies[i].transform.position);
            if (isBroken && !isInside) return false;

            float bestScore = float.NegativeInfinity;
            if (isBroken) Consider(home.Porch, HouseExitBonus, ref best, ref bestScore);
            for (int i = 0; i < home.PostCount; i++) Consider(home.Post(i), 0f, ref best, ref bestScore);
            return !float.IsNegativeInfinity(bestScore);
        }

        /// <summary>
        /// 家に着くころには、どのゾンビも入口から遠く、中へ入る所を見られずにすむか。
        /// 追われたまま逃げ込むと、出口が1つしかない家の中で、みんな追いつめられる。
        /// </summary>
        public bool CanSlipInto(Shelter home)
        {
            FindZombies();
            float time = Shelter.WalkDistance(self.transform.position, home.Door) / speed;
            for (int i = 0; i < zombies.Count; i++)
            {
                float distance = Shelter.WalkDistance(zombies[i].transform.position, home.Door);
                if (distance - ZombieSpeed * time < ZombieSight) return false;
            }

            return true;
        }

        /// <summary>まっすぐ走れる所がどこにもないときに、曲がりくねった道をたどって、近くの歩道や庭へ出る。</summary>
        public bool FindWayOut(out Vector3 best)
        {
            best = self.transform.position;
            if (WalkPlaces.Current == null) return false;

            FindZombies();
            float bestScore = float.NegativeInfinity;
            Vector3 position = best;
            IReadOnlyList<Vector3> places = WalkPlaces.Current.All;
            for (int i = 0; i < places.Count; i++)
            {
                if ((places[i] - position).magnitude < DetourDistance) Consider(places[i], 0f, ref best, ref bestScore);
            }

            return !float.IsNegativeInfinity(bestScore);
        }

        private void Consider(Vector3 spot, float bonus, ref Vector3 best, ref float bestScore)
        {
            float nearest = ZombieDistance;
            for (int i = 0; i < zombies.Count; i++)
                nearest = Mathf.Min(nearest, Shelter.WalkDistance(zombies[i].transform.position, spot));

            float score = nearest + bonus;
            if (Human.IsTaken(spot, self)) score -= CrowdPenalty;
            if (GasZone.IsGas(spot, 1f)) score -= GasPenalty;
            if (score <= bestScore || !CanRunTo(spot, out float run)) return;
            score -= run * RunPenalty;
            if (score <= bestScore) return;
            best = spot;
            bestScore = score;
        }

        // 道に沿って走り、途中でゾンビに先回りされずに着けるか
        private bool CanRunTo(Vector3 spot, out float run)
        {
            run = 0f;
            if (!NavMesh.CalculatePath(self.transform.position, spot, NavMesh.AllAreas, path)
                || path.status != NavMeshPathStatus.PathComplete) return false;

            int count = path.GetCornersNonAlloc(corners);
            for (int i = 1; i < count; i++)
            {
                Vector3 leg = corners[i] - corners[i - 1];
                int steps = Mathf.CeilToInt(leg.magnitude);
                for (int step = 1; step <= steps; step++)
                {
                    float part = (float)step / steps;
                    if (IsCutOff(corners[i - 1] + leg * part, run + leg.magnitude * part)) return false;
                }

                run += leg.magnitude;
            }

            return true;
        }

        // runだけ走ってpointに着くころには、ゾンビの手が届くか
        private bool IsCutOff(Vector3 point, float run)
        {
            float time = run / speed;
            for (int i = 0; i < zombies.Count; i++)
            {
                // もうすぐそばにいるゾンビからも、離れる向きになら逃げ出せる
                float room = Mathf.Min(reach, self.DistanceTo(zombies[i]) * 0.7f);
                if (Shelter.WalkDistance(zombies[i].transform.position, point) - room < ZombieSpeed * time) return true;
            }

            return false;
        }

        private void FindZombies()
        {
            zombies.Clear();
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other.Team == Team.Zombie && !other.IsDead && self.DistanceTo(other) < ZombieDistance) zombies.Add(other);
            }
        }

        private static Vector3 RunTo(Vector3 start, Vector3 direction, float distance)
        {
            Vector3 end = start + direction * distance;
            return NavMesh.Raycast(start, end, out NavMeshHit hit, NavMesh.AllAreas) ? hit.position : end;
        }

        // 着いた先から、引き返さずに走れる距離。行き止まりなら短い
        private static float LongestRunFrom(Vector3 spot, Vector3 direction)
        {
            float longest = 0f;
            for (int turn = -60; turn <= 60; turn += 60)
            {
                Vector3 end = RunTo(spot, Quaternion.Euler(0f, turn, 0f) * direction, RoomAhead);
                longest = Mathf.Max(longest, (end - spot).magnitude);
            }

            return longest;
        }

        // startからendまで走ったときの、近くのゾンビとの距離。途中でぶつかりそうなら0
        private float NearestZombieTo(Vector3 start, Vector3 end, float distance)
        {
            float nearest = distance * 3f;
            Vector3 run = end - start;
            run.y = 0f;
            for (int i = 0; i < zombies.Count; i++)
            {
                Vector3 toZombie = self.OffsetTo(zombies[i]);
                // 走り出しの向きにいるゾンビだけを、途中の邪魔とみなす。後ろのゾンビからは離れていく
                float along = run.sqrMagnitude > 0.01f ? Vector3.Dot(toZombie, run) / run.sqrMagnitude : 0f;
                if (along > 0f && (toZombie - run * Mathf.Clamp01(along)).magnitude < reach) return 0f;

                nearest = Mathf.Min(nearest, (toZombie - run).magnitude);
            }

            return nearest;
        }

        private static bool IsCovered(Health threat, Vector3 spot)
        {
            return Physics.Linecast(threat.transform.position + Vector3.up * EyeHeight, spot + Vector3.up * ChestHeight);
        }

        private bool HasGuard(Vector3 spot)
        {
            for (int i = 0; i < Human.All.Count; i++)
            {
                Human other = Human.All[i];
                if (other.IsGuard && other.transform != self.transform
                    && (other.transform.position - spot).magnitude < GuardDistance) return true;
            }

            return false;
        }
    }
}
