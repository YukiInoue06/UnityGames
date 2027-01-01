using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ZombieGame
{
    /// <summary>
    /// 体の動きを選ぶ。Animatorに入っている動き (人の動きを記録したもの) を、進む速さや攻撃に合わせて切り替え、
    /// その上に、相手を見る首の動き、勢いによる体の傾き、殴られた反動を足す。
    /// </summary>
    public class BodyAnimator : MonoBehaviour
    {
        // Animator Controllerの状態の名前
        private static readonly int Idle = Animator.StringToHash("Idle");
        private static readonly int Ready = Animator.StringToHash("Ready");
        private static readonly int Move = Animator.StringToHash("Move");
        private static readonly int AttackRight = Animator.StringToHash("AttackRight");
        private static readonly int AttackLeft = Animator.StringToHash("AttackLeft");
        private static readonly int StaggerBack = Animator.StringToHash("StaggerBack");
        private static readonly int StaggerForward = Animator.StringToHash("StaggerForward");
        private static readonly int Absorb = Animator.StringToHash("Absorb");
        private static readonly int Leap = Animator.StringToHash("Leap");
        // スキルの状態の名前は、種類の名前と同じ
        private static readonly int[] Skills =
            Array.ConvertAll(Enum.GetNames(typeof(SkillKind)), Animator.StringToHash);
        private static readonly int Shoot = Animator.StringToHash("Shoot");
        private static readonly int Switch = Animator.StringToHash("Switch");
        // 銃を持った者が、近接武器に持ち替えている間に使う状態
        private static readonly int MeleeIdle = Animator.StringToHash("MeleeIdle");
        private static readonly int MeleeReady = Animator.StringToHash("MeleeReady");
        private static readonly int MeleeMove = Animator.StringToHash("MeleeMove");
        private static readonly int MeleeStaggerBack = Animator.StringToHash("MeleeStaggerBack");
        private static readonly int MeleeStaggerForward = Animator.StringToHash("MeleeStaggerForward");

        // Animator Controllerのパラメーターの名前
        private static readonly int SpeedParameter = Animator.StringToHash("Speed");
        private static readonly int MoveRateParameter = Animator.StringToHash("MoveRate");
        private static readonly int StyleParameter = Animator.StringToHash("Style");
        private static readonly int ReachParameter = Animator.StringToHash("Reach");
        private static readonly int RightTimeParameter = Animator.StringToHash("RightTime");
        private static readonly int LeftTimeParameter = Animator.StringToHash("LeftTime");
        private static readonly int AbsorbTimeParameter = Animator.StringToHash("AbsorbTime");
        private static readonly int LeapTimeParameter = Animator.StringToHash("LeapTime");
        private static readonly int SkillTimeParameter = Animator.StringToHash("SkillTime");
        private static readonly int ShootTimeParameter = Animator.StringToHash("ShootTime");
        private static readonly int SwitchTimeParameter = Animator.StringToHash("SwitchTime");

        private const int WholeBody = 0;
        private const int UpperBody = 1;
        private const float EyeHeight = 1.55f;
        // 足の裏が地面に付いているときの、つま先の骨の高さ
        private const float ToeHeight = 0.035f;

        [SerializeField] private Animator animator;
        [SerializeField] private Renderer model;
        [SerializeField] private Transform hips;
        [SerializeField] private Transform chest;
        [SerializeField] private Transform neck;
        [SerializeField] private Transform head;
        [SerializeField] private Transform[] toes;

        [Header("歩き方")]
        [Tooltip("いちばん遅い歩きの動きが、足をすべらせずに進む速さ (m/秒)")]
        [SerializeField] private float slowestSpeed = 0.8f;
        [Tooltip("いちばん速い走りの動きが、足をすべらせずに進む速さ (m/秒)")]
        [SerializeField] private float fastestSpeed = 5f;
        [Tooltip("ゾンビのゆっくりした歩き方の種類 (0〜2)。マイナスなら1人ごとに変える")]
        [SerializeField] private int style = -1;

        private Health health;
        private MeleeAttack attack;
        private LeapAttack leap; // 飛びつくのと、スキルを使うのはゾンビだけなので、人間ではnull
        private ZombieBody character;
        private GunAttack gun;   // 銃を持たない者はnull
        private WeaponSwitch weapons;

        private int state;
        private Vector3 lastPosition;
        private Vector3 velocity;
        private Vector3 laggingVelocity;
        private float speed;
        private float blendSpeed;
        private float timeOffset;

        private float attackStart;
        private bool attacksWithLeft;
        private float skillStart = float.NegativeInfinity;
        private float hitTime;
        private Vector3 recoil;
        private Vector3 recoilSpeed;

        private float deathTime = float.PositiveInfinity;

        private int halfCycle = -1;

        private Vector3 gaze = Vector3.forward;
        private float gazeWeight;

        /// <summary>気にしている相手。顔を向け、身構える。いなければnull。</summary>
        public Health Focus { get; set; }

        /// <summary>殴られてよろけている間はtrueにする。</summary>
        public bool IsStaggering { get; set; }

        /// <summary>倒れた人間を吸い取っている間は、その進み具合 (0〜1)。それ以外のときはマイナス。</summary>
        public float AbsorbProgress { get; set; } = -1f;

        /// <summary>今進んでいる向きと速さ。</summary>
        public Vector3 Velocity => velocity;

        /// <summary>これまでに足を地面に着いた回数。増えた時が、足音の鳴る時。</summary>
        public int Steps { get; private set; }

        private void Awake()
        {
            health = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
            leap = GetComponent<LeapAttack>();
            character = GetComponent<ZombieBody>();
            gun = GetComponent<GunAttack>();
            weapons = GetComponent<WeaponSwitch>();
            attackStart = attack.StartTime;
            hitTime = health.LastHitTime;
            lastPosition = transform.position;
            blendSpeed = slowestSpeed;
        }

        private void Start()
        {
            // 何体も並んだときに、動きがそろわないようにする
            timeOffset = Random.value * 10f;
            state = Idle;
            animator.Play(Idle, WholeBody, Random.value);
            animator.SetFloat(StyleParameter, style >= 0 ? style : Random.Range(0, 3));
        }

        // 移動とAnimatorが終わった後に、骨の向きを足す
        private void LateUpdate()
        {
            if (Time.deltaTime <= 0f) return;
            if (Time.time - deathTime > 4f)
            {
                // 倒れ終わった体はもう動かないので、計算をやめる。最後の姿勢はそのまま残る
                animator.enabled = false;
                enabled = false;
                return;
            }

            MeasureVelocity();
            NoticeHit();
            if (!health.IsDead)
            {
                ChooseState();
                CountSteps();
            }
            else FadeUpperBody(false); // 殴りかけた腕が、倒れた後も残らないようにする

            // 画面の外では、Animatorも骨を動かさない。そのまま足し続けると、傾きがたまってしまう
            if (!model.isVisible && !health.IsDead) return;
            LeanBody();
            if (health.IsStunned && !health.IsDead) Sway();
            TurnHead();
            Recoil();
            KeepFeetAboveGround();
        }

        /// <summary>倒れる動きを始める。その後は、ほかの動きに切り替わらない。</summary>
        public void Die(string deathState)
        {
            deathTime = Time.time;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; // 画面の外で倒れても、最後の姿勢まで動かす
            state = Animator.StringToHash(deathState);
            animator.CrossFadeInFixedTime(state, 0.1f, WholeBody);
        }

        private void MeasureVelocity()
        {
            Vector3 moved = transform.position - lastPosition;
            lastPosition = transform.position;
            moved.y = 0f;
            velocity = Vector3.Lerp(velocity, moved / Time.deltaTime, 1f - Mathf.Exp(-18f * Time.deltaTime));
            speed = velocity.magnitude;
        }

        // ---- 動きの切り替え ----
        private void ChooseState()
        {
            bool leaping = leap != null && leap.IsActive;
            if (leaping) animator.SetFloat(LeapTimeParameter, leap.Progress);
            bool shooting = gun != null && gun.IsActive;
            if (shooting) animator.SetFloat(ShootTimeParameter, gun.Progress);
            bool switching = weapons != null && weapons.IsActive;
            if (switching) animator.SetFloat(SwitchTimeParameter, weapons.Progress);

            bool legsRun = false;
            Skill skill = character != null ? character.Skill : null;
            bool skilling = skill != null && skill.IsActive;
            if (skilling)
            {
                if (skill.StartTime != skillStart) BeginSkill(skill);
                animator.SetFloat(SkillTimeParameter, skill.Progress);
                // 歩いているときは、上半身だけで使う。暴れている間は、いつも上半身だけで斧を振る
                legsRun = animator.layerCount > UpperBody && (speed > 1f || skill.RunRate > 0f);
            }
            else if (attack.IsActive)
            {
                if (attack.StartTime != attackStart) BeginAttack();
                animator.SetFloat(attacksWithLeft ? LeftTimeParameter : RightTimeParameter, attack.Progress);
                // 相手に飛びかかる間は全身で殴り、歩き続けているときは、脚は歩かせたまま上半身だけで殴る
                bool pouncing = attack.Target != null && Time.time - attackStart < 0.3f;
                legsRun = animator.layerCount > UpperBody && !pouncing && speed > 1f;
            }

            if (AbsorbProgress >= 0f) animator.SetFloat(AbsorbTimeParameter, AbsorbProgress);

            float fade = state == AttackLeft || state == AttackRight || state == Leap ? 0.3f : 0.2f;
            if (state == Absorb && speed < 0.15f) fade = 0.45f; // 吸い終わったら、ゆっくり立ち上がる
            if (leaping) Enter(Leap, 0.08f);
            else if (shooting) Enter(Shoot, 0.15f);
            else if (skilling && !legsRun) Enter(Skills[(int)skill.Kind], 0.1f);
            else if (attack.IsActive && !skilling && !legsRun) Enter(attacksWithLeft ? AttackLeft : AttackRight, attack.Windup * 0.4f);
            else if (IsStaggering)
                Enter(IsPushedForward() ? Pose(StaggerForward, MeleeStaggerForward) : Pose(StaggerBack, MeleeStaggerBack), 0.1f);
            else if (switching) Enter(Switch, 0.1f);
            else if (AbsorbProgress >= 0f) Enter(Absorb, 0.25f);
            else if (speed > 0.15f) Enter(Pose(Move, MeleeMove), fade);
            else Enter(Focus != null && animator.HasState(WholeBody, Ready) ? Pose(Ready, MeleeReady) : Pose(Idle, MeleeIdle), fade);

            FadeUpperBody(legsRun);

            // 歩きと走りの混ぜ方は、なだらかに変える。その分ずれた足の速さは、動きの再生の速さで合わせる
            float size = animator.transform.localScale.y;
            float wanted = Mathf.Clamp(speed, slowestSpeed, fastestSpeed);
            blendSpeed = Mathf.MoveTowards(blendSpeed, wanted, 10f * Time.deltaTime);
            animator.SetFloat(SpeedParameter, blendSpeed);
            animator.SetFloat(MoveRateParameter, Mathf.Clamp(speed / blendSpeed, 0.4f, 1.8f) / size);
            animator.SetFloat(ReachParameter, Focus != null ? 1f : 0f, 0.15f, Time.deltaTime);
        }

        // 近接武器に持ち替えた者は、それに合う姿勢にする
        private int Pose(int usual, int melee) => weapons != null && weapons.IsMelee ? melee : usual;

        // 歩きと走りの動きは、始まりで左足、ちょうど真ん中で右足が、いちばん前に出て地面に着く
        private void CountSteps()
        {
            AnimatorStateInfo info = animator.IsInTransition(WholeBody)
                ? animator.GetNextAnimatorStateInfo(WholeBody)
                : animator.GetCurrentAnimatorStateInfo(WholeBody);
            if (state != Move && state != MeleeMove || info.shortNameHash != state)
            {
                halfCycle = -1;
                return;
            }

            int current = Mathf.FloorToInt(info.normalizedTime * 2f);
            if (halfCycle >= 0 && current != halfCycle && speed > 0.3f) Steps++;
            halfCycle = current;
        }

        // 上半身だけで殴る動きを、なめらかに重ねたり外したりする
        private void FadeUpperBody(bool visible)
        {
            if (animator.layerCount <= UpperBody) return;
            animator.SetLayerWeight(UpperBody, Mathf.MoveTowards(
                animator.GetLayerWeight(UpperBody), visible ? 1f : 0f, Time.deltaTime / 0.12f));
        }

        private void Enter(int next, float fade)
        {
            if (state == next) return;
            state = next;
            animator.CrossFadeInFixedTime(next, fade, WholeBody);
        }

        private void BeginAttack()
        {
            attackStart = attack.StartTime;
            attacksWithLeft = !attacksWithLeft; // 左右の腕で交互に殴る
            if (animator.layerCount > UpperBody)
                animator.CrossFadeInFixedTime(attacksWithLeft ? AttackLeft : AttackRight, 0.08f, UpperBody);
        }

        private void BeginSkill(Skill skill)
        {
            skillStart = skill.StartTime;
            // 続けて撃つときは、同じ動きを最初からやり直す
            if (animator.layerCount > UpperBody) animator.CrossFadeInFixedTime(Skills[(int)skill.Kind], 0.08f, UpperBody);
        }

        // ---- 上に足す動き ----
        private void NoticeHit()
        {
            if (health.LastHitTime == hitTime) return;
            hitTime = health.LastHitTime;
            recoilSpeed += PushDirection() * 260f;
            // よろけている間に殴られたら、最初からやり直す
            if (state == StaggerBack || state == StaggerForward
                || state == MeleeStaggerBack || state == MeleeStaggerForward) state = 0;
        }

        /// <summary>最後に殴られて、押された向き。</summary>
        private Vector3 PushDirection()
        {
            return health.LastAttacker != null ? health.LastAttacker.OffsetTo(health).normalized : -transform.forward;
        }

        private bool IsPushedForward()
        {
            return Vector3.Dot(PushDirection(), transform.forward) > 0f;
        }

        // 殴られた向きへ、上半身がばねのように揺れる
        private void Recoil()
        {
            float step = Mathf.Min(Time.deltaTime, 0.03f);
            recoilSpeed += (recoil * -220f - recoilSpeed * 15f) * step;
            recoil += recoilSpeed * step;
            if (recoil.sqrMagnitude < 0.01f) return;
            Tilt(chest, recoil * 0.8f);
            Tilt(neck, recoil * 0.5f);
            Tilt(head, recoil * 0.7f);
        }

        // 気絶している間、上半身がふらふらと回る
        private void Sway()
        {
            float angle = (Time.time + timeOffset) * 7f;
            Vector3 lean = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 7f;
            Tilt(chest, lean);
            Tilt(head, lean * 1.6f);
        }

        // 走り出し、止まる、曲がる、の勢いに合わせて体を傾ける。足が地面にもぐらないように、半分は胸だけを傾ける
        private void LeanBody()
        {
            laggingVelocity = Vector3.Lerp(laggingVelocity, velocity, 1f - Mathf.Exp(-6f * Time.deltaTime));
            Vector3 lean = Vector3.ClampMagnitude((velocity - laggingVelocity) * 1.4f, 5f);
            if (health.IsDead) lean = Vector3.zero;
            Vector3 local = transform.InverseTransformDirection(lean);
            animator.transform.localRotation = Quaternion.AngleAxis(local.magnitude, Vector3.Cross(Vector3.up, local));
            Tilt(chest, lean * 1.2f);
        }

        // 動きが切り替わる途中で、つま先が地面より下がったら、その分だけ体を持ち上げる
        private void KeepFeetAboveGround()
        {
            float ground = transform.position.y + ToeHeight;
            float sink = Mathf.Max(ground - toes[0].position.y, ground - toes[1].position.y);
            if (sink > 0f) hips.position += Vector3.up * sink;
        }

        private static void Tilt(Transform bone, Vector3 degrees)
        {
            bone.rotation = Quaternion.AngleAxis(degrees.magnitude, Vector3.Cross(Vector3.up, degrees)) * bone.rotation;
        }

        // 相手の方へ顔を向ける。真後ろの相手には、ときどき振り返るだけにする
        private void TurnHead()
        {
            bool looking = Focus != null && !health.IsDead && !IsStaggering;
            if (looking)
            {
                Vector3 toFocus = Focus.transform.position + Vector3.up * EyeHeight - head.position;
                if (Vector3.Angle(transform.forward, toFocus) > 100f) looking = (Time.time + timeOffset) % 1.8f < 0.7f;
                Vector3 wanted = Vector3.RotateTowards(transform.forward, toFocus.normalized, 80f * Mathf.Deg2Rad, 0f);
                gaze = Vector3.Slerp(gaze, transform.InverseTransformDirection(wanted), 1f - Mathf.Exp(-9f * Time.deltaTime));
            }
            gazeWeight = Mathf.MoveTowards(gazeWeight, looking ? 0.85f : 0f, Time.deltaTime / (health.IsDead ? 0.15f : 0.3f));
            if (gazeWeight <= 0f)
            {
                gaze = Vector3.forward;
                return;
            }
            Vector3 direction = transform.TransformDirection(gaze);
            Aim(chest, direction, gazeWeight * 0.2f);
            Aim(neck, direction, gazeWeight * 0.5f);
            Aim(head, direction, gazeWeight);
        }

        // 骨はどれも、立った姿勢で+Zが正面になっている
        private void Aim(Transform bone, Vector3 direction, float weight)
        {
            Quaternion turn = Quaternion.FromToRotation(head.forward, direction);
            bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * bone.rotation;
        }
    }
}
