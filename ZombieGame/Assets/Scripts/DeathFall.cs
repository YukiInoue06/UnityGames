using UnityEngine;
using UnityEngine.AI;

namespace ZombieGame
{
    /// <summary>体力がなくなったら、向いている方へうつぶせに倒れ、そのまま地面に残る。</summary>
    [RequireComponent(typeof(Health))]
    public class DeathFall : MonoBehaviour
    {
        private const float FallTime = 0.4f;
        // 倒れたときに体が地面に埋まらないように、体の厚みの半分だけ持ち上げる
        private const float LyingHeight = 0.16f;

        [SerializeField] private BodyAnimator body;

        private Health health;
        private bool falling;
        private float progress;
        private Vector3 standingPosition;
        private Quaternion standingRotation;

        private void Awake()
        {
            health = GetComponent<Health>();
        }

        private void Update()
        {
            if (!health.IsDead || progress >= 1f) return;
            if (!falling) Begin();

            progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / FallTime);
            transform.SetPositionAndRotation(
                standingPosition + Vector3.up * (LyingHeight * progress),
                Quaternion.Slerp(standingRotation, standingRotation * Quaternion.Euler(90f, 0f, 0f), progress));
        }

        private void Begin()
        {
            falling = true;
            body.CurrentPose = BodyAnimator.Pose.Dead;

            // 当たり判定は立った姿勢のものなので、残しておくと見えない柱になってしまう
            GetComponent<Collider>().enabled = false;
            NavMeshAgent agent = GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;

            standingPosition = transform.position;
            standingRotation = transform.rotation;
        }
    }
}
