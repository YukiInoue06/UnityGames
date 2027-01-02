using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 拳銃を撃つスキル。弾は少ししか入らず、撃った分は、時間がたつと1発ずつ戻る。
    /// 撃つ少し前に向きを決めてしまうので、その間に横へ動けばよけられる。弾は壁を通り抜けない。
    /// </summary>
    public class PistolAttack : Skill
    {
        // 撃つまでの時間の、この割合がたったら、撃つ向きを決めてしまう
        private const float LockAt = 0.6f;

        [Header("拳銃")]
        [Tooltip("ねらった距離を外れても、弾が飛び続ける距離 (m)")]
        [SerializeField] private float reach = 12f;
        [SerializeField] private Transform muzzle;

        private bool fired;

        public override SkillKind Kind => SkillKind.Pistol;

        public override float Reach => reach;

        public override void LearnFrom(Skill other)
        {
            base.LearnFrom(other);
            reach = ((PistolAttack)other).reach;
        }

        public override void Begin(Health target, Vector3 direction)
        {
            base.Begin(target, direction);
            fired = false;
        }

        public override void Tick()
        {
            if (fired) return;
            bool locked = Elapsed >= Windup * LockAt;
            if (!locked) AimAtTarget();
            if (Elapsed >= Windup) Fire();
            // 構えが決まるまでは、線を出さない。隠れている者の居場所が、線で分からないようにもする
            else if (Elapsed > Windup * 0.3f && !Self.IsHidden)
                Effect.Aim(muzzle, EndOfShot(GunShot.FreeDistance(Self, Direction, reach)), locked);
        }

        private void Fire()
        {
            fired = true;
            ReleaseTime = Time.time;
            float distance = GunShot.FreeDistance(Self, Direction, reach);
            Health victim = GunShot.FindVictim(Self, Direction, distance, false);
            if (victim != null)
            {
                distance = Self.DistanceTo(victim);
                Hit(victim);
            }

            if (!Self.IsHidden) Effect.Shoot(muzzle.position, EndOfShot(distance), 0.6f);
        }

        private Vector3 EndOfShot(float distance) => GunShot.EndOf(Self, muzzle.position, Direction, distance);
    }
}
