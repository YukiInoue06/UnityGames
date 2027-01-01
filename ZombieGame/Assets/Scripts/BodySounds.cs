using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// 1人が立てる音を鳴らす。足音、攻撃、攻撃を受けた音、声、吸い取る音、倒れる音、落とした武器の音。
    /// ほかの者の音が聞こえる距離は、NoiseMakerが画面に出す距離とそろえる。画面で分からないことは、音でも教えない。
    /// </summary>
    [RequireComponent(typeof(Health), typeof(MeleeAttack))]
    public class BodySounds : MonoBehaviour
    {
        // 空を切る音がいちばん大きくなる時に、ちょうど当たるように、当たる何秒前から鳴らすか
        private const float SwingLead = 0.1f;
        private const float ReloadDelay = 0.28f;
        // うめき声が続けて重ならないようにする (秒)
        private const float VoiceInterval = 0.5f;
        // 殴るたびに毎回うなると耳障りなので、プレイヤーは、ときどきにする
        private const float PlayerGrowlChance = 0.35f;
        // うろついているゾンビのうなり声と、吸い取る音が聞こえる距離 (m)。画面に見えている者だけ
        private const float MoanRange = 9f;
        // ほかのゾンビのレベルが上がったときは、自分と聞き分けられるように、低く鳴らす
        private const float RivalChimePitch = 0.7f;
        // 体が進化したときの、低くとどろくような声
        private const float EvolvePitch = 0.62f;
        private const float FallRange = 14f;
        // 弾がはじけた音が聞こえる距離 (m)
        private const float SplashRange = 16f;
        // 倒れるときに、胸がこの高さ (m) より下がったら、地面に当たったとみなす
        private const float LyingHeight = 0.42f;
        private const float DroppedHeight = 0.15f;
        private const float FallTime = 3f;

        [SerializeField] private BodyAnimator body;
        [SerializeField] private Transform chest;
        [Tooltip("倒れたときに落とす物。なければ空")]
        [SerializeField] private Transform weapon;
        [Tooltip("殴るときに空を切る音")]
        [SerializeField] private SoundKind swing;
        [Tooltip("殴った相手に当たった音")]
        [SerializeField] private SoundKind hit;

        private Health health;
        private MeleeAttack attack;
        private LeapAttack leap;  // 飛びつけない者はnull
        private GunAttack gun;    // 銃を持たない者はnull
        private WeaponSwitch weapons;
        private Absorber absorber; // 吸い取れない者はnull
        private ZombieLevel level;
        private NoiseMaker noise; // プレイヤーはnull
        private BodyLook look;       // ゾンビはnull
        private ZombieBody character; // 人間はnull
        private float voicePitch;

        private int steps;
        private float noticedHit = float.NegativeInfinity;
        private float noticedAttack = float.NegativeInfinity;
        private float noticedSwing = float.NegativeInfinity;
        private float noticedLeap = float.NegativeInfinity;
        private float noticedSkill = float.NegativeInfinity;
        private float noticedRelease = float.NegativeInfinity;
        private float noticedSplash = float.NegativeInfinity;
        private int noticedMeals;
        private int noticedLevel = 1;
        private int noticedStage;
        private float noticedAim = float.NegativeInfinity;
        private float noticedShot = float.NegativeInfinity;
        private int leapStage; // 0=かがんでいる、1=飛んでいる、2=着地した
        private bool reloaded = true;
        private float nextVoiceTime;
        private float nextMoanTime;
        private bool fell;
        private bool dropped;

        private bool IsPlayer => noise == null;

        private Skill Skill => character != null ? character.Skill : null;

        private void Awake()
        {
            health = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
            leap = GetComponent<LeapAttack>();
            gun = GetComponent<GunAttack>();
            weapons = GetComponent<WeaponSwitch>();
            absorber = GetComponent<Absorber>();
            level = GetComponent<ZombieLevel>();
            noise = GetComponent<NoiseMaker>();
            look = GetComponent<BodyLook>();
            character = GetComponent<ZombieBody>();
        }

        private void Start()
        {
            voicePitch = Random.Range(0.92f, 1.08f);
            nextMoanTime = Time.time + Random.Range(1f, 12f);
        }

        // 全員が動き、攻撃が終わった後に、変わったことを見つけて鳴らす
        private void LateUpdate()
        {
            NoticeHit();
            if (Skill is SpitAttack spit) Splash(spit); // 弾は、吐いた者が倒れた後にも落ちる
            if (health.IsDead)
            {
                Fall();
                return;
            }

            Walk();
            Swing();
            if (leap != null) Leap();
            if (Skill != null) UseSkill();
            if (gun != null) Shoot();
            if (absorber != null) Absorb();
            if (character != null) Evolve();
            if (!IsPlayer && health.Team == Team.Zombie) Moan();
        }

        private void Walk()
        {
            if (body.Steps == steps) return;
            steps = body.Steps;
            float speed = body.Velocity.magnitude;
            float volume = Mathf.Lerp(0.6f, 1f, Mathf.InverseLerp(1f, 4f, speed));
            // ゾンビは重く引きずるように、人間は軽く聞こえる
            float pitch = (health.Team == Team.Zombie ? 0.9f : 1.12f) * Random.Range(0.94f, 1.06f);
            Play(SoundPlayer.StepAt(transform.position), IsPlayer ? 0f : noise.StepRange, volume, pitch);
        }

        private void Swing()
        {
            if (attack.StartTime > noticedAttack)
            {
                noticedAttack = attack.StartTime;
                if (health.Team == Team.Zombie && (!IsPlayer || Random.value < PlayerGrowlChance)) Say(SoundKind.ZombieAttack);
            }

            if (attack.StartTime <= noticedSwing || Time.time - attack.StartTime < attack.Windup - SwingLead) return;
            noticedSwing = attack.StartTime;
            Play(swing, AttackRange);
        }

        private void Leap()
        {
            if (leap.StartTime > noticedLeap)
            {
                noticedLeap = leap.StartTime;
                leapStage = 0;
                Say(SoundKind.ZombieLeap);
            }

            if (noticedLeap < 0f) return; // まだ1度も飛びついていない
            int stage = Mathf.Min((int)(leap.Progress * 3f + 0.001f), 2);
            for (; leapStage < stage; leapStage++)
                Play(leapStage == 0 ? SoundKind.LeapJump : SoundKind.LeapLand, AttackRange);
        }

        private void UseSkill()
        {
            SkillKind kind = Skill.Kind;
            if (Skill.StartTime > noticedSkill)
            {
                noticedSkill = Skill.StartTime;
                if (kind == SkillKind.Spit) Say(SoundKind.ZombieGargle);
                else if (kind == SkillKind.Axe) Say(SoundKind.ZombieRage);
                else if (kind == SkillKind.Cards) Say(SoundKind.ZombieAttack);
            }

            if (Skill.ReleaseTime <= noticedRelease) return;
            noticedRelease = Skill.ReleaseTime;
            // 遠くまで響くスキルは、波が見えるのと同じ距離まで聞こえる
            float range = IsPlayer ? 0f : Mathf.Max(Skill.NoiseRange, noise.AttackRange);
            if (kind == SkillKind.Scream) Say(SoundKind.ZombieScream, range);
            else Play(ReleaseSoundOf(kind), range);
        }

        private static SoundKind ReleaseSoundOf(SkillKind kind)
        {
            return kind switch
            {
                SkillKind.Axe => SoundKind.BatSwing,
                SkillKind.Pistol => SoundKind.PistolShot,
                SkillKind.Cards => SoundKind.CardThrow,
                _ => SoundKind.SpitShot
            };
        }

        // 悲鳴は、当たっても音がしない
        private static SoundKind? HitSoundOf(SkillKind kind)
        {
            return kind switch
            {
                SkillKind.Axe => SoundKind.AxeHit,
                SkillKind.Cards => SoundKind.CardHit,
                SkillKind.Spit => SoundKind.SpitHit,
                SkillKind.Pistol => SoundKind.ClawHit,
                _ => null
            };
        }

        // だれかに当たったときは、当たった者が鳴らす
        private void Splash(SpitAttack spit)
        {
            if (spit.MissTime <= noticedSplash) return;
            noticedSplash = spit.MissTime;
            SoundPlayer.Play(SoundKind.SpitHit, spit.MissPoint, SplashRange, 0.7f, Random.Range(0.95f, 1.05f));
        }

        private void Shoot()
        {
            if (gun.StartTime > noticedAim)
            {
                noticedAim = gun.StartTime;
                Play(SoundKind.GunReady, AttackRange);
            }

            if (gun.ShotTime > noticedShot)
            {
                noticedShot = gun.ShotTime;
                reloaded = false;
                Play(SoundKind.GunShot, noise.ShotRange);
            }

            if (reloaded || Time.time - noticedShot < ReloadDelay) return;
            reloaded = true;
            Play(SoundKind.GunReload, AttackRange);
        }

        private void Absorb()
        {
            float pitch = IsPlayer ? 1f : RivalChimePitch;
            if (absorber.IsDraining && !health.IsHidden) SoundPlayer.KeepAbsorbing(transform.position, MoanRange);
            if (absorber.Count > noticedMeals)
            {
                noticedMeals = absorber.Count;
                if (!health.IsHidden) SoundPlayer.Play(SoundKind.AbsorbDone, transform.position, MoanRange, 1f, pitch);
            }

            if (level.Level == noticedLevel) return;
            noticedLevel = level.Level;
            if (!health.IsHidden) SoundPlayer.Play(SoundKind.LevelUp, transform.position, MoanRange, 1f, pitch);
        }

        private void Evolve()
        {
            if (character.Stage == noticedStage) return;
            noticedStage = character.Stage;
            nextVoiceTime = Time.time + VoiceInterval;
            if (!health.IsHidden)
                Play(SoundKind.ZombieLeap, MoanRange, 1f, character.Character.VoicePitch * voicePitch * EvolvePitch);
        }

        private void Moan()
        {
            if (Time.time < nextMoanTime) return;
            nextMoanTime = Time.time + Random.Range(5f, 14f);
            if (!health.IsHidden && Time.time >= nextVoiceTime) Say(SoundKind.ZombieMoan, MoanRange);
        }

        private void NoticeHit()
        {
            if (health.LastHitTime <= noticedHit) return;
            noticedHit = health.LastHitTime;
            if (health.LastAttacker != null && health.LastAttacker.TryGetComponent(out BodySounds attacker)
                && attacker.HitSound is SoundKind sound) Play(sound, AttackRange);

            if (health.IsDead) Say(ChooseVoice(SoundKind.ZombieDeath, SoundKind.ManDeath, SoundKind.WomanDeath));
            else if (Time.time >= nextVoiceTime) Say(ChooseVoice(SoundKind.ZombieHurt, SoundKind.ManHurt, SoundKind.WomanHurt));
        }

        // 今、相手に当たった音。銃の弾が当たった音は、肉を裂く音にする
        private SoundKind? HitSound =>
            Skill != null && Skill.HitTime == Time.time ? HitSoundOf(Skill.Kind)
            : gun != null && gun.ShotTime == Time.time ? SoundKind.ClawHit
            : hit;

        private void Fall()
        {
            if (!fell && chest.position.y - transform.position.y < LyingHeight)
            {
                fell = true;
                Play(SoundKind.BodyFall, FallRange);
            }

            if (weapons != null) weapon = weapons.Held;
            if (!dropped && weapon != null && weapon.position.y < DroppedHeight)
            {
                dropped = true;
                bool isGun = gun != null && !(weapons != null && weapons.HasBlade);
                Play(isGun ? SoundKind.GunDrop : SoundKind.BatDrop, FallRange);
            }

            if (Time.time - noticedHit > FallTime) enabled = false; // もう何も鳴らない
        }

        private float AttackRange => IsPlayer ? 0f : noise.AttackRange;

        private SoundKind ChooseVoice(SoundKind zombie, SoundKind man, SoundKind woman)
        {
            return health.Team == Team.Zombie ? zombie : look != null && look.IsWoman ? woman : man;
        }

        private void Say(SoundKind voice)
        {
            Say(voice, AttackRange);
        }

        private void Say(SoundKind voice, float range)
        {
            nextVoiceTime = Time.time + VoiceInterval;
            float pitch = character != null ? character.Character.VoicePitch * voicePitch : voicePitch;
            Play(voice, range, 1f, pitch * Random.Range(0.96f, 1.04f));
        }

        private void Play(SoundKind kind, float range)
        {
            Play(kind, range, 1f, Random.Range(0.95f, 1.05f));
        }

        // プレイヤーは自分の音をいつも聞けるので、rangeを使わない
        private void Play(SoundKind kind, float range, float volume, float pitch)
        {
            if (IsPlayer) SoundPlayer.Play(kind, volume, pitch);
            else SoundPlayer.Play(kind, transform.position, range, volume, pitch);
        }
    }
}
