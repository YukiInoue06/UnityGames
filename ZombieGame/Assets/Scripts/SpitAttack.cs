using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 離れた相手に、緑の弾を吐きかける攻撃。のけぞって力をため、頭を突き出して吐く。
    /// 弾は少し落ちながら飛び、最初にぶつかった者に当たる。壁や物の陰に入るか、横へ動けばよけられる。
    /// いつ始めるかは、持ち主が決める。飛んでいる弾は、持ち主が倒れても最後まで飛ぶ。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack))]
    public class SpitAttack : MonoBehaviour
    {
        private const float ChestHeight = 1.1f;
        private const float HeadHeight = 1.8f;
        // 弾の通り道から、体のまん中がこれより離れていれば当たらない (m)
        private const float HitRadius = 0.42f;
        private const float BallSize = 0.17f;
        private const float Gravity = 5f;
        // 口は、頭の骨の付け根から少し上の、前にある (m)
        private static readonly Vector3 MouthOffset = new Vector3(0f, 0.07f, 0.17f);

        [Tooltip("この距離 (m) までの相手をねらう")]
        [SerializeField] private float range = 8f;
        [Tooltip("のけぞってから、吐くまでの時間 (秒)。長いほど、相手はよけやすい")]
        [SerializeField] private float windup = 0.25f;
        [Tooltip("吐いてから、次に動けるようになるまでの時間 (秒)")]
        [SerializeField] private float recovery = 0.3f;
        [Tooltip("弾の速さ (m/秒)")]
        [SerializeField] private float speed = 11f;
        [Tooltip("相手の動きを読んで、どれだけ先をねらうか。0なら今いる所、1なら弾が届くときにいる所")]
        [SerializeField, Range(0f, 1f)] private float lead;
        [Tooltip("殴る攻撃の何倍の力で当たるか")]
        [SerializeField] private float power = 0.75f;
        [Tooltip("吐いてから、次に吐けるようになるまでの時間 (秒)")]
        [SerializeField] private float cooldown = 5f;

        [Header("見た目")]
        [SerializeField] private Transform head;
        [SerializeField] private GlowEffect effect;

        private Health self;
        private MeleeAttack attack;
        private bool released;
        private Vector3 firstTargetPosition; // 吐き始めたときに、相手がいた所。相手の速さを知るのに使う
        private Vector3 ball;
        private Vector3 ballVelocity;

        private float Elapsed => Time.time - StartTime;

        public float Range => range;

        /// <summary>最後に吐き始めた時刻。まだ始めていなければマイナスの無限大。</summary>
        public float StartTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に弾が口から出た時刻。まだ出していなければマイナスの無限大。</summary>
        public float ShotTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に弾が何かにぶつかった時刻。まだぶつかっていなければマイナスの無限大。</summary>
        public float LandTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に弾がぶつかった所。</summary>
        public Vector3 LandPoint { get; private set; }

        /// <summary>最後に弾が当たった相手。壁や地面に当たったときはnull。</summary>
        public Health Victim { get; private set; }

        /// <summary>弾が飛んでいる間はtrue。</summary>
        public bool IsFlying { get; private set; }

        /// <summary>のけぞってから、動けるようになるまでの間はtrue。</summary>
        public bool IsActive => Elapsed < windup + recovery;

        public bool IsReady => Elapsed >= cooldown;

        /// <summary>次に吐けるようになるまで、あと何秒か。</summary>
        public float Wait => Mathf.Max(cooldown - Elapsed, 0f);

        /// <summary>次に吐けるようになるまでの、たまり具合。1なら吐ける。</summary>
        public float Charge => Mathf.Clamp01(Elapsed / cooldown);

        /// <summary>ねらっている相手。いなければnull。</summary>
        public Health Target { get; private set; }

        /// <summary>吐く向き。</summary>
        public Vector3 Direction { get; private set; }

        /// <summary>動きの進み具合。0で始まり、0.5で吐き、1で終わる。</summary>
        public float Progress => Elapsed < windup
            ? 0.5f * Elapsed / windup
            : 0.5f + 0.5f * Mathf.Clamp01((Elapsed - windup) / recovery);

        private bool HasTarget => Target != null && !Target.IsDead;
        private Vector3 Mouth => head.TransformPoint(MouthOffset);

        private void Awake()
        {
            self = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
        }

        /// <summary>ほかの者の攻撃と、同じ速さと届く距離にする。</summary>
        public void LearnFrom(SpitAttack other)
        {
            range = other.range;
            windup = other.windup;
            recovery = other.recovery;
            speed = other.speed;
            lead = other.lead;
            power = other.power;
            cooldown = other.cooldown;
        }

        /// <summary>吐き始める。targetがnullなら、directionの方へ吐く。</summary>
        public void Begin(Health target, Vector3 direction)
        {
            Target = target;
            Direction = direction.normalized;
            StartTime = Time.time;
            released = false;
            if (target != null) firstTargetPosition = target.transform.position;
        }

        /// <summary>IsActiveの間は毎フレーム呼ぶ。</summary>
        public void Tick()
        {
            if (released) return;
            if (HasTarget && self.OffsetTo(Target) != Vector3.zero) Direction = self.OffsetTo(Target).normalized;
            if (Elapsed >= windup) Release();
            // 隠れている者の居場所が、光で分からないようにする
            else if (!self.IsHidden) effect.Gather(head, MouthOffset, Elapsed / windup);
        }

        private void Release()
        {
            released = true;
            ShotTime = Time.time;
            IsFlying = true;
            // 山なりに飛んで、ちょうど相手の胸の高さに届くようにする
            Vector3 mouth = Mouth;
            Vector3 offset = AimPoint(mouth) - mouth;
            float height = offset.y;
            offset.y = 0f;
            float time = Mathf.Max(offset.magnitude, 1f) / speed;
            ballVelocity = offset.normalized * speed + Vector3.up * (height / time + 0.5f * Gravity * time);

            // 口が壁の向こうに出ていても、弾が壁を抜けないように、体のまん中から飛ばし始める
            ball = new Vector3(transform.position.x, mouth.y, transform.position.z);
            Fly(mouth);
        }

        private Vector3 AimPoint(Vector3 mouth)
        {
            Vector3 chest = Vector3.up * ChestHeight;
            if (!HasTarget) return transform.position + Direction * range + chest;

            Vector3 position = Target.transform.position;
            Vector3 velocity = Elapsed > 0f ? (position - firstTargetPosition) / Elapsed : Vector3.zero;
            // 相手が遠ざかると、弾が届くまでの時間ものびる。何度かくり返すと、ちょうど出会う所に落ち着く
            Vector3 meeting = position;
            for (int i = 0; i < 4; i++)
                meeting = position + velocity * (lead * (meeting - mouth).magnitude / speed);
            return meeting + chest;
        }

        // 弾が飛び終わるまでの間は、吐き終えていても、持ち主が倒れていても続ける
        private void Update()
        {
            if (!IsFlying || ShotTime == Time.time) return;

            ballVelocity += Vector3.down * (Gravity * Time.deltaTime);
            Fly(ball + ballVelocity * Time.deltaTime);
        }

        // nextまで進める。途中でだれかや物にぶつかったら、そこではじける
        private void Fly(Vector3 next)
        {
            Vector3 end = next;
            bool stopped = Physics.Linecast(ball, next, out RaycastHit hit);
            if (stopped) end = hit.point;

            Health victim = FindVictim(ref end);
            float ground = transform.position.y + BallSize * 0.5f;
            if (victim == null && end.y <= ground)
            {
                end.y = ground;
                stopped = true;
            }

            ball = end;
            if (victim != null || stopped) Land(victim);
            else if (PlayerSight.CanSee(ball)) effect.Fly(ball, ballVelocity, BallSize);
        }

        // ballからendまでの間にいる、いちばん手前の相手。見つけたら、endをその手前までちぢめる
        private Health FindVictim(ref Vector3 end)
        {
            Health nearest = null;
            Vector3 path = end - ball;
            float height = path.y;
            path.y = 0f;
            float length = path.magnitude;
            float nearestAlong = length;
            Vector3 direction = length > 0f ? path / length : Direction;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == self || other.IsDead) continue;

                Vector3 offset = other.transform.position - ball;
                float feet = offset.y;
                offset.y = 0f;
                // 弾が、体のまわりの円に入る所を調べる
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

            if (nearest != null && length > 0f) end = Vector3.Lerp(ball, end, nearestAlong / length);
            return nearest;
        }

        private void Land(Health victim)
        {
            IsFlying = false;
            LandTime = Time.time;
            LandPoint = ball;
            Victim = victim;
            if (victim != null) victim.TakeDamage(Mathf.Max(Mathf.RoundToInt(attack.Damage * power), 1), self);
            if (PlayerSight.CanSee(ball)) effect.Splash(ball, ballVelocity);
        }
    }
}
