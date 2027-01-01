using System.Collections.Generic;
using UnityEngine;

namespace ZombieGame
{
    public enum NoiseKind { Step, Attack, Shot }

    /// <summary>だれかが立てた1つの音。</summary>
    public struct Noise
    {
        public NoiseKind Kind;
        public Vector3 Position;
        public float Time;
        /// <summary>聞こえる距離 (m)。0なら、まだ音を立てていない。</summary>
        public float Range;

        /// <summary>positionで聞いたときの大きさ。すぐ近くなら1で、聞こえなければ0。</summary>
        public float LoudnessAt(Vector3 position)
        {
            Vector3 offset = Position - position;
            offset.y = 0f;
            return Range > 0f ? Mathf.Clamp01(1f - offset.magnitude / Range) : 0f;
        }
    }

    /// <summary>
    /// 歩いたり攻撃したりしたときに、音を立てる。じっとしていれば、何も聞こえない。
    /// SoundRadarが聞き取って画面に描く。耳に聞こえる音は、BodySoundsが鳴らす。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack))]
    public class NoiseMaker : MonoBehaviour
    {
        private static readonly List<NoiseMaker> all = new List<NoiseMaker>();

        [SerializeField] private BodyAnimator body;

        [Header("聞こえる距離 (m)")]
        [Tooltip("ゆっくり歩く足音")]
        [SerializeField] private float walkRange = 7f;
        [Tooltip("走る足音")]
        [SerializeField] private float runRange = 12f;
        [Tooltip("殴る、飛びつく、スキルを使う、銃を構える音")]
        [SerializeField] private float attackRange = 18f;
        [Tooltip("銃声")]
        [SerializeField] private float shotRange = 60f;

        private Health health;
        private MeleeAttack attack;
        private LeapAttack leap; // 飛びつけない者はnull
        private ZombieBody character; // 人間はnull
        private GunAttack gun;   // 銃を持たない者はnull
        private int steps;
        private float noticedAttack = float.NegativeInfinity;
        private float noticedShot = float.NegativeInfinity;
        private float noticedRelease = float.NegativeInfinity;

        /// <summary>今シーンにいる、音を立てる者全員。</summary>
        public static IReadOnlyList<NoiseMaker> All => all;

        public Team Team => health.Team;

        /// <summary>物陰に隠れていて、画面に描かれていない間はtrue。</summary>
        public bool IsHidden => health.IsHidden;

        /// <summary>最後の足音。</summary>
        public Noise Step { get; private set; }

        /// <summary>最後に攻撃した音。銃声も含む。</summary>
        public Noise Attack { get; private set; }

        /// <summary>今の速さの足音が聞こえる距離 (m)。速いほど遠くまで聞こえる。</summary>
        public float StepRange =>
            Mathf.Lerp(walkRange, runRange, Mathf.InverseLerp(1f, 3f, body.Velocity.magnitude));

        public float AttackRange => attackRange;

        public float ShotRange => shotRange;

        /// <summary>
        /// positionにいる者に聞こえる、teamの者が立てた音のうち、いちばん大きいもの。sinceより前の音は除く。
        /// hearingは耳のよさで、聞こえる距離に掛ける。
        /// </summary>
        public static bool Hear(Vector3 position, Team team, float hearing, float since, out Noise loudest)
        {
            Noise best = default;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].Team != team) continue;
                Compare(all[i].Step);
                Compare(all[i].Attack);
            }

            loudest = best;
            return best.Range > 0f;

            void Compare(Noise noise)
            {
                noise.Range *= hearing;
                if (noise.Time >= since && noise.LoudnessAt(position) > best.LoudnessAt(position)) best = noise;
            }
        }

        private void Awake()
        {
            health = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
            leap = GetComponent<LeapAttack>();
            character = GetComponent<ZombieBody>();
            gun = GetComponent<GunAttack>();
        }

        private void OnEnable()
        {
            all.Add(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
        }

        private void Update()
        {
            if (health.IsDead) return;

            Walk();

            float attackTime = attack.StartTime;
            if (leap != null) attackTime = Mathf.Max(attackTime, leap.StartTime);
            Skill skill = character != null ? character.Skill : null;
            if (skill != null) attackTime = Mathf.Max(attackTime, skill.StartTime);
            if (gun != null) attackTime = Mathf.Max(attackTime, gun.StartTime);
            if (attackTime > noticedAttack)
            {
                noticedAttack = attackTime;
                Attack = Make(NoiseKind.Attack, attackRange);
            }

            if (gun != null && gun.ShotTime > noticedShot)
            {
                noticedShot = gun.ShotTime;
                Attack = Make(NoiseKind.Shot, shotRange);
            }

            if (skill == null || skill.NoiseRange <= 0f || skill.ReleaseTime <= noticedRelease) return;
            noticedRelease = skill.ReleaseTime;
            Attack = Make(skill.Kind == SkillKind.Pistol ? NoiseKind.Shot : NoiseKind.Attack, skill.NoiseRange);
        }

        private void Walk()
        {
            if (body.Steps == steps) return;
            steps = body.Steps;
            Step = Make(NoiseKind.Step, StepRange);
        }

        private Noise Make(NoiseKind kind, float range)
        {
            return new Noise { Kind = kind, Position = transform.position, Time = Time.time, Range = range };
        }
    }
}
