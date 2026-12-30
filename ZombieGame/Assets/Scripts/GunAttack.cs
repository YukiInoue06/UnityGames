using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 銃で離れた相手を撃つ攻撃。構えてねらい、撃ち、次の弾を込める。
    /// 撃つ少し前に向きを決めてしまうので、その間に横へ動けばよけられる。構えている間に殴られると、撃てない。
    /// </summary>
    [RequireComponent(typeof(Health))]
    public class GunAttack : MonoBehaviour
    {
        private const float EyeHeight = 1.5f;
        private const float ChestHeight = 1.1f;
        // 構え始めてから、銃を肩に当て終わるまでの割合。ねらいの線は、その後に出す
        private const float RaisedAt = 0.4f;
        // 弾の通り道から、体のまん中がこれより離れていれば当たらない (m)
        private const float HitRadius = 0.4f;

        [Tooltip("この距離 (m) までの相手をねらう")]
        [SerializeField] private float range = 9f;
        [Tooltip("ねらった距離を外れても、弾が飛び続ける距離 (m)")]
        [SerializeField] private float reach = 14f;
        [Tooltip("構えてから撃つまでの時間 (秒)")]
        [SerializeField] private float aimTime = 1.1f;
        [Tooltip("撃つ何秒前に、撃つ向きを決めてしまうか。長いほどよけやすい")]
        [SerializeField] private float lockTime = 0.3f;
        [Tooltip("撃ってから、次に動けるようになるまでの時間 (秒)")]
        [SerializeField] private float reloadTime = 0.8f;
        [Tooltip("構え始めてから、次に構えられるようになるまでの時間 (秒)")]
        [SerializeField] private float interval = 3f;
        [SerializeField] private int damage = 25;

        [Header("見た目")]
        [SerializeField] private Transform muzzle;
        [SerializeField] private GlowEffect effect;

        private Health self;
        private bool fired;
        private bool interrupted;

        private float Elapsed => Time.time - StartTime;

        public float Range => range;

        /// <summary>最後に構え始めた時刻。まだ構えていなければマイナスの無限大。</summary>
        public float StartTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に撃った時刻。まだ撃っていなければマイナスの無限大。</summary>
        public float ShotTime { get; private set; } = float.NegativeInfinity;

        /// <summary>構えてから、撃って次の弾を込め終わるまでの間はtrue。</summary>
        public bool IsActive => !interrupted && Elapsed < aimTime + reloadTime;

        public bool IsReady => Elapsed >= interval;

        /// <summary>ねらっている相手。</summary>
        public Health Target { get; private set; }

        /// <summary>銃を向けている向き。</summary>
        public Vector3 Direction { get; private set; }

        /// <summary>動きの進み具合。0で構え始め、0.5で撃ち、1で終わる。</summary>
        public float Progress => Elapsed < aimTime
            ? 0.5f * Elapsed / aimTime
            : 0.5f + 0.5f * Mathf.Clamp01((Elapsed - aimTime) / reloadTime);

        private void Awake()
        {
            self = GetComponent<Health>();
        }

        public void Begin(Health other)
        {
            Target = other;
            StartTime = Time.time;
            fired = interrupted = false;
            Direction = self.OffsetTo(Target).normalized;
        }

        /// <summary>IsActiveの間は毎フレーム呼ぶ。</summary>
        public void Tick()
        {
            if (fired) return;
            if (self.LastHitTime >= StartTime)
            {
                interrupted = true;
                return;
            }

            float wait = aimTime - Elapsed;
            bool locked = wait <= lockTime;
            if (!locked && !Target.IsDead) Direction = self.OffsetTo(Target).normalized;
            if (wait <= 0f) Fire();
            else if (Elapsed > aimTime * RaisedAt && !self.IsHidden)
                effect.Aim(muzzle.position, EndOfShot(FreeDistance()), locked);
        }

        private void Fire()
        {
            fired = true;
            ShotTime = Time.time;
            Health victim = FindVictim();
            float distance = victim != null ? self.DistanceTo(victim) : FreeDistance();
            if (victim != null) victim.TakeDamage(damage, self);
            // 隠れている者の居場所が、線や火花で分からないようにする
            if (!self.IsHidden) effect.Shoot(muzzle.position, EndOfShot(distance));
        }

        private Vector3 EndOfShot(float distance)
        {
            Vector3 end = transform.position + Direction * distance;
            end.y = muzzle.position.y;
            return end;
        }

        // 壁や物にぶつからずに、弾が飛べる距離
        private float FreeDistance()
        {
            Vector3 start = transform.position + Vector3.up * EyeHeight;
            return Physics.Raycast(start, Direction, out RaycastHit hit, reach) ? hit.distance : reach;
        }

        // 弾の通り道にいる、いちばん手前の敵。仲間には当てない
        private Health FindVictim()
        {
            Health nearest = null;
            float nearestDistance = reach;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other.Team == self.Team || other.IsDead) continue;

                Vector3 offset = self.OffsetTo(other);
                float along = Vector3.Dot(offset, Direction);
                if (along <= 0f || along > nearestDistance || (offset - Direction * along).magnitude > HitRadius) continue;
                if (Physics.Linecast(
                    transform.position + Vector3.up * EyeHeight,
                    other.transform.position + Vector3.up * ChestHeight)) continue;
                nearest = other;
                nearestDistance = along;
            }

            return nearest;
        }
    }
}
