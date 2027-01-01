using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 飛んでいる物1つ。少し落ちながら飛び、最初にぶつかった者か物で止まる。
    /// 投げた者には当たらない。描くのは、投げた者のスキルがする。
    /// </summary>
    public class Projectile
    {
        private const float HeadHeight = 1.8f;
        // 通り道から、体のまん中がこれより離れていれば当たらない (m)
        private const float HitRadius = 0.42f;

        private readonly Health owner;
        private readonly float gravity;
        private readonly float size;

        public Projectile(Health owner, float gravity, float size)
        {
            this.owner = owner;
            this.gravity = gravity;
            this.size = size;
        }

        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }

        /// <summary>まだ何にもぶつかっていない間はtrue。</summary>
        public bool IsFlying { get; private set; }

        /// <summary>ぶつかった相手。壁や地面にぶつかったときはnull。</summary>
        public Health Victim { get; private set; }

        /// <summary>
        /// handの所から投げる。その場でもう何かにぶつかったらfalse。
        /// 手が壁の向こうに出ていても、壁を抜けないように、体のまん中から飛ばし始める。
        /// </summary>
        public bool Launch(Vector3 hand, Vector3 velocity)
        {
            Vector3 body = owner.transform.position;
            Position = new Vector3(body.x, hand.y, body.z);
            Velocity = velocity;
            IsFlying = true;
            return MoveTo(hand);
        }

        /// <summary>1コマ分進める。何かにぶつかったらfalse。</summary>
        public bool Fly()
        {
            Velocity += Vector3.down * (gravity * Time.deltaTime);
            return MoveTo(Position + Velocity * Time.deltaTime);
        }

        private bool MoveTo(Vector3 next)
        {
            Vector3 end = next;
            bool stopped = Physics.Linecast(Position, next, out RaycastHit hit);
            if (stopped) end = hit.point;

            Victim = FindVictim(ref end);
            float ground = owner.transform.position.y + size * 0.5f;
            if (Victim == null && end.y <= ground)
            {
                end.y = ground;
                stopped = true;
            }

            Position = end;
            IsFlying = Victim == null && !stopped;
            return IsFlying;
        }

        // 今の所からendまでの間にいる、いちばん手前の相手。見つけたら、endをその手前までちぢめる
        private Health FindVictim(ref Vector3 end)
        {
            Health nearest = null;
            Vector3 path = end - Position;
            float height = path.y;
            path.y = 0f;
            float length = path.magnitude;
            float nearestAlong = length;
            Vector3 direction = length > 0f ? path / length : owner.transform.forward;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == owner || other.IsDead) continue;

                Vector3 offset = other.transform.position - Position;
                float feet = offset.y;
                offset.y = 0f;
                // 体のまわりの円に入る所を調べる
                float along = Vector3.Dot(offset, direction);
                float side = (offset - direction * along).magnitude;
                if (side > HitRadius) continue;
                float enter = along - Mathf.Sqrt(HitRadius * HitRadius - side * side);
                if (along <= 0f || enter > nearestAlong) continue;
                enter = Mathf.Max(enter, 0f);
                float y = length > 0f ? height * enter / length : 0f;
                if (y < feet || y > feet + HeadHeight) continue;
                nearest = other;
                nearestAlong = enter;
            }

            if (nearest != null && length > 0f) end = Vector3.Lerp(Position, end, nearestAlong / length);
            return nearest;
        }
    }
}
