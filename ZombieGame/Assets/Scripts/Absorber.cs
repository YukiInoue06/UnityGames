using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 倒れた人間のそばで立ち止まると、歩み寄って吸い取り、経験値にする。だれが倒した人間でもよい。
    /// 動く、殴る、殴られると中断する。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(PlayerLevel), typeof(GlowEffect))]
    public class Absorber : MonoBehaviour
    {
        // 殴られてから、また吸い始められるまでの時間
        private const float HurtTime = 0.5f;
        // 吸い終わって立ち上がってから、次の体を吸い始めるまでの時間
        private const float RestTime = 0.5f;
        // 殴れる相手を決める高さと同じ。低い壁やベッドごしなら届く
        private const float ChestHeight = 1.1f;
        // かざした両手が、ちょうど体の上に来る距離
        private const float ReachDistance = 0.65f;
        // 物にじゃまされて近づききれないときは、この時間 (秒) で歩み寄るのをあきらめ、そこから吸う
        private const float ApproachTime = 1.2f;
        private const float GlowsPerSecond = 45f;

        [SerializeField] private BodyAnimator body;
        [Tooltip("吸い取った光が集まる所")]
        [SerializeField] private Transform chest;
        [Tooltip("倒れた体がこの距離 (m) より近いと、歩み寄って吸い取る")]
        [SerializeField] private float range = 2.3f;
        [Tooltip("1人を吸い取るのにかかる時間 (秒)")]
        [SerializeField] private float duration = 1.6f;

        private Health health;
        private PlayerLevel level;
        private GlowEffect glow;
        private float glowsToEmit;
        private float restUntil;
        private float approachUntil;

        /// <summary>今ねらっている体。いなければnull。</summary>
        public HumanRemains Target { get; private set; }

        /// <summary>手の届く所まで来て、吸い取っている間はtrue。歩み寄っている間はfalse。</summary>
        public bool IsDraining { get; private set; }

        /// <summary>これまでに吸い取った人数。</summary>
        public int Count { get; private set; }

        private void Awake()
        {
            health = GetComponent<Health>();
            level = GetComponent<PlayerLevel>();
            glow = GetComponent<GlowEffect>();
        }

        /// <summary>毎フレーム呼ぶ。canAbsorbには、立ち止まっていて、殴ってもいないときだけtrueを渡す。</summary>
        public void Tick(bool canAbsorb)
        {
            bool ready = Time.time >= restUntil && Time.time - health.LastHitTime >= HurtTime;
            HumanRemains previous = Target;
            Target = canAbsorb && ready ? FindRemains() : null;
            if (Target != previous)
            {
                IsDraining = false;
                approachUntil = Time.time + ApproachTime;
            }

            if (Target != null && (DistanceToReach() < 0.15f || Time.time > approachUntil)) IsDraining = true;
            body.AbsorbProgress = IsDraining ? Target.Drained : -1f;
            if (!IsDraining) return;

            SoundPlayer.KeepAbsorbing();
            Target.Drain(Time.deltaTime / duration);
            EmitGlow();
            if (Target.Drained >= 1f) Finish();
        }

        /// <summary>吸い取る体への向きと距離。両手が届く所まで近づくために使う。</summary>
        public Vector3 OffsetToTarget()
        {
            Vector3 offset = Target.Center - transform.position;
            offset.y = 0f;
            return offset;
        }

        /// <summary>両手が体の上に来るまで、あとどれだけ前へ出るか (m)。近すぎるときはマイナス。</summary>
        public float DistanceToReach()
        {
            return OffsetToTarget().magnitude - ReachDistance;
        }

        // 吸い始めた体を優先し、なければいちばん近い体を選ぶ
        private HumanRemains FindRemains()
        {
            if (Target != null && Target.isActiveAndEnabled && CanReach(Target, out _)) return Target;

            HumanRemains nearest = null;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < HumanRemains.All.Count; i++)
            {
                HumanRemains remains = HumanRemains.All[i];
                if (!CanReach(remains, out float distance) || distance >= nearestDistance) continue;
                nearest = remains;
                nearestDistance = distance;
            }

            return nearest;
        }

        private bool CanReach(HumanRemains remains, out float distance)
        {
            Vector3 offset = remains.Center - transform.position;
            offset.y = 0f;
            distance = offset.magnitude;
            if (!remains.IsReady || distance > range) return false;

            // 壁ぎわで倒れると腰が壁にめり込むことがあるので、立っていた場所が見えていてもよい
            return !IsBehindWall(remains.Center) || !IsBehindWall(remains.transform.position);
        }

        private bool IsBehindWall(Vector3 position)
        {
            Vector3 eye = transform.position + Vector3.up * ChestHeight;
            position.y = eye.y;
            return Physics.Linecast(eye, position);
        }

        private void EmitGlow()
        {
            glowsToEmit += GlowsPerSecond * Time.deltaTime;
            for (; glowsToEmit >= 1f; glowsToEmit--) glow.Pull(Target.RandomPoint(), chest);
        }

        private void Finish()
        {
            Count++;
            restUntil = Time.time + RestTime;
            glow.Burst(Target.Center);
            SoundPlayer.Play(SoundKind.AbsorbDone);
            int experience = Target.Experience;
            Target.Vanish();
            Target = null;
            IsDraining = false;
            if (!level.Gain(experience)) return;
            glow.LevelUp(transform);
            SoundPlayer.Play(SoundKind.LevelUp);
        }
    }
}
