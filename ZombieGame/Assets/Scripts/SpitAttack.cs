using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 離れた相手に、緑の弾を吐きかけるスキル。のけぞって力をため、頭を突き出して吐く。
    /// 弾は少し落ちながら飛び、最初にぶつかった者に当たる。壁や物の陰に入るか、横へ動けばよけられる。
    /// 飛んでいる弾は、持ち主が倒れても最後まで飛ぶ。
    /// </summary>
    public class SpitAttack : Skill
    {
        private const float ChestHeight = 1.1f;
        private const float BallSize = 0.17f;
        private const float Gravity = 5f;
        // 口は、頭の骨の付け根から少し上の、前にある (m)
        private static readonly Vector3 MouthOffset = new Vector3(0f, 0.07f, 0.17f);

        [Header("緑の弾")]
        [Tooltip("弾の速さ (m/秒)")]
        [SerializeField] private float speed = 11f;
        [Tooltip("相手の動きを読んで、どれだけ先をねらうか。0なら今いる所、1なら弾が届くときにいる所")]
        [SerializeField, Range(0f, 1f)] private float lead;
        [SerializeField] private Transform head;

        private Projectile ball;
        private bool released;
        private Vector3 firstTargetPosition; // 吐き始めたときに、相手がいた所。相手の速さを知るのに使う

        public override SkillKind Kind => SkillKind.Spit;

        /// <summary>最後に弾が、だれにも当たらずに、壁や地面ではじけた時刻。まだなければマイナスの無限大。</summary>
        public float MissTime { get; private set; } = float.NegativeInfinity;

        /// <summary>最後に弾が、だれにも当たらずにはじけた所。</summary>
        public Vector3 MissPoint { get; private set; }

        private Vector3 Mouth => head.TransformPoint(MouthOffset);

        public override void LearnFrom(Skill other)
        {
            base.LearnFrom(other);
            SpitAttack spit = (SpitAttack)other;
            speed = spit.speed;
            lead = spit.lead;
        }

        public override void Begin(Health target, Vector3 direction)
        {
            base.Begin(target, direction);
            released = false;
            if (target != null) firstTargetPosition = target.transform.position;
        }

        public override void Tick()
        {
            if (released) return;
            AimAtTarget();
            if (Elapsed >= Windup) Release();
            // 隠れている者の居場所が、光で分からないようにする
            else if (!Self.IsHidden) Effect.Gather(head, MouthOffset, Elapsed / Windup);
        }

        private void Release()
        {
            released = true;
            ReleaseTime = Time.time;
            // 山なりに飛んで、ちょうど相手の胸の高さに届くようにする
            Vector3 mouth = Mouth;
            Vector3 offset = AimPoint(mouth) - mouth;
            float height = offset.y;
            offset.y = 0f;
            float time = Mathf.Max(offset.magnitude, 1f) / speed;
            ball ??= new Projectile(Self, Gravity, BallSize);
            Show(ball.Launch(mouth, offset.normalized * speed + Vector3.up * (height / time + 0.5f * Gravity * time)));
        }

        private Vector3 AimPoint(Vector3 mouth)
        {
            Vector3 chest = Vector3.up * ChestHeight;
            if (!HasTarget) return transform.position + Direction * Range + chest;

            Vector3 position = Target.transform.position;
            Vector3 velocity = Elapsed > 0f ? (position - firstTargetPosition) / Elapsed : Vector3.zero;
            // 相手が遠ざかると、弾が届くまでの時間ものびる。何度かくり返すと、ちょうど出会う所に落ち着く
            Vector3 meeting = position;
            for (int i = 0; i < 4; i++)
                meeting = position + velocity * (lead * (meeting - mouth).magnitude / speed);
            return meeting + chest;
        }

        // 弾が飛び終わるまでの間は、吐き終えていても、持ち主が倒れていても続ける
        protected override void Update()
        {
            base.Update();
            if (ball != null && ball.IsFlying && ReleaseTime != Time.time) Show(ball.Fly());
        }

        private void Show(bool flying)
        {
            bool visible = PlayerSight.CanSee(ball.Position);
            if (flying)
            {
                if (visible) Effect.Fly(ball.Position, ball.Velocity, BallSize);
                return;
            }

            if (ball.Victim != null) Hit(ball.Victim);
            else
            {
                MissTime = Time.time;
                MissPoint = ball.Position;
            }

            if (visible) Effect.Splash(ball.Position, ball.Velocity);
        }
    }
}
