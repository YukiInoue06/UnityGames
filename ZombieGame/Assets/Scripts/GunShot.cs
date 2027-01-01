using UnityEngine;

namespace ZombieGame
{
    /// <summary>銃の弾がまっすぐ飛んで、どこまで届き、だれに当たるかを調べる。弾は、壁も物も通り抜けない。</summary>
    public static class GunShot
    {
        private const float EyeHeight = 1.5f;
        private const float ChestHeight = 1.1f;
        // 弾の通り道から、体のまん中がこれより離れていれば当たらない (m)
        private const float HitRadius = 0.4f;

        /// <summary>壁や物にぶつからずに、弾が飛べる距離。長くてもdistanceまで。</summary>
        public static float FreeDistance(Health shooter, Vector3 direction, float distance)
        {
            Vector3 start = shooter.transform.position + Vector3.up * EyeHeight;
            return Physics.Raycast(start, direction, out RaycastHit hit, distance) ? hit.distance : distance;
        }

        /// <summary>otherとの間に、弾を止める壁や物がなければtrue。</summary>
        public static bool IsClear(Health shooter, Health other)
        {
            Vector3 offset = shooter.OffsetTo(other);
            return FreeDistance(shooter, offset.normalized, offset.magnitude) >= offset.magnitude && !Physics.Linecast(
                shooter.transform.position + Vector3.up * EyeHeight, other.transform.position + Vector3.up * ChestHeight);
        }

        /// <summary>弾の通り道の、distanceより手前にいる、いちばん近い相手。sparesTeamなら、仲間には当てない。</summary>
        public static Health FindVictim(Health shooter, Vector3 direction, float distance, bool sparesTeam)
        {
            Health nearest = null;
            float nearestDistance = distance;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == shooter || other.IsDead || (sparesTeam && other.Team == shooter.Team)) continue;

                Vector3 offset = shooter.OffsetTo(other);
                float along = Vector3.Dot(offset, direction);
                if (along <= 0f || along > nearestDistance || (offset - direction * along).magnitude > HitRadius) continue;
                if (!IsClear(shooter, other)) continue;
                nearest = other;
                nearestDistance = along;
            }

            return nearest;
        }

        /// <summary>銃口から引く線の、終わりの点。壁に張り付いていて、銃口が壁より先にあるときは、線を後ろへ引かない。</summary>
        public static Vector3 EndOf(Health shooter, Vector3 muzzle, Vector3 direction, float distance)
        {
            Vector3 body = shooter.transform.position;
            Vector3 end = body + direction * Mathf.Max(distance, Vector3.Dot(muzzle - body, direction));
            end.y = muzzle.y;
            return end;
        }
    }
}
