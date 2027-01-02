using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 何枚もの名刺を、扇の形に投げるスキル。近くの相手には何枚も当たり、遠くの相手には1枚くらいしか当たらない。
    /// 飛んでいる名刺は、持ち主が倒れても最後まで飛ぶ。
    /// </summary>
    public class CardThrow : Skill
    {
        private const float CardSize = 0.12f;
        private const float Gravity = 2.2f;
        private const float HandHeight = 1.25f;
        // 投げた名刺が現れる、体のまん中からの距離 (m)
        private const float HandDistance = 0.45f;

        [Header("名刺")]
        [Tooltip("1回に投げる枚数")]
        [SerializeField] private int cards = 5;
        [Tooltip("広がる角度 (度)。左右に半分ずつ")]
        [SerializeField] private float spread = 40f;
        [Tooltip("飛ぶ速さ (m/秒)")]
        [SerializeField] private float speed = 13f;

        private Projectile[] flying = new Projectile[0];
        private bool released;

        public override SkillKind Kind => SkillKind.Cards;

        /// <summary>1回に投げる枚数。</summary>
        public int Cards => cards;

        public override void LearnFrom(Skill other)
        {
            base.LearnFrom(other);
            CardThrow thrower = (CardThrow)other;
            cards = thrower.cards;
            spread = thrower.spread;
            speed = thrower.speed;
        }

        public override void Begin(Health target, Vector3 direction)
        {
            base.Begin(target, direction);
            released = false;
        }

        public override void Tick()
        {
            if (released) return;
            AimAtTarget();
            if (Elapsed < Windup) return;

            released = true;
            ReleaseTime = Time.time;
            flying = new Projectile[cards];
            Vector3 hand = transform.position + Vector3.up * HandHeight;
            for (int i = 0; i < cards; i++)
            {
                Vector3 way = Quaternion.Euler(0f, spread * ((float)i / (cards - 1) - 0.5f), 0f) * Direction;
                flying[i] = new Projectile(Self, Gravity, CardSize);
                Show(flying[i], i, flying[i].Launch(hand + way * HandDistance, way * speed));
            }
        }

        // 飛び終わるまでの間は、投げ終えていても、持ち主が倒れていても続ける
        protected override void Update()
        {
            base.Update();
            if (ReleaseTime == Time.time) return;
            for (int i = 0; i < flying.Length; i++)
                if (flying[i].IsFlying) Show(flying[i], i, flying[i].Fly());
        }

        private void Show(Projectile card, int number, bool isFlying)
        {
            if (!isFlying && card.Victim != null) Hit(card.Victim);
            if (!PlayerSight.CanSee(card.Position)) return;
            if (isFlying) Effect.FlyCard(card.Position, card.Velocity, CardSize, number);
            else Effect.DropCard(card.Position, card.Velocity, CardSize);
        }
    }
}
