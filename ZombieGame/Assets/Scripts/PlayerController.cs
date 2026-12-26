using UnityEngine;

namespace ZombieGame
{
    /// <summary>
    /// プレイヤーの移動と向き。
    /// 普段は進む方向を向き、構えている間はカーソルか右スティックの方を向いたまま動く。
    /// </summary>
    [RequireComponent(typeof(CharacterController), typeof(PlayerHealth))]
    public class PlayerController : MonoBehaviour
    {
        private const float FallTime = 0.4f;
        // 倒れたときに体が地面に埋まらないように、体の厚みの半分だけ持ち上げる
        private const float LyingHeight = 0.16f;

        [Header("速さ (m/秒)")]
        [SerializeField] private float walkSpeed = 2.5f;
        [SerializeField] private float runSpeed = 5f;
        [SerializeField] private float aimSpeed = 1.5f;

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
        private PlayerHealth health;
        private Vector3 horizontalVelocity;
        private float verticalSpeed;
        private float fallProgress;
        private Vector3 standingPosition;
        private Quaternion standingRotation;

        /// <summary>右クリックで構えている間はtrue。</summary>
        public bool IsAiming { get; private set; }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            health = GetComponent<PlayerHealth>();
            if (viewCamera == null) viewCamera = Camera.main;
        }

        private void Update()
        {
            if (health.IsDead)
            {
                IsAiming = false;
                body.CurrentPose = BodyAnimator.Pose.Dead;
                FallDown();
                return;
            }

            IsAiming = GameInput.Aim;
            body.CurrentPose = IsAiming ? BodyAnimator.Pose.Aim : BodyAnimator.Pose.Stand;

            Vector3 moveDirection = ScreenToGround(GameInput.Move);
            Move(moveDirection * CurrentSpeed());
            Turn(IsAiming ? AimDirection() : moveDirection);
        }

        // 構えている間は走れない
        private float CurrentSpeed()
        {
            if (IsAiming) return aimSpeed;
            return GameInput.Run ? runSpeed : walkSpeed;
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

            controller.Move((horizontalVelocity + Vector3.up * verticalSpeed) * Time.deltaTime);
        }

        private void Turn(Vector3 direction)
        {
            // 入力がないときや、カーソルが足元にあるときは今の向きを保つ
            if (direction.sqrMagnitude < 0.01f) return;

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, Quaternion.LookRotation(direction), turnSpeed * Time.deltaTime);
        }

        // 向いている方へ、うつぶせに倒れる
        private void FallDown()
        {
            if (controller.enabled)
            {
                // 当たり判定は立った姿勢のものなので、残しておくと倒れた体が地面から押し上げられる
                controller.enabled = false;
                standingPosition = transform.position;
                standingRotation = transform.rotation;
            }

            fallProgress = Mathf.MoveTowards(fallProgress, 1f, Time.deltaTime / FallTime);
            transform.SetPositionAndRotation(
                standingPosition + Vector3.up * (LyingHeight * fallProgress),
                Quaternion.Slerp(standingRotation, standingRotation * Quaternion.Euler(90f, 0f, 0f), fallProgress));
        }

        private Vector3 AimDirection()
        {
            Vector2 stick = GameInput.AimStick;
            return stick != Vector2.zero ? ScreenToGround(stick) : DirectionToPointer();
        }

        // プレイヤーの足元の高さで、カーソルが指している地面への方向
        private Vector3 DirectionToPointer()
        {
            Ray ray = viewCamera.ScreenPointToRay(GameInput.PointerPosition);
            Plane ground = new Plane(Vector3.up, transform.position);
            if (!ground.Raycast(ray, out float distance)) return Vector3.zero;

            Vector3 direction = ray.GetPoint(distance) - transform.position;
            direction.y = 0f;
            return direction;
        }
    }
}
