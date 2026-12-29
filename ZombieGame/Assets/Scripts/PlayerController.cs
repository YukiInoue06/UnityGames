using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// プレイヤーが動かすゾンビ。進む方向を向いて動き、近くの相手に踏み込んで殴る。
    /// 離れた相手には、飛びつくか、緑の弾を吐く。
    /// 倒れた人間のそばで立ち止まると吸い取る。
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(Health), typeof(MeleeAttack))]
    [RequireComponent(typeof(LeapAttack), typeof(SpitAttack), typeof(Absorber))]
    public class PlayerController : MonoBehaviour
    {
        private const float ChestHeight = 1.1f;
        // 殴っている間に押された、飛びつきや弾のボタンを、覚えておく時間 (秒)
        private const float ButtonMemory = 0.35f;

        [Header("速さ (m/秒)")]
        [SerializeField] private float walkSpeed = 2.5f;
        [SerializeField] private float runSpeed = 5f;
        [Tooltip("殴りながら踏み込む速さ")]
        [SerializeField] private float lungeSpeed = 5f;

        [Header("ねらい")]
        [Tooltip("この距離 (m) までの相手に、自動で向き直って殴りかかる")]
        [SerializeField] private float aimDistance = 2.4f;
        [Tooltip("自動でねらう範囲の角度 (度)。正面を中心に、左右に半分ずつ")]
        [SerializeField, Range(0f, 360f)] private float aimAngle = 220f;
        [Tooltip("飛びつくときに、自動でねらう範囲の角度 (度)")]
        [SerializeField, Range(0f, 360f)] private float leapAngle = 140f;
        [Tooltip("緑の弾を吐くときに、自動でねらう範囲の角度 (度)")]
        [SerializeField, Range(0f, 360f)] private float spitAngle = 110f;

        [Header("動きの滑らかさ")]
        [Tooltip("目標の速さに近づく勢い (m/秒^2)。小さいほど動き出しと停止が重くなる")]
        [SerializeField] private float acceleration = 25f;
        [Tooltip("振り向く速さ (度/秒)")]
        [SerializeField] private float turnSpeed = 720f;
        [SerializeField] private float gravity = 20f;

        [Header("参照")]
        [SerializeField] private Camera viewCamera;
        [SerializeField] private BodyAnimator body;

        private CharacterController controller;
        private Health health;
        private MeleeAttack attack;
        private LeapAttack leap;
        private SpitAttack spit;
        private Absorber absorber;
        private Vector3 horizontalVelocity;
        private float verticalSpeed;
        private float leapUntil = float.NegativeInfinity;
        private float spitUntil = float.NegativeInfinity;

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<Health>();
            attack = GetComponent<MeleeAttack>();
            leap = GetComponent<LeapAttack>();
            spit = GetComponent<SpitAttack>();
            absorber = GetComponent<Absorber>();
            // ほかの者の体に触れると、段差とまちがえて上に登り、柵も越えてしまう。体どうしは自分でよける
            controller.excludeLayers = 1 << gameObject.layer;
            if (viewCamera == null) viewCamera = Camera.main;
        }

        public void RaiseSpeed(float ratio)
        {
            walkSpeed *= ratio;
            runSpeed *= ratio;
        }

        private void Update()
        {
            if (health.IsDead) return;

            Vector3 moveDirection = ScreenToGround(GameInput.Move);
            BeginAttacks(moveDirection);

            // 目の前に戦える相手がいる間は、勝手に吸い取りに行かない
            absorber.Tick(moveDirection == Vector3.zero && !IsAttacking && (absorber.IsDraining || FindTarget() == null));
            if (leap.IsActive)
            {
                ContinueLeap();
                return;
            }

            if (spit.IsActive)
            {
                ContinueSpit(moveDirection);
                return;
            }

            if (attack.IsActive)
            {
                ContinueAttack(moveDirection);
                return;
            }

            if (absorber.Target != null)
            {
                ApproachRemains();
                return;
            }

            bool running = GameInput.Run && moveDirection != Vector3.zero;
            body.Focus = FindTarget(); // 近くの獲物に顔を向け、だれをねらっているか分かるようにする
            Move(moveDirection * (running ? runSpeed : walkSpeed));
            Turn(moveDirection);
        }

        private bool IsAttacking => attack.IsActive || leap.IsActive || spit.IsActive;

        private void BeginAttacks(Vector3 moveDirection)
        {
            if (GameInput.Leap) leapUntil = Time.time + ButtonMemory;
            if (GameInput.Spit) spitUntil = Time.time + ButtonMemory;
            if (IsAttacking) return;

            // 移動の向きを入れていれば、その向きの相手をねらう
            Vector3 forward = moveDirection != Vector3.zero ? moveDirection : transform.forward;
            if (Time.time < leapUntil && leap.IsReady)
            {
                leapUntil = float.NegativeInfinity;
                leap.Begin(FindTarget(leap.Range, leapAngle, forward), forward);
            }
            else if (Time.time < spitUntil && spit.IsReady)
            {
                spitUntil = float.NegativeInfinity;
                spit.Begin(FindTarget(spit.Range, spitAngle, forward), forward);
            }
            else if (GameInput.Attack) attack.Begin(FindTarget());
        }

        private void ContinueLeap()
        {
            leap.Tick();
            horizontalVelocity = leap.Velocity; // 飛び出しと着地は一瞬なので、なめらかにはしない
            Move(leap.Velocity);
            Turn(leap.Direction);
            body.Focus = leap.Target;
        }

        // 吐いている間も、歩いて動ける
        private void ContinueSpit(Vector3 moveDirection)
        {
            spit.Tick();
            Move(moveDirection * walkSpeed);
            Turn(spit.Direction);
            body.Focus = null; // 顔を向けると、のけぞる動きが見えなくなる
        }

        private void ContinueAttack(Vector3 moveDirection)
        {
            // 空振りになりそうなら、振り下ろすまでの間に近づいた相手をねらい直す
            if (attack.IsWindingUp && attack.Target == null) attack.Target = FindTarget();

            Vector3 velocity = moveDirection * walkSpeed;
            if (attack.IsWindingUp && attack.Target != null)
            {
                Vector3 offset = health.OffsetTo(attack.Target);
                velocity = offset.magnitude > MeleeAttack.ClosestDistance ? offset.normalized * lungeSpeed : Vector3.zero;
                moveDirection = offset;
            }

            Move(velocity);
            Turn(moveDirection);
            attack.Tick();
            body.Focus = attack.Target;
        }

        // 吸い取る体の方を向き、両手がちょうど届く所まで歩み寄る。近すぎるときは、かがみ込みながら少し下がる
        private void ApproachRemains()
        {
            Vector3 offset = absorber.OffsetToTarget();
            float speed = Mathf.Clamp(absorber.DistanceToReach() * 6f, -1.2f, walkSpeed);
            bool settled = absorber.IsDraining && absorber.Target.Drained > 0.25f;
            Move(settled ? Vector3.zero : offset.normalized * speed);
            Turn(offset);
            body.Focus = null;
        }

        private Health FindTarget() => FindTarget(aimDistance, aimAngle, transform.forward);

        // 近くて正面にいる相手ほど選ばれやすい
        private Health FindTarget(float distance, float angleRange, Vector3 forward)
        {
            Health best = null;
            float bestScore = float.PositiveInfinity;
            for (int i = 0; i < Health.All.Count; i++)
            {
                Health other = Health.All[i];
                if (other == health || other.IsDead) continue;

                Vector3 offset = health.OffsetTo(other);
                float angle = Vector3.Angle(forward, offset);
                if (offset.magnitude > distance || angle > angleRange * 0.5f || IsBehindWall(other)) continue;

                float score = offset.magnitude + angle / 90f;
                if (score >= bestScore) continue;
                best = other;
                bestScore = score;
            }

            return best;
        }

        private bool IsBehindWall(Health other)
        {
            return Physics.Linecast(
                transform.position + Vector3.up * ChestHeight, other.transform.position + Vector3.up * ChestHeight);
        }

        // 画面の上下左右を、カメラの向きに合わせて地面の上の方向に直す
        private Vector3 ScreenToGround(Vector2 input)
        {
            Quaternion cameraYaw = Quaternion.Euler(0f, viewCamera.transform.eulerAngles.y, 0f);
            return cameraYaw * new Vector3(input.x, 0f, input.y);
        }

        private void Move(Vector3 targetVelocity)
        {
            horizontalVelocity = Vector3.MoveTowards(
                horizontalVelocity, targetVelocity, acceleration * Time.deltaTime);

            // 接地中も少しだけ下に押しておかないと、接地判定が安定しない
            if (controller.isGrounded) verticalSpeed = -1f;
            verticalSpeed -= gravity * Time.deltaTime;

            Vector3 step = health.StepAroundBodies(horizontalVelocity * Time.deltaTime);
            controller.Move(step + Vector3.up * (verticalSpeed * Time.deltaTime));
        }

        private void Turn(Vector3 direction)
        {
            // 入力がないときは今の向きを保つ
            if (direction.sqrMagnitude < 0.01f) return;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
        }
    }
}
